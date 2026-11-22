using System.Speech.Synthesis;

namespace LikeJ.Bibles.App.Speech;

/// <summary>朗讀設定下拉的一筆語音；Name 是 SAPI 的識別名，別台電腦不一定有同一個。</summary>
public sealed record SpeechVoice(string Name, string DisplayName, string Culture, string Gender)
{
    public bool IsChinese => Culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => DisplayName;
}

/// <summary>一段語音念完了；Cancelled 表示是被 Stop 取消的，不是自然念完。</summary>
public sealed class SpeechFinishedEventArgs(bool cancelled) : EventArgs
{
    public bool Cancelled { get; } = cancelled;
}

/// <summary>
/// 包住 <see cref="SpeechSynthesizer"/>：只負責「有哪些語音、念一段字、暫停、停止」。
/// 聖經的章節順序、要高亮哪一節都不在這裡，這樣換引擎時上層不用改。
/// 語音是 Windows 元件，這台電腦沒安裝語音時仍然可以開程式，只是 <see cref="IsAvailable"/> 是 false。
/// </summary>
public sealed class BibleSpeaker : IDisposable
{
    private readonly SpeechSynthesizer? _synthesizer;
    private readonly List<SpeechVoice> _voices = [];
    private bool _disposed;

    public BibleSpeaker()
    {
        try
        {
            _synthesizer = new SpeechSynthesizer();
            _synthesizer.SpeakCompleted += (_, e) =>
                Completed?.Invoke(this, new SpeechFinishedEventArgs(e.Cancelled));

            foreach (var installed in _synthesizer.GetInstalledVoices())
            {
                if (!installed.Enabled) continue;

                var info = installed.VoiceInfo;
                var culture = info.Culture?.Name ?? "unknown";
                _voices.Add(new SpeechVoice(
                    info.Name,
                    $"{info.Name}（{culture}）",
                    culture,
                    info.Gender.ToString()));
            }
        }
        catch (Exception e) when (e is InvalidOperationException or PlatformNotSupportedException or System.IO.FileNotFoundException)
        {
            // 極少數精簡版 Windows 沒有 SAPI：程式照開，朗讀按鈕停用。
            AvailabilityError = e.Message;
        }
    }

    /// <summary>這台電腦可用的語音；空的表示不能朗讀。</summary>
    public IReadOnlyList<SpeechVoice> Voices => _voices;

    public bool IsAvailable => _synthesizer is not null && _voices.Count > 0;

    public bool IsSpeaking => _synthesizer?.State == SynthesizerState.Speaking;

    public bool IsPaused => _synthesizer?.State == SynthesizerState.Paused;

    /// <summary>建立引擎失敗時的原因；給設定視窗顯示，不讓使用者一頭霧水。</summary>
    public string? AvailabilityError { get; }

    public event EventHandler<SpeechFinishedEventArgs>? Completed;

    /// <summary>挑一個實際存在的語音：先用使用者選的，沒有就優先中文，再沒有才用第一個。</summary>
    public SpeechVoice? ResolveVoice(string? preferred) =>
        _voices.FirstOrDefault(voice => voice.Name == preferred)
        ?? _voices.FirstOrDefault(voice => voice.IsChinese)
        ?? _voices.FirstOrDefault();

    /// <summary>念一段字。呼叫前先確認 <see cref="IsAvailable"/>，而且上一次已經念完（或已停止）。</summary>
    public bool Speak(string text, string? voiceName, int rate, int volume)
    {
        if (_synthesizer is null || string.IsNullOrWhiteSpace(text)) return false;

        var voice = ResolveVoice(voiceName);
        if (voice is null) return false;

        try
        {
            if (_synthesizer.State != SynthesizerState.Ready) _synthesizer.SpeakAsyncCancelAll();

            _synthesizer.Rate = Math.Clamp(rate, -10, 10);
            _synthesizer.Volume = Math.Clamp(volume, 0, 100);
            _synthesizer.SelectVoice(voice.Name);
            _synthesizer.SpeakAsync(text);
            return true;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    public void Pause()
    {
        if (_synthesizer?.State != SynthesizerState.Speaking) return;

        try
        {
            _synthesizer.Pause();
        }
        catch (InvalidOperationException)
        {
            // 剛好念完就什麼都不必做。
        }
    }

    public void Resume()
    {
        if (_synthesizer?.State != SynthesizerState.Paused) return;

        try
        {
            _synthesizer.Resume();
        }
        catch (InvalidOperationException)
        {
            // 同上：狀態已經變了。
        }
    }

    public void Stop()
    {
        if (_synthesizer is null) return;

        try
        {
            _synthesizer.SpeakAsyncCancelAll();
        }
        catch (InvalidOperationException)
        {
            // 已經沒有在念。
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            _synthesizer?.Dispose();
        }
        catch (InvalidOperationException)
        {
            // 關閉時引擎狀態不穩不理它，程式要能關。
        }
    }
}
