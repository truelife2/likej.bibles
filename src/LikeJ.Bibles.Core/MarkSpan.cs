namespace LikeJ.Bibles.Core;

/// <summary>
/// 一筆字詞標記：某一節裡的某幾個字，分譯本（神版標「神」不會跑到上帝版）。
/// <see cref="Text"/> 才是錨，<see cref="Start"/> 只是提示；經文資料若改過，
/// 用文字重新找位置，找不到就安靜略過。
/// </summary>
public sealed record MarkSpanEntry(string Reference, string Version, string Text, int Level, int Start = 0);

/// <summary>字詞標記落在某一節裡的位置；畫面依這個把經文切成幾段上色。</summary>
public sealed record VerseSpan(int Start, int Length, int Level);

/// <summary>把存下來的字詞標記落回目前的經文。</summary>
public static class MarkSpanLocator
{
    /// <summary>
    /// 找標記在這節經文裡的位置：提示的位置還對得上就直接用；
    /// 對不上就找文字，取離提示最近的一次（同距離取前面）。找不到回傳 null。
    /// </summary>
    public static (int Start, int Length)? Locate(string? verseText, string? spanText, int hint)
    {
        if (string.IsNullOrEmpty(verseText) || string.IsNullOrEmpty(spanText)) return null;
        if (spanText.Length > verseText.Length) return null;

        var last = verseText.Length - spanText.Length;
        var start = Math.Clamp(hint, 0, last);

        if (Matches(verseText, start, spanText)) return (start, spanText.Length);

        var best = -1;
        var bestDistance = int.MaxValue;

        for (var index = verseText.IndexOf(spanText, StringComparison.Ordinal);
             index >= 0;
             index = index >= last ? -1 : verseText.IndexOf(spanText, index + 1, StringComparison.Ordinal))
        {
            var distance = Math.Abs(index - hint);
            if (distance < bestDistance)
            {
                best = index;
                bestDistance = distance;
            }
        }

        return best >= 0 ? (best, spanText.Length) : null;
    }

    /// <summary>兩個字詞範圍有沒有重疊；新標記壓到舊的就把重疊那一段換掉。</summary>
    public static bool Overlaps(int start, int length, int otherStart, int otherLength) =>
        start < otherStart + otherLength && otherStart < start + length;

    private static bool Matches(string text, int start, string span) =>
        start >= 0 && start + span.Length <= text.Length &&
        string.CompareOrdinal(text, start, span, 0, span.Length) == 0;
}
