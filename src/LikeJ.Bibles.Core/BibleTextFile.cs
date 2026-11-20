using System.Text.RegularExpressions;

namespace LikeJ.Bibles.Core;

/// <summary>
/// 解析「一節一行」經文檔。格式（UTF-8 無 BOM）：
/// <code>
/// # 創世記
/// (檔頭：來源／章數／節數／格式／缺節／碼位)
/// ## 第 1 章
/// 1 起初， 神創造天地。
/// 5-15 下面是協助恁的人的名單：…
/// </code>
/// 只認章標題與節行，檔頭其餘內容一律忽略。
/// </summary>
public static partial class BibleTextFile
{
    [GeneratedRegex(@"^## 第 (\d+) 章$")]
    private static partial Regex ChapterHeading();

    /// <summary>節號可能是範圍（5-15）；範圍節不可拆開。</summary>
    [GeneratedRegex(@"^(\d+)(?:-(\d+))? (.+)$")]
    private static partial Regex VerseLine();

    /// <summary>
    /// 和合本 txt 把註腳直接寫進經文，例如
    /// <c>他獨一的兒子( [ 3.16] 「他獨一的兒子」或譯「他的獨生子」；18節同。)</c>。
    /// 閱讀時先去掉，這不是經文本身。
    /// </summary>
    [GeneratedRegex(@"\(\s*\[\s*\d+\.\d+\][^)]*\)")]
    private static partial Regex InlineFootnote();

    public static IReadOnlyList<BibleChapter> Parse(string text)
    {
        var chapters = new List<BibleChapter>();
        var number = 0;
        var verses = new List<BibleVerse>();

        void Flush()
        {
            if (number > 0) chapters.Add(new BibleChapter(number, verses));
            verses = [];
        }

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');

            if (line.Length == 0) continue;

            var heading = ChapterHeading().Match(line);

            if (heading.Success)
            {
                Flush();
                number = int.Parse(heading.Groups[1].Value);
                continue;
            }

            if (number == 0) continue;

            var verse = VerseLine().Match(line);
            if (!verse.Success) continue;

            var start = int.Parse(verse.Groups[1].Value);
            var end = verse.Groups[2].Success ? int.Parse(verse.Groups[2].Value) : start;
            var verseText = InlineFootnote().Replace(verse.Groups[3].Value, string.Empty).TrimEnd();
            verses.Add(new BibleVerse(start, end, verseText));
        }

        Flush();
        return chapters;
    }
}
