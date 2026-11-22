using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LikeJ.Bibles.App.Speech;

/// <summary>
/// 朗讀偏好：語音、語速、音量與三個開關。存進 settings.json 的扁平欄位，
/// 換台電腦沒有同一個語音時由 <see cref="SpeechViewModel"/> 退回中文語音。
/// </summary>
public sealed class SpeechPreferences : INotifyPropertyChanged
{
    private string? _voiceName;
    private int _rate;
    private int _volume = 100;
    private bool _autoAdvance = true;
    private bool _readVerseNumbers = true;
    private bool _readChapterHeading = true;

    /// <summary>SAPI 的 VoiceInfo.Name；null＝讓引擎挑（優先中文）。</summary>
    public string? VoiceName
    {
        get => _voiceName;
        set => Set(ref _voiceName, value);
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

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        if (name == nameof(Rate)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RateText)));
    }
}
