namespace LikeJ.Bibles.App.Speech;

/// <summary>
/// 朗讀設定下拉的一筆語音。Name 是本機語音的顯示名稱或 Edge 的語音代碼；
/// 別台電腦不一定有同一個本機語音，Edge 語音則由內建清單提供。
/// </summary>
public sealed record SpeechVoice(string Name, string DisplayName, string Culture, string Gender)
{
    public bool IsChinese => Culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    public bool IsEnglish => Culture.StartsWith("en", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => DisplayName;
}

/// <summary>一段語音念完了；Cancelled 表示是被 Stop 取消的，不是自然念完。</summary>
public sealed class SpeechFinishedEventArgs(bool cancelled) : EventArgs
{
    public bool Cancelled { get; } = cancelled;
}
