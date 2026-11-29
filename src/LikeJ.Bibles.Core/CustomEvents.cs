namespace LikeJ.Bibles.Core;

/// <summary>
/// 使用者自己加的歷史事件：事件、西元日期、備註。
/// 和世界歷史一樣是「事件」，不屬於某個人物；這份資料不混進聖經事件或世界歷史。
/// </summary>
public sealed record CustomEvent(string Title, GregorianDate Date, string Note)
{
    public int HebrewYear => HebrewCalendarMath.YearOf(Date);

    public string Display => Title;

    public string DateText => $"{Date.Year}/{Date.Month}/{Date.Day}";

    public string HebrewYearText => $"AM {HebrewYear}";

    public bool Matches(string query) =>
        Title.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Note.Contains(query, StringComparison.OrdinalIgnoreCase)
        || DateText.Contains(query, StringComparison.OrdinalIgnoreCase)
        || HebrewYearText.Contains(query, StringComparison.OrdinalIgnoreCase);
}

/// <summary>讀寫 <c>data\人物\自訂事件.tsv</c>：事件、西元日期、備註。</summary>
public static class CustomEvents
{
    public const string FileName = "自訂事件.tsv";

    const string Header = "事件\t西元日期\t備註";

    public static string ResolveFolder(string? bibleDataRoot) =>
        PersonTimeline.ResolveFolder(bibleDataRoot);

    public static IReadOnlyList<CustomEvent> Load(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return [];

        var path = Path.Combine(folder, FileName);
        return File.Exists(path) ? Parse(File.ReadAllText(path)) : [];
    }

    public static IReadOnlyList<CustomEvent> Parse(string text)
    {
        var events = new List<CustomEvent>();
        if (string.IsNullOrWhiteSpace(text)) return events;

        var firstLine = true;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (firstLine)
            {
                line = line.TrimStart('\uFEFF');
                firstLine = false;
            }

            if (line.Length == 0 || line.StartsWith('#')) continue;

            var fields = line.Split('\t');
            if (fields.Length < 3) continue;

            var title = fields[0].Trim();
            if (title.Length == 0 || title == "事件") continue;

            if (!TryParseDate(fields[1], out var date)) continue;

            events.Add(new CustomEvent(title, date, fields[2].Trim()));
        }

        events.Sort((left, right) =>
        {
            var byDate = left.Date.DayNumber.CompareTo(right.Date.DayNumber);
            return byDate != 0 ? byDate : string.Compare(left.Title, right.Title, StringComparison.Ordinal);
        });

        return events;
    }

    /// <summary>建立一筆自訂事件；事件、日期必填，日期支援 1981/4/26、1981-04-26、1981.4.26。</summary>
    public static bool TryCreate(
        string? title,
        string? dateText,
        string? note,
        out CustomEvent? item,
        out string error)
    {
        item = null;
        title = (title ?? string.Empty).Trim();

        if (title.Length == 0)
        {
            error = "請填事件。";
            return false;
        }

        if (!TryParseDate(dateText, out var date))
        {
            error = "日期請用 1981/4/26 這種格式。";
            return false;
        }

        item = new CustomEvent(title, date, (note ?? string.Empty).Trim());
        error = string.Empty;
        return true;
    }

    public static string Append(string folder, CustomEvent item)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, FileName);
            var builder = new System.Text.StringBuilder();

            if (!File.Exists(path) || new FileInfo(path).Length == 0)
                builder.Append(Header).Append('\n');

            builder.Append(FormatLine(item)).Append('\n');
            File.AppendAllText(path, builder.ToString(), new System.Text.UTF8Encoding(false));
            return string.Empty;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    public static string Save(string folder, IReadOnlyList<CustomEvent> items)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var builder = new System.Text.StringBuilder();
            builder.Append(Header).Append('\n');

            foreach (var item in items)
                builder.Append(FormatLine(item)).Append('\n');

            File.WriteAllText(
                Path.Combine(folder, FileName),
                builder.ToString(),
                new System.Text.UTF8Encoding(false));

            return string.Empty;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    static string FormatLine(CustomEvent item) =>
        $"{Clean(item.Title)}\t{item.DateText}\t{Clean(item.Note)}";

    static string Clean(string value) =>
        value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

    /// <summary>解析西元日期；允許 /、-、. 分隔，月日可一位數。</summary>
    public static bool TryParseDate(string? text, out GregorianDate date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Trim().Split('/', '-', '.');
        if (parts.Length != 3) return false;
        if (!int.TryParse(parts[0], out var year)
            || !int.TryParse(parts[1], out var month)
            || !int.TryParse(parts[2], out var day))
        {
            return false;
        }

        if (year < 1 || year > GregorianDate.MaxYear) return false;
        if (month is < 1 or > 12) return false;
        if (day < 1 || day > GregorianDate.DaysInMonth(year, month)) return false;

        date = new GregorianDate(year, month, day);
        return true;
    }
}
