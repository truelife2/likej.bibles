namespace LikeJ.Bibles.App.Speech;

/// <summary>朗讀引擎：本機 Windows OneCore 語音，或微軟 Edge 的線上神經語音。</summary>
public enum SpeechEngine
{
    Local,
    Edge,
}

/// <summary>設定視窗的引擎下拉；Value 存進設定檔，Label 給人看。</summary>
public sealed record SpeechEngineOption(SpeechEngine Value, string Label)
{
    public string DisplayName => Label;

    public override string ToString() => Label;
}

/// <summary>Edge 連線失敗、暫用本機之後，什麼時候再試 Edge。</summary>
public enum EdgeRetryMode
{
    /// <summary>這一輪都用本機，等下一次按播放再試。</summary>
    Never,

    /// <summary>換到下一章時再試 Edge。</summary>
    NextChapter,

    /// <summary>每一節都再試 Edge；連不上就當節改用本機。</summary>
    NextVerse,
}

/// <summary>設定視窗的「Edge 失敗後」下拉。</summary>
public sealed record EdgeRetryOption(EdgeRetryMode Value, string Label)
{
    public string DisplayName => Label;

    public override string ToString() => Label;
}
