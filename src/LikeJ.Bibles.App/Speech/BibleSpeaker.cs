namespace LikeJ.Bibles.App.Speech;

/// <summary>
/// 朗讀引擎的門面：同時持有本機 OneCore 與 Edge 線上兩個引擎，上層只要說「用哪一個、念這段」。
/// 兩邊的暫停、停止、事件都長得一樣，<see cref="SpeechViewModel"/> 不必知道語音從哪裡來。
/// </summary>
public sealed class BibleSpeaker : IDisposable
{
    private readonly LocalSpeechEngine _local = new();
    private readonly EdgeSpeechEngine _edge = new();
    private SpeechEngine _engine = SpeechEngine.Local;
    private bool _disposed;

    public BibleSpeaker()
    {
        _local.Completed += OnCompleted;
        _edge.Completed += OnCompleted;
        _local.Failed += OnFailed;
        _edge.Failed += OnFailed;
    }

    /// <summary>目前使用的引擎；切換時先把兩邊都停掉，避免舊聲音繼續念。</summary>
    public SpeechEngine Engine
    {
        get => _engine;
        set
        {
            if (_engine == value) return;

            Stop();
            _engine = value;
        }
    }

    public IReadOnlyList<SpeechVoice> LocalVoices => _local.Voices;

    public IReadOnlyList<SpeechVoice> EdgeVoices => _edge.Voices;

    public IReadOnlyList<SpeechVoice> Voices => _engine == SpeechEngine.Edge ? _edge.Voices : _local.Voices;

    /// <summary>只要有任何一個引擎能用就開朗讀；選到不能用的引擎時再顯示原因。</summary>
    public bool IsAvailable => _local.IsAvailable || _edge.IsAvailable;

    public bool IsLocalAvailable => _local.IsAvailable;

    public bool IsEngineAvailable(SpeechEngine engine) =>
        engine == SpeechEngine.Edge ? _edge.IsAvailable : _local.IsAvailable;

    public bool IsSpeaking => _engine == SpeechEngine.Edge ? _edge.IsSpeaking : _local.IsSpeaking;

    public bool IsPaused => _engine == SpeechEngine.Edge ? _edge.IsPaused : _local.IsPaused;

    public string? AvailabilityError => _engine == SpeechEngine.Edge
        ? null
        : _local.AvailabilityError;

    public event EventHandler<SpeechFinishedEventArgs>? Completed;

    public event EventHandler<string>? Failed;

    public SpeechVoice? ResolveVoice(string? preferred) =>
        _engine == SpeechEngine.Edge ? _edge.ResolveVoice(preferred) : _local.ResolveVoice(preferred);

    public bool Speak(string text, string? voiceName, int rate, int volume) =>
        _engine == SpeechEngine.Edge
            ? _edge.Speak(text, voiceName, rate, volume)
            : _local.Speak(text, voiceName, rate, volume);

    public void Pause()
    {
        if (_engine == SpeechEngine.Edge) _edge.Pause();
        else _local.Pause();
    }

    public void Resume()
    {
        if (_engine == SpeechEngine.Edge) _edge.Resume();
        else _local.Resume();
    }

    public void Stop()
    {
        _local.Stop();
        _edge.Stop();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _local.Completed -= OnCompleted;
        _edge.Completed -= OnCompleted;
        _local.Failed -= OnFailed;
        _edge.Failed -= OnFailed;

        _local.Dispose();
        _edge.Dispose();
    }

    private void OnCompleted(object? sender, SpeechFinishedEventArgs e) => Completed?.Invoke(this, e);

    private void OnFailed(object? sender, string message) => Failed?.Invoke(this, message);
}
