using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Threading;

namespace LikeJ.Bibles.App.Speech;

/// <summary>
/// Edge 線上引擎：向微軟的 Edge 朗讀服務要一段 MP3，再用 WPF 的 <see cref="MediaPlayer"/> 播放。
/// 這是 Edge 瀏覽器朗讀使用的同一個服務，沒有官方 SDK；需要網路，服務改版時可能失效。
/// 失效時由 <see cref="SpeechViewModel"/> 自動退回本機語音，所以不會讓朗讀整個不能用。
/// </summary>
internal sealed class EdgeSpeechEngine : IDisposable
{
    private const string Token = "6A5AA1D4EAFF4E9FB37E23D68491D6F4";
    private const string Endpoint =
        "wss://api.msedgeservices.com/tts/cognitiveservices/websocket/v1?Ocp-Apim-Subscription-Key=" + Token;
    private const string GecVersion = "1-143.0.3650.75";
    private const string AudioFormat = "audio-24khz-48kbitrate-mono-mp3";

    private readonly MediaPlayer _player;
    private readonly Dispatcher _dispatcher;
    private readonly string _tempDirectory;

    private readonly SemaphoreSlim _turnGate = new(1, 1);

    private CancellationTokenSource? _synthesis;
    private ClientWebSocket? _socket;
    private string? _audioPath;
    private int _generation;
    private int _playbackGeneration = -1;
    private bool _turnInProgress;
    private bool _pauseRequested;
    private bool _isSpeaking;
    private bool _isPaused;
    private bool _disposed;

    public EdgeSpeechEngine()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _player = new MediaPlayer();
        _player.MediaOpened += OnMediaOpened;
        _player.MediaEnded += OnMediaEnded;
        _player.MediaFailed += OnMediaFailed;

