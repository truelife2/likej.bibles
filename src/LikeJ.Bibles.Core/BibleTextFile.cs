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
    /// <summary>
    /// 和合本 txt 把註腳直接寫進經文，例如
    /// <c>他獨一的兒子( [ 3.16] 「他獨一的兒子」或譯「他的獨生子」；18節同。)</c>。
    /// 閱讀時先去掉，這不是經文本身。
    /// </summary>
    [GeneratedRegex(@"\(\s*\[\s*\d+\.\d+\][^)]*\)")]
    private static partial Regex InlineFootnote();

    /// <summary>
    /// 逐行解析。這裡刻意不用正規表達式跑每一行：詩篇一卷就兩千多節，
    /// 每行配一次 regex 會讓「讀檔」變成換章時最大的一筆開銷（實測 60 ms 上下）。
    /// 節行改成手動掃數字，只有真的含 '(' 的行才交給註腳移除。
    /// </summary>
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

        var start = 0;

        while (start < text.Length)
        {
            var end = text.IndexOf('\n', start);
            if (end < 0) end = text.Length;

            // 檔案是 LF；舊檔可能有 CRLF，行尾的 \r 不算內容。
            var lineEnd = end > start && text[end - 1] == '\r' ? end - 1 : end;

            if (TryChapterHeading(text, start, lineEnd, out var chapter))
            {
                Flush();
                number = chapter;
            }
            else if (number > 0 && TryVerse(text, start, lineEnd, out var verse))
            {
                verses.Add(verse);
            }

            start = end + 1;
        }

        Flush();
        return chapters;
    }

    /// <summary>「## 第 N 章」；前後不能有空白，與原本的 ^…$ 一致。</summary>
    private static bool TryChapterHeading(string text, int start, int end, out int chapter)
    {
        chapter = 0;

        var line = text.AsSpan(start, end - start);
        const string prefix = "## 第 ";
        const string suffix = " 章";

        if (!line.StartsWith(prefix, StringComparison.Ordinal) ||
            !line.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        var digits = line[prefix.Length..^suffix.Length];
        return digits.Length > 0 && int.TryParse(digits, out chapter);
    }

    /// <summary>「節號 空白 經文」；節號可為 5-15。格式不合就回 false（檔頭、空行都靠這裡跳過）。</summary>
    private static bool TryVerse(string text, int start, int end, out BibleVerse verse)
    {
        verse = default;

        var index = start;
        var from = 0;

        while (index < end && text[index] is >= '0' and <= '9')
        {
            from = from * 10 + (text[index] - '0');
            index++;
        }

        if (index == start) return false;

        var to = from;

        if (index < end && text[index] == '-')
        {
            index++;
            var digitsAt = index;
            to = 0;

            while (index < end && text[index] is >= '0' and <= '9')
            {
                to = to * 10 + (text[index] - '0');
                index++;
            }

            if (index == digitsAt) return false;
        }

        if (index >= end || text[index] != ' ') return false;
        index++;

        var body = text.AsSpan(index, end - index);

        // 只有可能夾註腳的行才需要 regex；其餘（絕大多數）直接切字串。
        var content = body.IndexOf('(') >= 0
            ? InlineFootnote().Replace(body.ToString(), string.Empty).TrimEnd()
            : body.TrimEnd().ToString();

        if (content.Length == 0) return false;

        verse = new BibleVerse(from, to, content);
        return true;
    }
}
