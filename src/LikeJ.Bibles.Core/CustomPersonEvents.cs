namespace LikeJ.Bibles.Core;

/// <summary>
/// 自訂人物的事件：姓名、事件、西元日期、備註。
/// 跟聖經人物的「人物事件」一樣有日期與說明，但不混進聖經年表。
/// </summary>
public sealed record CustomPersonEvent(
    string Person,
    string Title,
    GregorianDate Date,
    string Note)
{
    public int HebrewYear => HebrewCalendarMath.YearOf(Date);

    public string DateText => $"{Date.Year}/{Date.Month}/{Date.Day}";

    public string HebrewYearText => $"AM {HebrewYear}";

    public bool Matches(string query) =>
        Person.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Title.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Note.Contains(query, StringComparison.OrdinalIgnoreCase)
        || DateText.Contains(query, StringComparison.OrdinalIgnoreCase)
        || HebrewYearText.Contains(query, StringComparison.OrdinalIgnoreCase);
}

/// <summary>讀寫 <c>data\人物\自訂人物事件.tsv</c>：姓名、事件、西元日期、備註。</summary>
public static class CustomPersonEvents
{
    public const string FileName = "自訂人物事件.tsv";

    const string Header = "姓名\t事件\t西元日期\t備註";

    public static string ResolveFolder(string? bibleDataRoot) =>
        PersonTimeline.ResolveFolder(bibleDataRoot);

    public static IReadOnlyList<CustomPersonEvent> Load(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return [];

        var path = Path.Combine(folder, FileName);
        return File.Exists(path) ? Parse(File.ReadAllText(path)) : [];
    }

    public static IReadOnlyList<CustomPersonEvent> Parse(string text)
    {
        var events = new List<CustomPersonEvent>();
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
            if (fields.Length < 4) continue;

            var person = fields[0].Trim();
            var title = fields[1].Trim();
            if (person.Length == 0 || person == "姓名" || title.Length == 0) continue;

            if (!CustomEvents.TryParseDate(fields[2], out var date)) continue;

            events.Add(new CustomPersonEvent(person, title, date, fields[3].Trim()));
        }

        events.Sort((left, right) =>
        {
            var byDate = left.Date.DayNumber.CompareTo(right.Date.DayNumber);
            if (byDate != 0) return byDate;

            var byPerson = string.Compare(left.Person, right.Person, StringComparison.Ordinal);
            return byPerson != 0 ? byPerson : string.Compare(left.Title, right.Title, StringComparison.Ordinal);
        });

        return events;
    }

    public static bool TryCreate(
        string? person,
        string? title,
        string? dateText,
        string? note,
        out CustomPersonEvent? item,
        out string error)
    {
        item = null;
        person = (person ?? string.Empty).Trim();
        title = (title ?? string.Empty).Trim();

        if (person.Length == 0)
        {
            error = "請指定人物。";
            return false;
        }

        if (title.Length == 0)
        {
            error = "請填事件名稱。";
            return false;
        }

        if (!CustomEvents.TryParseDate(dateText, out var date))
        {
            error = "日期請用 1981/4/26 這種格式。";
            return false;
        }

        item = new CustomPersonEvent(person, title, date, (note ?? string.Empty).Trim());
        error = string.Empty;
        return true;
    }

    public static string Append(string folder, CustomPersonEvent item)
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

    public static string Save(string folder, IReadOnlyList<CustomPersonEvent> items)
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

    static string FormatLine(CustomPersonEvent item) =>
        $"{Clean(item.Person)}\t{Clean(item.Title)}\t{item.DateText}\t{Clean(item.Note)}";

    static string Clean(string value) =>
        value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
}