        _tempDirectory = Path.Combine(Path.GetTempPath(), "LikeJ.Bibles", "speech");
        Directory.CreateDirectory(_tempDirectory);
    }

    public IReadOnlyList<SpeechVoice> Voices => EdgeVoiceCatalog.All;

    /// <summary>Edge 的清單是內建的，不需要網路也能列出；能不能出聲要等實際連線。</summary>
    public bool IsAvailable => !_disposed;

    public bool IsSpeaking => _isSpeaking;

    public bool IsPaused => _isPaused;

    public event EventHandler<SpeechFinishedEventArgs>? Completed;

    public event EventHandler<string>? Failed;

    public SpeechVoice? ResolveVoice(string? preferred) =>
        EdgeVoiceCatalog.Resolve(preferred)
        ?? EdgeVoiceCatalog.All.FirstOrDefault(voice => voice.IsChinese)
        ?? EdgeVoiceCatalog.All.FirstOrDefault();

    public bool Speak(string text, string? voiceName, int rate, int volume)
    {
        if (!IsAvailable || string.IsNullOrWhiteSpace(text)) return false;

        var voice = ResolveVoice(voiceName);
        if (voice is null) return false;

        Trace($"Edge 語音：{voice.Name}，{text[..Math.Min(text.Length, 40)]}");

        Stop();

        var generation = ++_generation;
        var synthesis = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        _synthesis = synthesis;
        _pauseRequested = false;
        _isPaused = false;
        _isSpeaking = true;
        _player.Volume = Math.Clamp(volume, 0, 100) / 100.0;

        _ = SpeakAsync(text, voice, Math.Clamp(rate, -10, 10), generation, synthesis.Token);
        return true;
    }

    private async Task SpeakAsync(string text, SpeechVoice voice, int rate, int generation, CancellationToken token)
    {
        try
        {
            var audio = await SynthesizeAsync(text, voice, rate, token);

            if (generation != _generation || _disposed) return;

            var path = Path.Combine(_tempDirectory, $"edge-{Guid.NewGuid():N}.mp3");
            await File.WriteAllBytesAsync(path, audio, token);

            if (generation != _generation || _disposed)
            {
                TryDelete(path);
                return;
            }

            _audioPath = path;
            _playbackGeneration = generation;
            _dispatcher.Invoke(() => _player.Open(new Uri(path)));
        }
        catch (OperationCanceledException)
        {
            if (generation != _generation || _disposed) return;

            Fail("Edge 語音服務沒有回應，請確認網路連線。");
        }
        catch (Exception e)
        {
            if (generation != _generation || _disposed) return;

            Trace(e.ToString());
            Fail($"Edge 語音服務無法使用：{e.Message}");
        }
    }

    private async Task<byte[]> SynthesizeAsync(
        string text,
        SpeechVoice voice,
        int rate,
        CancellationToken token)
    {
        await _turnGate.WaitAsync(token);

        try
        {
            _turnInProgress = true;

            // 微軟對「短時間內大量新連線」會回 429。正常朗讀每個小節都重連一定踩到，
            // 所以整段朗讀共用同一條 WebSocket；連線若被伺服器關掉才重連並重送這一次。
            Exception? last = null;
            for (var attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    return await SynthesizeOnSocketAsync(text, voice, rate, token);
                }
                catch (OperationCanceledException)
                {
                    CloseSocket();
                    throw;
                }
                catch (Exception e)
                {
                    last = e;
                    CloseSocket();
                    Trace($"Edge 第 {attempt + 1} 次嘗試失敗：{e.Message}");

                    if (attempt < 2)
                        await Task.Delay(attempt == 0 ? 700 : 1800, token);
                }
            }

            throw last ?? new InvalidOperationException("Edge 語音服務無法使用。");
        }
        finally
        {
            _turnInProgress = false;
            _turnGate.Release();
        }
    }

    private async Task<byte[]> SynthesizeOnSocketAsync(
        string text,
        SpeechVoice voice,
        int rate,
        CancellationToken token)
    {
        var socket = await EnsureSocketAsync(token);
        await SendTextAsync(socket, BuildSsmlMessage(text, voice, rate), token);

        var audio = new MemoryStream();
        var buffer = new byte[64 * 1024];

        while (true)
        {
            using var message = new MemoryStream();
            WebSocketReceiveResult result;

            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                if (result.MessageType == WebSocketMessageType.Close)
                    throw new InvalidOperationException("Edge 語音連線被關閉。");

                message.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Text)
            {
                var headers = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                if (HasPath(headers, "turn.end")) break;
                continue;
            }

            if (result.MessageType != WebSocketMessageType.Binary) continue;

            var data = message.ToArray();
            if (data.Length < 2) continue;

            // 二進位訊息開頭 2 bytes 是 header 長度（big-endian），skip 後才是 MP3。
            var headerLength = (data[0] << 8) | data[1];
            var offset = headerLength + 2;
            if (offset < data.Length) audio.Write(data, offset, data.Length - offset);
        }

        if (audio.Length == 0) throw new InvalidOperationException("Edge 語音服務沒有回傳音訊。");

        return audio.ToArray();
    }

    private async Task<ClientWebSocket> EnsureSocketAsync(CancellationToken token)
    {
        if (_socket is { State: WebSocketState.Open } socket) return socket;

        CloseSocket();

        socket = new ClientWebSocket();
        socket.Options.AddSubProtocol("synthesize");
        socket.Options.SetRequestHeader("Pragma", "no-cache");
        socket.Options.SetRequestHeader("Cache-Control", "no-cache");
        socket.Options.SetRequestHeader("Origin", "chrome-extension://jdiccldimpdaibmpdkjnbmckianbfold");
        socket.Options.SetRequestHeader(
            "User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36 Edg/143.0.0.0");
        socket.Options.SetRequestHeader("Accept-Language", "en-US,en;q=0.9");
        socket.Options.SetRequestHeader("Cookie", "muid=" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));

        var url = $"{Endpoint}&ConnectionId={Guid.NewGuid():N}&Sec-MS-GEC={BuildGec()}&Sec-MS-GEC-Version={GecVersion}";
        await socket.ConnectAsync(new Uri(url), token);
        if (socket.State != WebSocketState.Open)
        {
            socket.Dispose();
            throw new InvalidOperationException("無法建立 Edge 語音連線。");
        }

        _socket = socket;
        await SendTextAsync(socket, BuildConfigMessage(), token);
        Trace("Edge 已建立連線，後續朗讀共用。");
        return socket;
    }

    private void CloseSocket()
    {
        var socket = _socket;
        _socket = null;
        if (socket is null) return;

        try
        {
            if (socket.State == WebSocketState.Open) socket.Abort();
        }
        catch (ObjectDisposedException)
        {
        }

        socket.Dispose();
    }

    private static async Task SendTextAsync(ClientWebSocket socket, string message, CancellationToken token)
    {
        var bytes = Encoding.UTF8.GetBytes(message);
        await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
    }

    private static bool HasPath(string message, string path)
    {
        var end = message.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        var headers = end >= 0 ? message[..end] : message;

        foreach (var line in headers.Split("\r\n"))
        {
            if (line.StartsWith("Path:", StringComparison.OrdinalIgnoreCase)
                && line[5..].Trim().Equals(path, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Edge 服務的防濫用權杖：目前版本的 v1 算法（時間戳去掉尾端、接上服務金鑰後 SHA-256）。
    /// 服務若改版，連線會失敗並由本機語音接手。
    /// </summary>
    private static string BuildGec()
    {
        var ticks = DateTime.UtcNow.ToFileTimeUtc();
        ticks -= ticks % 3_000_000_000;

        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(ticks.ToString(CultureInfo.InvariantCulture) + Token));
        return Convert.ToHexString(hash);
    }

    private static string BuildConfigMessage() =>
        $"X-Timestamp:{Timestamp()}\r\n"
        + "Content-Type:application/json; charset=utf-8\r\n"
        + "Path:speech.config\r\n\r\n"
        + "{\"context\":{\"synthesis\":{\"audio\":{\"metadataoptions\":"
        + "{\"sentenceBoundaryEnabled\":\"false\",\"wordBoundaryEnabled\":\"false\"},"
        + "\"outputFormat\":\"" + AudioFormat + "\"}}}}";

    private static string BuildSsmlMessage(string text, SpeechVoice voice, int rate)
    {
        var percent = Math.Clamp(rate, -10, 10) * 8;
        var rateText = percent switch
        {
            0 => "+0%",
            > 0 => $"+{percent}%",
            _ => $"{percent}%",
        };

        var escaped = SecurityElement.Escape(text) ?? string.Empty;
        var ssml =
            "<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' "
            + $"xml:lang='{voice.Culture}'><voice name='{voice.Name}'>"
            + $"<prosody pitch='+0Hz' rate='{rateText}' volume='+0%'>{escaped}</prosody>"
            + "</voice></speak>";

        return $"X-RequestId:{Guid.NewGuid():N}\r\n"
            + "Content-Type:application/ssml+xml\r\n"
            + $"X-Timestamp:{Timestamp()}Z\r\n"
            + "Path:ssml\r\n\r\n"
            + ssml;
    }

    private static string Timestamp() =>
        DateTime.UtcNow.ToString(
            "ddd MMM dd yyyy HH:mm:ss 'GMT+0000 (Coordinated Universal Time)'",
            CultureInfo.InvariantCulture);

    private static void Trace(string message)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SPEECH_TRACE"))) return;

        try
        {
            File.AppendAllText(
                Path.Combine(Path.GetTempPath(), "likej-bibles-speech.log"),
                $"{DateTime.Now:O} {message}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
    }

    private void OnMediaOpened(object? sender, EventArgs e)
    {
        if (_disposed || _playbackGeneration != _generation || _pauseRequested) return;

        _player.Play();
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

        Trace(e.ErrorException?.ToString() ?? "MediaFailed");
        Fail(e.ErrorException?.Message ?? "無法播放 Edge 語音。");
    }

    private void Fail(string message)
    {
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
            _player.Pause();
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
            _player.Play();
        }
        catch (InvalidOperationException)
        {
            // 狀態變了就不理它。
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
            _synthesis?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        // 合成到一半被停掉時，連線上還留著未讀完的回應；這條連線不能再拿來送下一次。
        if (_turnInProgress) CloseSocket();

        try
        {
            _player.Stop();
            _player.Close();
        }
        catch (InvalidOperationException)
        {
        }

        CloseAndDelete(closePlayer: false);
    }

    private void CloseAndDelete(bool closePlayer = true)
    {
        if (closePlayer)
        {
            try
            {
                _player.Stop();
                _player.Close();
            }
            catch (InvalidOperationException)
            {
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
        CloseSocket();
        _synthesis?.Dispose();
        _player.Close();
    }
}
