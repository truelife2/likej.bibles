using System.Globalization;

namespace LikeJ.Bibles.Core;

/// <summary>
/// 一筆年份的依據。畫面上要把「經文直接寫的」和「後人推的」分清楚，
/// 不然推算會被讀成經文，史料也會被當成聖經。
/// </summary>
public enum PersonYearBasis
{
    /// <summary>經文直接給出年數，例如「大衛作王四十年」。</summary>
    Scripture,

    /// <summary>由經文年數加總或回推，例如族譜、出埃及後 480 年。</summary>
    Derived,

    /// <summary>拉比傳統的整理，例如 Seder Olam 的創世 AM 1。</summary>
    Tradition,

    /// <summary>聖經沒有給絕對年，用亞述、巴比倫、羅馬等外部史料定年。</summary>
    Historical,

    /// <summary>聖經只記名字，沒有生年、卒年或享年。</summary>
    Unknown,
}

/// <summary>四級依據的顯示文字；人物事件與聖經事件共用同一套說法。</summary>
public static class PersonYearBasisText
{
    public static string Of(PersonYearBasis basis) => basis switch
    {
        PersonYearBasis.Scripture => "經文直述",
        PersonYearBasis.Derived => "經文推算",
        PersonYearBasis.Tradition => "傳統",
        PersonYearBasis.Historical => "史料",
        _ => "未記載",
    };
}

