using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LikeJ.Bibles.App.Speech;

/// <summary>
/// 朗讀偏好：引擎、中英文各自的語音、語速、音量與三個開關。
/// 存進 settings.json 的扁平欄位；本機語音換台電腦不一定有，找不到時由引擎退回中文語音。
/// 中英文分開存，切換引擎時各自記住上次選的語音。
/// </summary>
public sealed class SpeechPreferences : INotifyPropertyChanged
{
    private SpeechEngine _engine = SpeechEngine.Local;
    private EdgeRetryMode _edgeRetry = EdgeRetryMode.Never;
    private string? _localChineseVoice;
    private string? _localEnglishVoice;
    private string? _edgeChineseVoice = "zh-TW-HsiaoChenNeural";
    private string? _edgeEnglishVoice = "en-US-AriaNeural";
    private int _rate;
    private int _volume = 100;
    private bool _autoAdvance = true;
    private bool _readVerseNumbers = true;
    private bool _readChapterHeading = true;

    /// <summary>本機（離線）或 Edge（線上，需網路）。</summary>
    public SpeechEngine Engine
    {
        get => _engine;
        set
        {
            if (!Set(ref _engine, value)) return;

            OnPropertyChanged(nameof(ChineseVoice));
            OnPropertyChanged(nameof(EnglishVoice));
        }
    }

    /// <summary>Edge 失敗改走本機後，下一節或下一章是否再試 Edge。</summary>
    public EdgeRetryMode EdgeRetry
    {
        get => _edgeRetry;
        set => Set(ref _edgeRetry, value);
    }

    /// <summary>settings.json 的 SpeechEdgeRetry 字串；不認得的值一律當「本輪不再試」。</summary>
    public static EdgeRetryMode ParseEdgeRetry(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "verse" or "nextverse" => EdgeRetryMode.NextVerse,
            "chapter" or "nextchapter" => EdgeRetryMode.NextChapter,
            _ => EdgeRetryMode.Never,
        };

    public static string ToSettingValue(EdgeRetryMode value) => value switch
    {
        EdgeRetryMode.NextVerse => "verse",
        EdgeRetryMode.NextChapter => "chapter",
        _ => "never",
    };

    public string? LocalChineseVoice
    {
        get => _localChineseVoice;
        set => Set(ref _localChineseVoice, value);
    }

    public string? LocalEnglishVoice
    {
        get => _localEnglishVoice;
        set => Set(ref _localEnglishVoice, value);
    }

    public string? EdgeChineseVoice
    {
        get => _edgeChineseVoice;
        set => Set(ref _edgeChineseVoice, value);
    }

    public string? EdgeEnglishVoice
    {
        get => _edgeEnglishVoice;
        set => Set(ref _edgeEnglishVoice, value);
    }

    /// <summary>目前引擎的中文語音；null＝讓引擎挑第一個中文語音。</summary>
    public string? ChineseVoice
    {
        get => Engine == SpeechEngine.Edge ? EdgeChineseVoice : LocalChineseVoice;
        set
        {
            if (Engine == SpeechEngine.Edge) EdgeChineseVoice = value;
            else LocalChineseVoice = value;

            OnPropertyChanged();
        }
    }

    /// <summary>目前引擎的英文語音；null＝讓引擎挑第一個英文語音。</summary>
    public string? EnglishVoice
    {
        get => Engine == SpeechEngine.Edge ? EdgeEnglishVoice : LocalEnglishVoice;
        set
        {
            if (Engine == SpeechEngine.Edge) EdgeEnglishVoice = value;
            else LocalEnglishVoice = value;

            OnPropertyChanged();
        }
    }

    /// <summary>−10（最慢）～10（最快），0 是正常。</summary>
    public int Rate
    {
        get => _rate;
        set => Set(ref _rate, Math.Clamp(value, -10, 10));
    }

    /// <summary>0–100。</summary>
    public int Volume
    {
        get => _volume;
        set => Set(ref _volume, Math.Clamp(value, 0, 100));
    }

    /// <summary>章末自動接下一章。</summary>
    public bool AutoAdvance
    {
        get => _autoAdvance;
        set => Set(ref _autoAdvance, value);
    }

    /// <summary>每一節前面念「第 N 節」。</summary>
    public bool ReadVerseNumbers
    {
        get => _readVerseNumbers;
        set => Set(ref _readVerseNumbers, value);
    }

    /// <summary>每一章前面念書名與章號。</summary>
    public bool ReadChapterHeading
    {
        get => _readChapterHeading;
        set => Set(ref _readChapterHeading, value);
    }

    /// <summary>語速的畫面說明；滑桿兩端不是數字而是「慢／快」比較好懂。</summary>
    public string RateText => Rate switch
    {
        <= -7 => $"很慢（{Rate}）",
        <= -3 => $"慢（{Rate}）",
        <= 2 => $"正常（{Rate}）",
        <= 6 => $"快（{Rate}）",
        _ => $"很快（{Rate}）",
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        if (name == nameof(Rate)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RateText)));
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
