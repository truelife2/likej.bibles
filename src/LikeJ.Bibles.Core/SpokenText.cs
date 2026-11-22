using System.Globalization;
using System.Text;

namespace LikeJ.Bibles.Core;

/// <summary>
/// 把經文整理成適合 Windows 語音朗讀的句子。只做純文字處理，不碰語音引擎，
/// 才能在測試裡驗證「數字怎麼念、哪些字要拿掉」這些規則。
/// </summary>
public static class SpokenText
{
    private static readonly string[] DigitNames = ["零", "一", "二", "三", "四", "五", "六", "七", "八", "九"];

    private static readonly string[] UnitNames = ["", "十", "百", "千"];

    /// <summary>
    /// 清掉語音引擎念不出來的東西：造字區罕字（台語版最多）、零寬字元；
    /// 換行直接拿掉（中文換行不是斷詞，留空白反而多停一拍），其他空白摺成一個半角空格，前後不留空白。
    /// </summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        var builder = new StringBuilder(text.Length);
        var space = false;

        foreach (var ch in text)
        {
            // U+E000–U+F8FF 是造字區：這些字只存在特定字型裡，SAPI 只會停頓或念錯。
            if (ch is >= '\uE000' and <= '\uF8FF') continue;
            if (ch is '\u200B' or '\uFEFF' or '\u00AD') continue;

            // 經文檔的一節一行：換行是排版，不是詞與詞之間的空白。
            if (ch is '\r' or '\n') continue;

            if (char.IsWhiteSpace(ch))
            {
                space = builder.Length > 0;
                continue;
            }

            if (space)
            {
                builder.Append(' ');
                space = false;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }

    /// <summary>
    /// 阿拉伯數字轉中文念法（0–9999）。章號、節號都走這裡：
    /// SAPI 的華語語音念「第 101 節」常常斷成「第一百零一」以外的節奏，轉好再送進去比較穩。
    /// </summary>
    public static string Number(int value)
    {
        if (value is < 0 or > 9999) return value.ToString(CultureInfo.InvariantCulture);
        if (value == 0) return DigitNames[0];

        var digits = value.ToString(CultureInfo.InvariantCulture);
        var builder = new StringBuilder();
        var pendingZero = false;

        for (var index = 0; index < digits.Length; index++)
        {
            var digit = digits[index] - '0';
            var unit = digits.Length - 1 - index;

            if (digit == 0)
            {
                // 中間的 0 只念一次「零」；末尾的 0 不念（一百一十，不是一百一十零）。
                pendingZero = builder.Length > 0;
                continue;
            }

            if (pendingZero)
            {
                builder.Append(DigitNames[0]);
                pendingZero = false;
            }

            builder.Append(DigitNames[digit]);
            builder.Append(UnitNames[unit]);
        }

        // 「一十」念「十」：10 是「十」、11 是「十一」，不是「一十」「一十一」。
        if (builder.Length >= 2 && builder[0] == '一' && builder[1] == '十') builder.Remove(0, 1);

        return builder.ToString();
    }

    /// <summary>章開頭：「創世記，第一章。」逗號讓語音先停半拍，書名與章號不會黏在一起。</summary>
    public static string AnnounceChapter(BibleBook book, int chapter) =>
        $"{book.Name}，第{Number(chapter)}章。";

    /// <summary>節號：單節「第三節。」；範圍節「第五到十五節。」（台語版的 5-15 只念一次）。</summary>
    public static string AnnounceVerse(int start, int end) =>
        end > start ? $"第{Number(start)}到{Number(end)}節。" : $"第{Number(start)}節。";
}
