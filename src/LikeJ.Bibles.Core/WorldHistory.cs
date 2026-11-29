namespace LikeJ.Bibles.Core;

/// <summary>
/// 世界歷史的一筆事件。年份用西元（可為西元前），同時換算成希伯來年，
/// 讓同一筆事件可以標在六千年表上。
/// </summary>
public sealed record WorldEvent(
    string Event,
    string Category,
    int GregorianYear,
    int HebrewYear,
    string Note)
{
    public string YearText => GregorianYear <= 0 ? $"前 {1 - GregorianYear}" : GregorianYear.ToString();

    public string HebrewYearText => $"AM {HebrewYear}";

    public bool Matches(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;

        var text = string.Join(' ', Event, Category, YearText, HebrewYearText, Note);
        return text.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// data\人物\世界歷史.tsv 的讀取與查詢。資料只放重要時間點，不是完整世界史；
/// 西元年由外部史料定年，希伯來年由曆法換算。
/// </summary>
public static class WorldHistory
{
    public const string FileName = "世界歷史.tsv";

    public static readonly IReadOnlyList<string> Categories =
    [
        "上古", "希臘", "羅馬", "中世紀", "近代", "現代",
    ];

    public static string ResolveFolder(string? bibleDataRoot) =>
        PersonTimeline.ResolveFolder(bibleDataRoot);

    public static IReadOnlyList<WorldEvent> Load(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return [];

        var path = Path.Combine(folder, FileName);
        return File.Exists(path) ? Parse(File.ReadAllText(path)) : [];
    }

    public static IReadOnlyList<WorldEvent> Parse(string text)
    {
        var events = new List<WorldEvent>();
        if (string.IsNullOrWhiteSpace(text)) return events;

        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].TrimEnd('\r');
            if (index == 0) line = line.TrimStart('\uFEFF');
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;

            var fields = line.Split('\t');
            if (fields.Length < 4) continue;
            if (index == 0 && fields[0].Trim() == "事件") continue;

            var name = fields[0].Trim();
            var category = fields[1].Trim();
            if (name.Length == 0 || category.Length == 0) continue;
            if (!PersonTimeline.TryParseGregorianYear(fields[2], out var gregorianYear)) continue;

            int hebrewYear;
            try
            {
                hebrewYear = HebrewCalendarMath.YearOf(new GregorianDate(gregorianYear, 12, 31));
            }
            catch (ArgumentOutOfRangeException)
            {
                continue;
            }

            events.Add(new WorldEvent(
                name,
                category,
                gregorianYear,
                hebrewYear,
                fields[3].Trim()));
        }

        events.Sort((left, right) =>
        {
            var byHebrew = left.HebrewYear.CompareTo(right.HebrewYear);
            if (byHebrew != 0) return byHebrew;

            var byGregorian = left.GregorianYear.CompareTo(right.GregorianYear);
            if (byGregorian != 0) return byGregorian;

            var byCategory = string.Compare(left.Category, right.Category, StringComparison.Ordinal);
            return byCategory != 0
                ? byCategory
                : string.Compare(left.Event, right.Event, StringComparison.Ordinal);
        });

        return events;
    }

    public static IReadOnlyList<WorldEvent> Filter(
        IReadOnlyList<WorldEvent> events,
        string? category,
        string? query)
    {
        IEnumerable<WorldEvent> result = events;

        if (!string.IsNullOrWhiteSpace(category) && category != "全部")
            result = result.Where(item => item.Category == category);

        if (!string.IsNullOrWhiteSpace(query))
            result = result.Where(item => item.Matches(query));

        return [.. result];
    }

    /// <summary>建立一筆世界歷史事件；事件、分類、西元年必填。</summary>
    public static bool TryCreate(
        string? name,
        string? category,
        string? yearText,
        string? note,
        out WorldEvent? item,
        out string error)
    {
        item = null;
        name = (name ?? string.Empty).Trim();
        category = (category ?? string.Empty).Trim();

        if (name.Length == 0)
        {
            error = "請填事件。";
            return false;
        }

        if (category.Length == 0)
        {
            error = "請選分類。";
            return false;
        }

        if (!PersonTimeline.TryParseGregorianYear(yearText ?? string.Empty, out var gregorianYear))
        {
            error = "西元年請填 1945 或 前539 這種格式。";
            return false;
        }

        int hebrewYear;
        try
        {
            hebrewYear = HebrewCalendarMath.YearOf(new GregorianDate(gregorianYear, 12, 31));
        }
        catch (ArgumentOutOfRangeException)
        {
            error = "這個年份超出曆法範圍。";
            return false;
        }

        item = new WorldEvent(name, category, gregorianYear, hebrewYear, (note ?? string.Empty).Trim());
        error = string.Empty;
        return true;
    }

    public static string Save(string folder, IReadOnlyList<WorldEvent> events)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, FileName);
            var builder = new System.Text.StringBuilder();
            builder.Append("事件\t分類\t西元年\t備註\n");

            foreach (var item in events)
                builder.Append(FormatLine(item)).Append('\n');

            File.WriteAllText(path, builder.ToString(), new System.Text.UTF8Encoding(false));
            return string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "世界歷史存檔失敗：" + ex.Message;
        }
    }

    static string FormatLine(WorldEvent item) =>
        string.Join('\t',
            Clean(item.Event),
            Clean(item.Category),
            item.GregorianYear <= 0 ? $"前{1 - item.GregorianYear}" : item.GregorianYear.ToString(),
            Clean(item.Note));

    static string Clean(string text) =>
        text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

    public static IReadOnlyList<string> CategoriesIn(IReadOnlyList<WorldEvent> events)
    {
        var present = events.Select(item => item.Category).ToHashSet(StringComparer.Ordinal);
        var ordered = Categories.Where(present.Contains).ToList();
        ordered.AddRange(present.Except(Categories).OrderBy(item => item, StringComparer.Ordinal));
        return ordered;
    }
}
