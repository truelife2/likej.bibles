namespace LikeJ.Bibles.Core;

/// <summary>
/// 使用者自己加的人物：姓名、生日期、歿日期、備註。
/// 日期存西元，曆法用換算出來的希伯來年；這份資料不混進聖經人物。
/// </summary>
public sealed record CustomPerson(
    string Name,
    GregorianDate? BirthDate,
    GregorianDate? DeathDate,
    string Note)
{
    /// <summary>這位自訂人物的事件；由 ViewModel 從自訂人物事件檔接上，不寫回人物檔。</summary>
    public IReadOnlyList<CustomPersonEvent> Events { get; init; } = [];

    public bool HasEvents => Events.Count > 0;

    public bool HasBirth => BirthDate is not null;

    public bool HasDeath => DeathDate is not null;

    public int? BirthHebrewYear => BirthDate is { } date ? HebrewCalendarMath.YearOf(date) : null;

    public int? DeathHebrewYear => DeathDate is { } date ? HebrewCalendarMath.YearOf(date) : null;

    public string BirthText => BirthDate is { } date ? $"{date.Year}/{date.Month}/{date.Day}" : "未填";

    public string DeathText => DeathDate is { } date ? $"{date.Year}/{date.Month}/{date.Day}" : "未填";

    public string BirthHebrewText => BirthHebrewYear is { } year ? $"AM {year}" : string.Empty;

    public string DeathHebrewText => DeathHebrewYear is { } year ? $"AM {year}" : string.Empty;

    public string LifeRangeText =>
        BirthDate is not null && DeathDate is not null ? $"{BirthText}–{DeathText}"
        : BirthDate is not null ? $"{BirthText} 生"
        : DeathDate is not null ? $"{DeathText} 歿"
        : "未填日期";

    public bool Matches(string query) =>
        Name.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Note.Contains(query, StringComparison.OrdinalIgnoreCase)
        || BirthText.Contains(query, StringComparison.OrdinalIgnoreCase)
        || DeathText.Contains(query, StringComparison.OrdinalIgnoreCase)
        || BirthHebrewText.Contains(query, StringComparison.OrdinalIgnoreCase)
        || DeathHebrewText.Contains(query, StringComparison.OrdinalIgnoreCase);
}

/// <summary>讀寫 <c>data\人物\自訂人物.tsv</c>：姓名、生日期、歿日期、備註。</summary>
public static class CustomPeople
{
    public const string FileName = "自訂人物.tsv";

    const string Header = "姓名\t生日期\t歿日期\t備註";

    public static string ResolveFolder(string? bibleDataRoot) =>
        PersonTimeline.ResolveFolder(bibleDataRoot);

    public static IReadOnlyList<CustomPerson> Load(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return [];

        var path = Path.Combine(folder, FileName);
        return File.Exists(path) ? Parse(File.ReadAllText(path)) : [];
    }

    public static IReadOnlyList<CustomPerson> Parse(string text)
    {
        var people = new List<CustomPerson>();
        if (string.IsNullOrWhiteSpace(text)) return people;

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

            var name = fields[0].Trim();
            if (name.Length == 0 || name == "姓名") continue;

            if (!TryParseOptionalDate(fields[1], out var birth)) continue;
            if (!TryParseOptionalDate(fields[2], out var death)) continue;

            people.Add(new CustomPerson(name, birth, death, fields[3].Trim()));
        }

        people.Sort((left, right) =>
        {
            var leftDate = left.BirthDate?.DayNumber ?? int.MaxValue;
            var rightDate = right.BirthDate?.DayNumber ?? int.MaxValue;
            var byDate = leftDate.CompareTo(rightDate);
            return byDate != 0 ? byDate : string.Compare(left.Name, right.Name, StringComparison.Ordinal);
        });

        return people;
    }

    public static bool TryCreate(
        string? name,
        string? birthText,
        string? deathText,
        string? note,
        out CustomPerson? item,
        out string error)
    {
        item = null;
        name = (name ?? string.Empty).Trim();

        if (name.Length == 0)
        {
            error = "請填姓名。";
            return false;
        }

        if (!TryParseOptionalDate(birthText, out var birth))
        {
            error = "生日期請用 1981/4/26 這種格式，或留空。";
            return false;
        }

        if (!TryParseOptionalDate(deathText, out var death))
        {
            error = "歿日期請用 1981/4/26 這種格式，或留空。";
            return false;
        }

        if (birth is { } b && death is { } d && d.DayNumber < b.DayNumber)
        {
            error = "歿日期不能早於生日期。";
            return false;
        }

        if (birth is null && death is null && string.IsNullOrWhiteSpace(note))
        {
            error = "至少要填一個日期或備註。";
            return false;
        }

        item = new CustomPerson(name, birth, death, (note ?? string.Empty).Trim());
        error = string.Empty;
        return true;
    }

    public static string Append(string folder, CustomPerson item)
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

    public static string Save(string folder, IReadOnlyList<CustomPerson> items)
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

    static string FormatLine(CustomPerson item) =>
        $"{Clean(item.Name)}\t{FormatDate(item.BirthDate)}\t{FormatDate(item.DeathDate)}\t{Clean(item.Note)}";

    static string FormatDate(GregorianDate? date) =>
        date is { } value ? $"{value.Year}/{value.Month}/{value.Day}" : "—";

    static string Clean(string value) =>
        value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

    static bool TryParseOptionalDate(string? text, out GregorianDate? date)
    {
        date = null;
        if (string.IsNullOrWhiteSpace(text)) return true;

        var trimmed = text.Trim();
        if (trimmed is "—" or "-" or "未填" or "未記載") return true;

        if (!CustomEvents.TryParseDate(trimmed, out var parsed)) return false;

        date = parsed;
        return true;
    }
}
