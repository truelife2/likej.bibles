using System.IO;
using System.Security;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Media.SpeechSynthesis;
using Windows.Storage.Streams;

namespace LikeJ.Bibles.App.Speech;

/// <summary>朗讀設定下拉的一筆語音；Name 是 Windows 的語音顯示名稱，別台電腦不一定有同一個。</summary>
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
/// 包住 Windows 的 <see cref="SpeechSynthesizer"/>（OneCore 語音，不是舊 SAPI）：
/// 只負責「有哪些語音、念一段字、暫停、停止」。
/// 聖經的章節順序、要高亮哪一節都不在這裡，這樣換引擎時上層不用改。
/// 合成結果是 WAV，用 WPF 的 <see cref="MediaPlayer"/> 播放，才能精準暫停／繼續。
/// 語音是 Windows 元件，這台電腦沒安裝語音時仍然可以開程式，只是 <see cref="IsAvailable"/> 是 false。
/// </summary>
public sealed class BibleSpeaker : IDisposable
{
    private readonly SpeechSynthesizer? _synthesizer;
    private readonly MediaPlayer? _player;
    private readonly Dispatcher _dispatcher;
    private readonly List<SpeechVoice> _voices = [];
    private readonly Dictionary<string, VoiceInformation> _voiceInfos = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? _tempDirectory;

    private string? _audioPath;
    private int _generation;
    private int _playbackGeneration = -1;
    private bool _pauseRequested;
    private bool _isSpeaking;
    private bool _isPaused;
    private bool _disposed;

    public BibleSpeaker()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;

