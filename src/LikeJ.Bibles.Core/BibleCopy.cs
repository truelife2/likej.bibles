namespace LikeJ.Bibles.Core;

/// <summary>
/// 把經文排成可以直接貼進筆記、文件的文字。
/// 單節帶參照時是「書名（譯本） 章:節　經文」；多節時書名自己一行，之後每行「章:節　經文」；
/// 不帶參照時只有經文。範圍節（台語版「5–15」）用譯本原本的節號，不拆開、不改寫。
/// </summary>
public static class BibleCopy
{
    /// <summary>參照與經文之間的全形空白：貼進中文文件時，兩邊的字距才一致。</summary>
    public const string Gap = "\u3000";

    /// <summary>
    /// 一節一行。帶參照時是「書名（譯本） 章:節　經文」——同卷同章的譯本只有譯文不同，
    /// 貼出去沒有版本名就分不出來；不帶參照時只給經文，不加版本名免得蓋過正文。
    /// </summary>
    public static string Verse(string bookName, int chapter, string label, string text, bool withReference,
        string? versionName = null) =>
        withReference
            ? $"{(string.IsNullOrWhiteSpace(versionName) ? bookName : $"{bookName}（{versionName}）")} {chapter}:{label}{Gap}{text}"
            : text;

    /// <summary>
    /// 多節串成一段，每節一行。帶參照時**書名自己一行**，之後每行是「章:節　經文」——
    /// 一次複製通常是同卷同章，書名重複在每一行只是噪音；接在第一節前面又會讓那一行比別人長一截。
    /// 一次複製多個譯本時（versionName 有值）書名後面加「（譯本）」，否則兩段同卷同章、
    /// 只有譯文不同時，貼出去分不出哪一段是哪個版本。
    /// </summary>
    public static string Verses(
        string bookName,
        int chapter,
        IEnumerable<(string Label, string Text)> verses,
        bool withReference,
        string? versionName = null)
    {
        var lines = new List<string>();

        if (withReference)
        {
            lines.Add(string.IsNullOrWhiteSpace(versionName) ? bookName : $"{bookName}（{versionName}）");
        }

        foreach (var verse in verses)
        {
            lines.Add(!withReference
                ? verse.Text
                : $"{chapter}:{verse.Label}{Gap}{verse.Text}");
        }

        return string.Join(Environment.NewLine, lines);
    }
}
