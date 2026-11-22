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