        try
        {
            _player = new MediaPlayer();
            _player.MediaOpened += OnMediaOpened;
            _player.MediaEnded += OnMediaEnded;
            _player.MediaFailed += OnMediaFailed;

            _synthesizer = new SpeechSynthesizer();

            foreach (var info in SpeechSynthesizer.AllVoices)
            {
                // 用顯示名稱當識別碼：設定檔看得懂，舊版存下來的「Microsoft Yating」也接得上。
                if (_voiceInfos.ContainsKey(info.DisplayName)) continue;

                _voiceInfos[info.DisplayName] = info;
                _voices.Add(new SpeechVoice(
                    info.DisplayName,
                    $"{info.DisplayName}（{info.Language}）",
                    info.Language,
                    info.Gender.ToString()));
            }

            // 中文排前面，其餘依語言、名稱排序；ResolveVoice 仍會優先挑中文。
            _voices.Sort((left, right) =>
            {
                var byChinese = right.IsChinese.CompareTo(left.IsChinese);
                if (byChinese != 0) return byChinese;

                var byCulture = string.Compare(left.Culture, right.Culture, StringComparison.OrdinalIgnoreCase);
                return byCulture != 0
                    ? byCulture
                    : string.Compare(left.DisplayName, right.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            _tempDirectory = Path.Combine(Path.GetTempPath(), "LikeJ.Bibles", "speech");
            Directory.CreateDirectory(_tempDirectory);
        }
        catch (Exception e)
        {
            // 極少數精簡版 Windows 沒有語音引擎：程式照開，朗讀按鈕停用。
            AvailabilityError = e.Message;
            _voices.Clear();
        }
    }

    /// <summary>這台電腦可用的語音；空的表示不能朗讀。</summary>
    public IReadOnlyList<SpeechVoice> Voices => _voices;

    public bool IsAvailable => _synthesizer is not null && _player is not null && _voices.Count > 0;

    public bool IsSpeaking => _isSpeaking;

    public bool IsPaused => _isPaused;

    /// <summary>建立引擎或合成失敗時的原因；給設定視窗顯示，不讓使用者一頭霧水。</summary>
    public string? AvailabilityError { get; private set; }

    public event EventHandler<SpeechFinishedEventArgs>? Completed;

    /// <summary>合成或播放失敗；上層收到後把狀態收回到停止，不要卡在「朗讀中」。</summary>
    public event EventHandler<string>? Failed;

    /// <summary>挑一個實際存在的語音：先用使用者選的，沒有就優先中文，再沒有才用第一個。</summary>
    public SpeechVoice? ResolveVoice(string? preferred) =>
        _voices.FirstOrDefault(voice => string.Equals(voice.Name, preferred, StringComparison.OrdinalIgnoreCase))
        ?? _voices.FirstOrDefault(voice => voice.IsChinese)
        ?? _voices.FirstOrDefault();

    /// <summary>念一段字。呼叫前先確認 <see cref="IsAvailable"/>，而且上一次已經念完（或已停止）。</summary>
    public bool Speak(string text, string? voiceName, int rate, int volume)
    {
        if (!IsAvailable || string.IsNullOrWhiteSpace(text)) return false;

        var voice = ResolveVoice(voiceName);
        if (voice is null || !_voiceInfos.TryGetValue(voice.Name, out var info)) return false;

        Stop();

        var generation = ++_generation;
        _pauseRequested = false;
        _isPaused = false;
        _isSpeaking = true;
        _synthesizer!.Voice = info;
        _player!.Volume = Math.Clamp(volume, 0, 100) / 100.0;

        _ = SpeakAsync(text, Math.Clamp(rate, -10, 10), generation);
        return true;
    }

    private async Task SpeakAsync(string text, int rate, int generation)
    {
        try
        {
            var ssml = BuildSsml(text, rate, _synthesizer!.Voice?.Language);
            var stream = await _synthesizer.SynthesizeSsmlToStreamAsync(ssml).AsTask();

            if (generation != _generation || _disposed)
            {
                stream.Dispose();
                return;
            }

            var path = Path.Combine(_tempDirectory!, $"speech-{Guid.NewGuid():N}.wav");
            await SaveStreamAsync(stream, path);
            stream.Dispose();

            if (generation != _generation || _disposed)
            {
                TryDelete(path);
                return;
            }

            _audioPath = path;
            _playbackGeneration = generation;
            _dispatcher.Invoke(() => _player!.Open(new Uri(path)));
        }
        catch (Exception e)
        {
            if (generation != _generation || _disposed) return;

            Fail(e.Message);
        }
    }

    private static async Task SaveStreamAsync(SpeechSynthesisStream stream, string path)
    {
        await using var file = File.Create(path);
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        var remaining = stream.Size;

        while (remaining > 0)
        {
            var read = await reader.LoadAsync((uint)Math.Min(remaining, 64 * 1024));
            if (read == 0) break;

            var bytes = new byte[read];
            reader.ReadBytes(bytes);
            await file.WriteAsync(bytes);
            remaining -= read;
        }
    }

    private static string BuildSsml(string text, int rate, string? language)
    {
        // -10..10 對應 -80%..+80%，最慢／最快都還聽得懂。
        var percent = Math.Clamp(rate, -10, 10) * 8;
        var rateText = percent switch
        {
            0 => "0%",
            > 0 => $"+{percent}%",
            _ => $"{percent}%",
        };

        var lang = string.IsNullOrWhiteSpace(language) ? "zh-TW" : language;
        var escaped = SecurityElement.Escape(text) ?? string.Empty;

        return $"""
            <speak version="1.0" xmlns="http://www.w3.org/2001/10/synthesis" xml:lang="{lang}">
              <prosody rate="{rateText}">{escaped}</prosody>
            </speak>
            """;
    }

    private void OnMediaOpened(object? sender, EventArgs e)
    {
        if (_disposed || _playbackGeneration != _generation || _pauseRequested) return;

        _player?.Play();
    }

    private void OnMediaEnded(object? sender, EventArgs e)
    {
        if (_disposed || _playbackGeneration != _generation) return;

        _isSpeaking = false;
        _isPaused = false;
        _playbackGeneration = -1;
        CloseAndDelete();
        Completed?.Invoke(this, new SpeechFinishedEventArgs(false));
    }

    private void OnMediaFailed(object? sender, ExceptionEventArgs e)
    {
        if (_disposed || _playbackGeneration != _generation) return;

        Fail(e.ErrorException?.Message ?? "無法播放語音。");
    }

    private void Fail(string message)
    {
        AvailabilityError ??= message;
        _isSpeaking = false;
        _isPaused = false;
        _playbackGeneration = -1;
        CloseAndDelete();
        Failed?.Invoke(this, message);
    }

    public void Pause()
    {
        if (!_isSpeaking || _isPaused) return;

        _isPaused = true;
        _pauseRequested = true;

        try
        {
            _player?.Pause();
        }
        catch (InvalidOperationException)
        {
            // 聲音還沒開始或剛好念完；旗標已記住，MediaOpened 時不會自動播。
        }
    }

    public void Resume()
    {
        if (!_isPaused) return;

        _isPaused = false;
        _pauseRequested = false;

        try
        {
            _player?.Play();
        }
        catch (InvalidOperationException)
        {
            // 同上：狀態變了就不理它。
        }
    }

    public void Stop()
    {
        _generation++;
        _isSpeaking = false;
        _isPaused = false;
        _pauseRequested = false;
        _playbackGeneration = -1;

        try
        {
            _player?.Stop();
            _player?.Close();
        }
        catch (InvalidOperationException)
        {
            // 已經沒有在播。
        }

        CloseAndDelete(closePlayer: false);
    }

    private void CloseAndDelete(bool closePlayer = true)
    {
        if (closePlayer)
        {
            try
            {
                _player?.Stop();
                _player?.Close();
            }
            catch (InvalidOperationException)
            {
                // 關閉時狀態不穩不理它。
            }
        }

        if (_audioPath is null) return;

        TryDelete(_audioPath);
        _audioPath = null;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // 播放器還握著檔案；留在暫存資料夾，下次開機可清。
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Stop();

        try
        {
            _player?.Close();
            _synthesizer?.Dispose();
        }
        catch (InvalidOperationException)
        {
            // 關閉時引擎狀態不穩不理它，程式要能關。
        }
    }
}