/// <summary>
/// 人物年表的一筆：某位人物在某一年發生的一件事。
/// <see cref="GregorianYear"/> 用天文年號（0＝西元前 1 年），與 <see cref="GregorianDate"/> 一致。
/// </summary>
public sealed record PersonEvent(
    string Person,
    string Alias,
    string Period,
    string Event,
    int GregorianYear,
    int HebrewYear,
    PersonYearBasis Basis,
    string Reference,
    string Note)
{
    /// <summary>「大衛」或「大衛（別名）」。別名空白時不加括號。</summary>
    public string PersonDisplay => Alias.Length == 0 ? Person : $"{Person}（{Alias}）";

    /// <summary>「前 1010」或「30」；清單與明細都用這個寫法，不再加「西元」兩字。</summary>
    public string YearText => GregorianYear <= 0 ? $"前 {1 - GregorianYear}" : GregorianYear.ToString(CultureInfo.InvariantCulture);

    /// <summary>「AM 2751」。</summary>
    public string HebrewYearText => $"AM {HebrewYear}";

    /// <summary>四級依據的顯示文字。</summary>
    public string BasisText => PersonYearBasisText.Of(Basis);

    /// <summary>
    /// 事件表只留歷史／大事，不把每個人的出生、去世都列成一筆；
    /// 出生與去世屬生歿資料，交給人物清單呈現。
    /// </summary>
    public bool IsHistorical => Event is not ("出生" or "去世");

    /// <summary>
    /// 人物清單只放這個人自己的事件；出生與去世屬生歿資料，交給人物清單呈現。
    /// 聖經大事（洪水、出埃及、釘十字架…）另有 <see cref="SacredEvents"/>，不混進人物事件。
    /// </summary>
    public bool IsPersonal => Event is not ("出生" or "去世");

    public bool IsLifeEvent => Event is "出生" or "去世";

    /// <summary>事件清單的標題：資料裡的「被造」在同一個事件清單顯示為「創世」。</summary>
    public string EventTitle => Event == "被造" ? "創世" : Event;

    /// <summary>
    /// 曆法格子要放誰的名字。「生X」記在父母身上，但那年真正新增的是 X，
    /// 所以格子與人物卡顯示孩子，事件文字仍是「出生」，父母寫在備註。
    /// </summary>
    public string LabelPerson =>
        Event.Length > 1 && Event[0] == '生' ? Event[1..] : Person;

    public string CalendarEventText =>
        Event.Length > 1 && Event[0] == '生' ? "出生" : EventTitle;

    /// <summary>這筆適不適合用搜尋字串找到：人物、別名、事件、經文、備註都算。</summary>
    public bool Matches(string query) =>
        Person.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Alias.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Period.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Event.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Reference.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Note.Contains(query, StringComparison.OrdinalIgnoreCase)
        || YearText.Contains(query, StringComparison.OrdinalIgnoreCase)
        || BasisText.Contains(query, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 同一年內依經文順序排事件；洪水、進方舟、方舟停在亞拉臘才不會被事件名稱打亂。
    /// 參照解析不到時排到最後。
    /// </summary>
    public int ReferenceOrder => BibleReferenceOrder.Of(Reference);
}

/// <summary>同一位人物的事件，依年份排好；清單左欄用這個。</summary>
public sealed record PersonSummary(
    string Name,
    string Alias,
    string Period,
    IReadOnlyList<PersonEvent> Events)
{
    /// <summary>「大衛」或「大衛（別名）」。</summary>
    public string Display => Alias.Length == 0 ? Name : $"{Name}（{Alias}）";

    /// <summary>最早與最晚事件的西元年，例如「前 1010–前 970」。</summary>
    public string YearRangeText
    {
        get
        {
            var first = Events[0].YearText;
            var last = Events[^1].YearText;
            return first == last ? first : $"{first}–{last}";
        }
    }

    /// <summary>「王國・3 筆」。</summary>
    public string Subtitle => $"{Period}・{Events.Count} 筆";

    public bool Matches(string query) =>
        Name.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Alias.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Period.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Events.Any(item => item.Matches(query));
}

/// <summary>
/// 讀取 data\人物\人物年表.tsv 並整理成人物清單。
/// 欄位：人物、別名、期別、事件、西元年、希伯來年、依據、經文、備註。
/// 西元年寫「前3761」或「30」；空白列、# 註解與欄位不足的列都略過。
/// </summary>
public static class PersonTimeline
{
    public const string FolderName = "人物";

    public const string FileName = "人物年表.tsv";

    /// <summary>畫面上期別篩選的順序；資料裡出現別的期別時接在後面。</summary>
    public static readonly IReadOnlyList<string> Periods =
    [
        "族長",
        "出埃及",
        "士師",
        "王國",
        "被擄歸回",
        "新約",
    ];

    /// <summary>從 data\聖經 推出同層的 data\人物。</summary>
    public static string ResolveFolder(string? bibleDataRoot)
    {
        if (string.IsNullOrWhiteSpace(bibleDataRoot)) return FolderName;

        var parent = Path.GetDirectoryName(Path.GetFullPath(bibleDataRoot));
        return Path.Combine(parent ?? bibleDataRoot, FolderName);
    }

    /// <summary>讀取資料夾裡的年表；資料夾或檔案不存在時回傳空清單。</summary>
    public static IReadOnlyList<PersonEvent> Load(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return [];

        var file = Path.Combine(folder, FileName);
        return File.Exists(file) ? Parse(File.ReadAllText(file)) : [];
    }

    /// <summary>解析整份 TSV；排序依西元年、希伯來年、人物。</summary>
    public static IReadOnlyList<PersonEvent> Parse(string text)
    {
        var events = new List<PersonEvent>();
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
            if (columns.Length < 9) continue;

            var person = columns[0].Trim();
            var alias = NormalizeAlias(columns[1]);
            var period = columns[2].Trim();
            var name = columns[3].Trim();

            // 第一列是表頭；人物欄寫「人物」、西元年不是數字，會在下面自然被排除。
            if (person.Length == 0 || name.Length == 0) continue;
            if (!TryParseGregorianYear(columns[4], out var gregorianYear)) continue;
            if (!int.TryParse(columns[5].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var hebrewYear))
                continue;
            if (!TryParseBasis(columns[6], out var basis)) continue;

            events.Add(new PersonEvent(
                person,
                alias,
                period,
                name,
                gregorianYear,
                hebrewYear,
                basis,
                columns[7].Trim(),
                columns[8].Trim()));
        }

        return
        [
            .. events
                .OrderBy(item => item.GregorianYear)
                .ThenBy(item => item.HebrewYear)
                .ThenBy(item => item.ReferenceOrder)
                .ThenBy(item => item.Person, StringComparer.Ordinal)
                .ThenBy(item => item.Event, StringComparer.Ordinal),
        ];
    }

    public static string Save(string folder, IReadOnlyList<PersonEvent> events)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, FileName);
            var builder = new System.Text.StringBuilder();
            builder.Append("人物\t別名\t期別\t事件\t西元年\t希伯來年\t依據\t經文\t備註\n");

            foreach (var item in events)
                builder.Append(FormatLine(item)).Append('\n');

            File.WriteAllText(path, builder.ToString(), new System.Text.UTF8Encoding(false));
            return string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "事件年表存檔失敗：" + ex.Message;
        }
    }

    static string FormatLine(PersonEvent item) =>
        string.Join('\t',
            Clean(item.Person),
            item.Alias.Length == 0 ? "-" : Clean(item.Alias),
            Clean(item.Period),
            Clean(item.Event),
            item.GregorianYear <= 0 ? $"前{1 - item.GregorianYear}" : item.GregorianYear.ToString(),
            item.HebrewYear.ToString(),
            FormatBasis(item.Basis),
            Clean(item.Reference),
            Clean(item.Note));

    static string Clean(string text) =>
        text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

    internal static string FormatBasis(PersonYearBasis basis) => basis switch
    {
        PersonYearBasis.Scripture => "經文",
        PersonYearBasis.Derived => "推算",
        PersonYearBasis.Tradition => "傳統",
        PersonYearBasis.Historical => "史料",
        _ => "未記載",
    };

    /// <summary>
    /// 目前只把創世記能由經文年數推出的年份放上曆法。
    /// 出埃及以後的絕對年要先選定年表，暫時不標、也不放進年格。
    /// </summary>
    public static bool HasScriptureDatableYear(PersonEvent item) => item.Period == "族長";

    /// <summary>事件表用：依期別與搜尋字串篩選單筆事件，不彙總成人物。</summary>
    public static IReadOnlyList<PersonEvent> FilterEvents(
        IReadOnlyList<PersonEvent> events,
        string? period,
        string? query,
        bool historicalOnly = false)
    {
        var text = (query ?? string.Empty).Trim();
        var allPeriods = string.IsNullOrWhiteSpace(period) || period == "全部";

        return
        [
            .. events
                .Where(item => allPeriods || item.Period == period)
                .Where(item => !historicalOnly || item.IsHistorical)
                .Where(item => text.Length == 0 || item.Matches(text)),
        ];
    }

    /// <summary>把事件整理成人物；人物依最早事件排序。</summary>
    public static IReadOnlyList<PersonSummary> Summarize(IReadOnlyList<PersonEvent> events) =>
    [
        .. events
            .GroupBy(item => item.Person, StringComparer.Ordinal)
            .Select(group =>
            {
                var ordered = group
                    .OrderBy(item => item.GregorianYear)
                    .ThenBy(item => item.HebrewYear)
                    .ThenBy(item => item.ReferenceOrder)
                    .ToList();
                var first = ordered[0];

                return new PersonSummary(first.Person, first.Alias, first.Period, ordered);
            })
            .OrderBy(person => person.Events[0].GregorianYear)
            .ThenBy(person => person.Name, StringComparer.Ordinal),
    ];

    /// <summary>
    /// 依期別與搜尋字串篩選；期別空白或「全部」代表不篩，
    /// 搜尋字串會比對人物、別名、事件、經文與備註。
    /// </summary>
    public static IReadOnlyList<PersonSummary> Filter(
        IReadOnlyList<PersonEvent> events,
        string? period,
        string? query)
    {
        var text = (query ?? string.Empty).Trim();
        var allPeriods = string.IsNullOrWhiteSpace(period) || period == "全部";

        return
        [
            .. Summarize(events)
                .Where(person => allPeriods || person.Period == period)
                .Where(person => text.Length == 0 || person.Matches(text)),
        ];
    }

    /// <summary>資料裡實際出現的期別，依 <see cref="Periods"/> 的順序，未知的接在後面。</summary>
    public static IReadOnlyList<string> PeriodsIn(IReadOnlyList<PersonEvent> events)
    {
        var present = events.Select(item => item.Period).Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);

        return
        [
            .. Periods.Where(present.Contains),
            .. present.Where(period => !Periods.Contains(period)).Order(StringComparer.Ordinal),
        ];
    }

    static string NormalizeAlias(string value)
    {
        var alias = value.Trim();
        return alias is "" or "-" or "—" or "無" ? string.Empty : alias;
    }

    /// <summary>「前3761」「西元前 3761」「前 3761」都是西元前；「30」是西元 30 年。</summary>
    internal static bool TryParseGregorianYear(string value, out int year)
    {
        year = 0;
        var text = value.Trim();
        if (text.Length == 0) return false;

        var beforeCommonEra = false;
        foreach (var prefix in new[] { "西元前", "公元前", "前" })
        {
            if (!text.StartsWith(prefix, StringComparison.Ordinal)) continue;

            beforeCommonEra = true;
            text = text[prefix.Length..].Trim();
            break;
        }

        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) || number < 1)
            return false;

        // 天文年號：西元前 1 年＝0，西元前 3761 年＝-3760。
        year = beforeCommonEra ? 1 - number : number;
        return true;
    }

    internal static bool TryParseBasis(string value, out PersonYearBasis basis)
    {
        switch (value.Trim())
        {
            case "經文" or "經文直述" or "直述":
                basis = PersonYearBasis.Scripture;
                return true;
            case "推算" or "經文推算":
                basis = PersonYearBasis.Derived;
                return true;
            case "傳統":
                basis = PersonYearBasis.Tradition;
                return true;
            case "史料" or "學術":
                basis = PersonYearBasis.Historical;
                return true;
            default:
                basis = PersonYearBasis.Historical;
                return false;
        }
    }
}
