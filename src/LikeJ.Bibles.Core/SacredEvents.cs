using System.Globalization;

namespace LikeJ.Bibles.Core;

/// <summary>
/// 聖經歷史大事（創世、洪水、出埃及、釘十字架…）：記錄事件本身，不屬於某位人物。
/// 和世界歷史、自訂事件一樣是「事件」，有自己的期別、年份、依據與經文。
/// </summary>
public sealed record SacredEvent(
    string Title,
    string Period,
    int GregorianYear,
    int HebrewYear,
    PersonYearBasis Basis,
    string Reference,
    string Note)
{
    /// <summary>「前 3761」或「30」。</summary>
    public string YearText => GregorianYear <= 0
        ? $"前 {1 - GregorianYear}"
        : GregorianYear.ToString(CultureInfo.InvariantCulture);

    /// <summary>「AM 1656」。</summary>
    public string HebrewYearText => $"AM {HebrewYear}";

    /// <summary>四級依據的顯示文字。</summary>
    public string BasisText => PersonYearBasisText.Of(Basis);

    /// <summary>同年事件依經文順序排；解析不到排最後。</summary>
    public int ReferenceOrder => BibleReferenceOrder.Of(Reference);

    public bool Matches(string query) =>
        Title.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Period.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Reference.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Note.Contains(query, StringComparison.OrdinalIgnoreCase)
        || YearText.Contains(query, StringComparison.OrdinalIgnoreCase)
        || HebrewYearText.Contains(query, StringComparison.OrdinalIgnoreCase)
        || BasisText.Contains(query, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// 讀寫 <c>data\人物\聖經事件.tsv</c>：事件、期別、西元年、希伯來年、依據、經文、備註。
/// 事件自己就是主角，不再掛在人物底下。
/// </summary>
public static class SacredEvents
{
    public const string FileName = "聖經事件.tsv";

    const string Header = "事件\t期別\t西元年\t希伯來年\t依據\t經文\t備註";

    /// <summary>表單的依據選項；寫回檔案時沿用人物年表的簡寫。</summary>
    public static readonly IReadOnlyList<string> Bases =
    [
        "經文直述",
        "經文推算",
        "傳統",
        "史料",
    ];

    public static string ResolveFolder(string? bibleDataRoot) =>
        PersonTimeline.ResolveFolder(bibleDataRoot);

    public static IReadOnlyList<SacredEvent> Load(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return [];

        var file = Path.Combine(folder, FileName);
        return File.Exists(file) ? Parse(File.ReadAllText(file)) : [];
    }

    /// <summary>解析整份 TSV；排序依西元年、希伯來年、經文順序。</summary>
    public static IReadOnlyList<SacredEvent> Parse(string text)
    {
        var events = new List<SacredEvent>();
        var firstLine = true;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');

            if (firstLine)
            {
                line = line.TrimStart('\uFEFF');
                firstLine = false;
            }

            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;

            var columns = line.Split('\t');
            if (columns.Length < 7) continue;

            var title = columns[0].Trim();
            var period = columns[1].Trim();
            if (title.Length == 0 || period.Length == 0) continue;
            if (!PersonTimeline.TryParseGregorianYear(columns[2], out var gregorianYear)) continue;
            if (!int.TryParse(columns[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var hebrewYear))
                continue;
            if (!PersonTimeline.TryParseBasis(columns[4], out var basis)) continue;

            events.Add(new SacredEvent(
                title,
                period,
                gregorianYear,
                hebrewYear,
                basis,
                columns[5].Trim(),
                columns[6].Trim()));
        }

        return
        [
            .. events
                .OrderBy(item => item.GregorianYear)
                .ThenBy(item => item.HebrewYear)
                .ThenBy(item => item.ReferenceOrder)
                .ThenBy(item => item.Title, StringComparer.Ordinal),
        ];
    }

    /// <summary>建立一筆聖經事件；事件、期別、希伯來年、經文必填。</summary>
    public static bool TryCreate(
        string? title,
        string? period,
        string? hebrewYearText,
        string? basisText,
        string? reference,
        string? note,
        out SacredEvent? item,
        out string error)
    {
        item = null;
        title = (title ?? string.Empty).Trim();
        period = (period ?? string.Empty).Trim();
        reference = (reference ?? string.Empty).Trim();

        if (title.Length == 0)
        {
            error = "請填事件。";
            return false;
        }

        if (period.Length == 0)
        {
            error = "請選期別。";
            return false;
        }

        if (!int.TryParse(hebrewYearText?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var hebrewYear)
            || hebrewYear < 1)
        {
            error = "希伯來年請填正整數，例如 1656。";
            return false;
        }

        if (!PersonTimeline.TryParseBasis(basisText ?? string.Empty, out var basis))
        {
            error = "請選依據。";
            return false;
        }

        if (!BibleReference.TryParseMany(reference, out _))
        {
            error = "經文請用「創 7:6」或「太 1:1；路 3:23」這種格式。";
            return false;
        }

        item = new SacredEvent(
            title,
            period,
            hebrewYear - 3760,
            hebrewYear,
            basis,
            reference,
            (note ?? string.Empty).Trim());
        error = string.Empty;
        return true;
    }

    public static string Save(string folder, IReadOnlyList<SacredEvent> events)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, FileName);
            var builder = new System.Text.StringBuilder();
            builder.Append(Header).Append('\n');

            foreach (var item in events)
                builder.Append(FormatLine(item)).Append('\n');

            File.WriteAllText(path, builder.ToString(), new System.Text.UTF8Encoding(false));
            return string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "聖經事件存檔失敗：" + ex.Message;
        }
    }

    /// <summary>依期別與搜尋字串篩選；期別空白或「全部」代表不篩。</summary>
    public static IReadOnlyList<SacredEvent> Filter(
        IReadOnlyList<SacredEvent> events,
        string? period,
        string? query)
    {
        var text = (query ?? string.Empty).Trim();
        var allPeriods = string.IsNullOrWhiteSpace(period) || period == "全部";

        return
        [
            .. events
                .Where(item => allPeriods || item.Period == period)
                .Where(item => text.Length == 0 || item.Matches(text)),
        ];
    }

    /// <summary>資料裡實際出現的期別，依 <see cref="PersonTimeline.Periods"/> 的順序，未知的接在後面。</summary>
    public static IReadOnlyList<string> PeriodsIn(IReadOnlyList<SacredEvent> events)
    {
        var present = events.Select(item => item.Period).Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);

        return
        [
            .. PersonTimeline.Periods.Where(present.Contains),
            .. present.Where(period => !PersonTimeline.Periods.Contains(period)).Order(StringComparer.Ordinal),
        ];
    }

    static string FormatLine(SacredEvent item) =>
        string.Join('\t',
            Clean(item.Title),
            Clean(item.Period),
            item.GregorianYear <= 0 ? $"前{1 - item.GregorianYear}" : item.GregorianYear.ToString(),
            item.HebrewYear.ToString(),
            PersonTimeline.FormatBasis(item.Basis),
            Clean(item.Reference),
            Clean(item.Note));

    static string Clean(string text) =>
        text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
}
