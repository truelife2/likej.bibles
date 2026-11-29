using System.Globalization;

namespace LikeJ.Bibles.Core;

/// <summary>
/// 一位聖經人物有記載的生年、卒年與享年。年份用 AM（從創世起算），
/// 只放得由經文年數推導的資料；沒有記載或無法推導的欄位是 null。
/// </summary>
public sealed record PersonLife(
    string Person,
    string Alias,
    string Period,
    int? BirthYear,
    int? DeathYear,
    int? Age,
    PersonYearBasis Basis,
    string Reference,
    string Note)
{
    public string PersonDisplay =>
        string.IsNullOrEmpty(Alias) || Alias == Person ? Person : $"{Person}（{Alias}）";

    public string BirthText => BirthYear is { } year ? $"AM {year}" : "未記載";

    public string DeathText => DeathYear is { } year ? $"AM {year}" : "未記載";

    public string AgeText => Age is { } age ? $"{age} 歲" : "未記載";

    public string LifeRangeText => (BirthYear, DeathYear) switch
    {
        ({ } birth, { } death) => $"AM {birth}–{death}",
        ({ } birth, null) => $"AM {birth} 生",
        (null, { } death) => $"AM {death} 卒",
        _ => "生歿未記載",
    };

    public string BasisText => Basis switch
    {
        PersonYearBasis.Scripture => "經文直述",
        PersonYearBasis.Derived => "經文推算",
        PersonYearBasis.Tradition => "傳統",
        PersonYearBasis.Historical => "史料",
        _ => "未記載",
    };

    public bool Matches(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;

        var text = string.Join(' ', Person, Alias, Period, BirthText, DeathText, AgeText,
            LifeRangeText, BasisText, Reference, Note);
        return text.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>沒有死、被神取去或升天的人；年代圖用不同色系區分。</summary>
    public bool IsTaken =>
        Note.Contains("被神取去", StringComparison.Ordinal)
        || Note.Contains("升天", StringComparison.Ordinal);
}

/// <summary>
/// data\人物\生歿年表.tsv 的讀取與查詢。只收聖經有記載生年、卒年或享年的人物；
/// 沒記載的年份留 null，不硬填。
/// </summary>
public static class PersonLives
{
    public const string FileName = "生歿年表.tsv";

    public static readonly IReadOnlyList<string> Periods =
    [
        "太古", "洪水後", "族長", "在埃及", "出埃及", "進迦南", "士師", "王國", "被擄歸回", "新約",
    ];

    /// <summary>雅各十二子的出生順序；排序時把他們排在其餘族長之後、彼此照這個順序。</summary>
    static readonly IReadOnlyDictionary<string, int> TribeOrder = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["流便"] = 1,
        ["西緬"] = 2,
        ["利未"] = 3,
        ["猶大"] = 4,
        ["但"] = 5,
        ["拿弗他利"] = 6,
        ["迦得"] = 7,
        ["亞設"] = 8,
        ["以薩迦"] = 9,
        ["西布倫"] = 10,
        ["約瑟"] = 11,
        ["便雅憫"] = 12,
    };

    /// <summary>洪水後三個兒子的先後：閃→含→雅弗，之後才排其他洪水後人物。</summary>
    static readonly IReadOnlyDictionary<string, int> FloodOrder = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["閃"] = 1,
        ["含"] = 2,
        ["雅弗"] = 3,
    };

    /// <summary>在埃及時期的先後：哥轄→暗蘭。</summary>
    static readonly IReadOnlyDictionary<string, int> EgyptOrder = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["哥轄"] = 1,
        ["暗蘭"] = 2,
    };

    /// <summary>王國時期的先後：依列王紀的次序，南國列王照登基順序。</summary>
    static readonly IReadOnlyDictionary<string, int> KingdomOrder = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["伊施波設"] = 1,
        ["大衛"] = 2,
        ["羅波安"] = 3,
        ["約沙法"] = 4,
        ["約蘭"] = 5,
        ["亞哈謝"] = 6,
        ["約阿施"] = 7,
        ["耶何耶大"] = 8,
        ["亞瑪謝"] = 9,
        ["烏西雅"] = 10,
        ["約坦"] = 11,
        ["亞哈斯"] = 12,
        ["希西家"] = 13,
        ["瑪拿西"] = 14,
        ["亞們"] = 15,
        ["約西亞"] = 16,
        ["約雅敬"] = 17,
        ["西底家"] = 18,
    };

    public static string ResolveFolder(string? bibleDataRoot) =>
        PersonTimeline.ResolveFolder(bibleDataRoot);

    public static IReadOnlyList<PersonLife> Load(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return [];

        var path = Path.Combine(folder, FileName);
        return File.Exists(path) ? Parse(File.ReadAllText(path)) : [];
    }

    public static IReadOnlyList<PersonLife> Parse(string text)
    {
        var lives = new List<PersonLife>();
        if (string.IsNullOrWhiteSpace(text)) return lives;

        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].TrimEnd('\r');
            if (index == 0) line = line.TrimStart('\uFEFF');
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;

            var fields = line.Split('\t');
            if (fields.Length < 9) continue;
            if (index == 0 && fields[0].Trim() == "人物") continue;

            var person = fields[0].Trim();
            if (person.Length == 0) continue;

            if (!TryParseYear(fields[3], out var birth)) continue;
            if (!TryParseYear(fields[4], out var death)) continue;
            if (!TryParseYear(fields[5], out var age)) continue;

            var basis = TryParseBasis(fields[6]);

            // 完全沒有年數的列只接受「未記載」依據；空列或壞列仍然跳過。
            if (birth is null && death is null && age is null && basis != PersonYearBasis.Unknown) continue;

            lives.Add(new PersonLife(
                person,
                NormalizeAlias(fields[1]),
                string.IsNullOrWhiteSpace(fields[2]) ? "未分期" : fields[2].Trim(),
                birth,
                death,
                age,
                basis,
                fields[7].Trim(),
                fields[8].Trim()));
        }

        lives.Sort((left, right) =>
        {
            // 先按期別（太古→新約）；同一期內，雅各十二子排在一般族長之後，
            // 彼此再照創世記的出生順序（流便→便雅憫）；王國照列王紀先後。
            var byPeriod = PeriodRank(left.Period).CompareTo(PeriodRank(right.Period));
            if (byPeriod != 0) return byPeriod;

            var leftFlood = FloodRank(left);
            var rightFlood = FloodRank(right);
            if (leftFlood != 0 || rightFlood != 0)
            {
                if (leftFlood == 0) return 1;
                if (rightFlood == 0) return -1;
                return leftFlood.CompareTo(rightFlood);
            }

            var leftTribe = TribeRank(left.Person);
            var rightTribe = TribeRank(right.Person);
            if (leftTribe != 0 || rightTribe != 0)
            {
                if (leftTribe == 0) return -1;
                if (rightTribe == 0) return 1;
                return leftTribe.CompareTo(rightTribe);
            }

            var leftEgypt = EgyptRank(left.Person);
            var rightEgypt = EgyptRank(right.Person);
            if (leftEgypt != 0 || rightEgypt != 0)
            {
                if (leftEgypt == 0) return -1;
                if (rightEgypt == 0) return 1;
                return leftEgypt.CompareTo(rightEgypt);
            }

            var leftKingdom = KingdomRank(left);
            var rightKingdom = KingdomRank(right);
            if (leftKingdom != 0 || rightKingdom != 0)
            {
                if (leftKingdom == 0) return -1;
                if (rightKingdom == 0) return 1;
                return leftKingdom.CompareTo(rightKingdom);
            }

            var byBirth = (left.BirthYear ?? int.MaxValue).CompareTo(right.BirthYear ?? int.MaxValue);
            if (byBirth != 0) return byBirth;
            return string.Compare(left.Person, right.Person, StringComparison.Ordinal);
        });

        return lives;
    }

    static int FloodRank(PersonLife life)
    {
        if (life.Period != "洪水後") return 0;
        return FloodOrder.TryGetValue(life.Person, out var rank) ? rank : 0;
    }

    static int TribeRank(string person) =>
        TribeOrder.TryGetValue(person, out var rank) ? rank : 0;

    static int EgyptRank(string person) =>
        EgyptOrder.TryGetValue(person, out var rank) ? rank : 0;

    static int KingdomRank(PersonLife life)
    {
        if (life.Period != "王國") return 0;
        return KingdomOrder.TryGetValue(life.Person, out var rank) ? rank : int.MaxValue;
    }

    static int PeriodRank(string period)
    {
        for (var index = 0; index < Periods.Count; index++)
        {
            if (Periods[index] == period) return index;
        }

        return int.MaxValue;
    }

    public static IReadOnlyList<PersonLife> Filter(
        IReadOnlyList<PersonLife> lives,
        string? period,
        string? query)
    {
        IEnumerable<PersonLife> result = lives;

        if (!string.IsNullOrWhiteSpace(period) && period != "全部")
            result = result.Where(item => item.Period == period);

        if (!string.IsNullOrWhiteSpace(query))
            result = result.Where(item => item.Matches(query));

        return [.. result];
    }

    public static IReadOnlyList<string> PeriodsIn(IReadOnlyList<PersonLife> lives)
    {
        var present = lives.Select(item => item.Period).ToHashSet(StringComparer.Ordinal);
        var ordered = Periods.Where(present.Contains).ToList();
        ordered.AddRange(present.Except(Periods).OrderBy(item => item, StringComparer.Ordinal));
        return ordered;
    }

    public static bool TryCreate(
        string? person,
        string? alias,
        string? period,
        string? birthText,
        string? deathText,
        string? ageText,
        string? reference,
        string? note,
        PersonYearBasis basis,
        out PersonLife? item,
        out string error)
    {
        item = null;
        person = (person ?? string.Empty).Trim();
        period = (period ?? string.Empty).Trim();
        reference = (reference ?? string.Empty).Trim();

        if (person.Length == 0)
        {
            error = "請填人物。";
            return false;
        }

        if (period.Length == 0)
        {
            error = "請選期別。";
            return false;
        }

        if (!TryParseYear(birthText ?? string.Empty, out var birth)
            || !TryParseYear(deathText ?? string.Empty, out var death)
            || !TryParseYear(ageText ?? string.Empty, out var age))
        {
            error = "生年、卒年、享年請填正整數或留空。";
            return false;
        }

        if (reference.Length > 0 && !BibleReference.TryParseMany(reference, out _))
        {
            error = "經文請用「創 5:3」或「創 5:3；路 3:23」這種格式，或留空。";
            return false;
        }

        if (birth is not null && death is not null && death < birth)
        {
            error = "卒年不可早於生年。";
            return false;
        }

        if (birth is null && death is null && age is null && reference.Length == 0 && ((note ?? string.Empty).Trim()).Length == 0)
        {
            error = "請至少填一個年份、享年、經文或備註。";
            return false;
        }

        item = new PersonLife(
            person,
            (alias ?? string.Empty).Trim(),
            period,
            birth,
            death,
            age,
            birth is null && death is null && age is null ? PersonYearBasis.Unknown : basis,
            reference,
            (note ?? string.Empty).Trim());
        error = string.Empty;
        return true;
    }

    public static string Save(string folder, IReadOnlyList<PersonLife> lives)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, FileName);
            var builder = new System.Text.StringBuilder();
            builder.Append("人物\t別名\t期別\t生年\t卒年\t享年\t依據\t經文\t備註\n");

            foreach (var item in lives)
                builder.Append(FormatLine(item)).Append('\n');

            File.WriteAllText(path, builder.ToString(), new System.Text.UTF8Encoding(false));
            return string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "生歿年表存檔失敗：" + ex.Message;
        }
    }

    static string FormatLine(PersonLife item) =>
        string.Join('\t',
            Clean(item.Person),
            item.Alias.Length == 0 ? "-" : Clean(item.Alias),
            Clean(item.Period),
            item.BirthYear?.ToString() ?? "—",
            item.DeathYear?.ToString() ?? "—",
            item.Age?.ToString() ?? "—",
            FormatBasis(item.Basis),
            Clean(item.Reference),
            Clean(item.Note));

    static string Clean(string text) =>
        text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

    static string FormatBasis(PersonYearBasis basis) => basis switch
    {
        PersonYearBasis.Scripture => "經文",
        PersonYearBasis.Derived => "推算",
        PersonYearBasis.Tradition => "傳統",
        PersonYearBasis.Historical => "史料",
        _ => "未記載",
    };

    static bool TryParseYear(string text, out int? year)
    {
        year = null;
        var value = text.Trim();
        if (value.Length == 0 || value is "—" or "-" or "未記載") return true;

        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return false;
        if (parsed < 1) return false;

        year = parsed;
        return true;
    }

    static string NormalizeAlias(string text)
    {
        var alias = text.Trim();
        return alias is "" or "-" or "—" or "無" ? string.Empty : alias;
    }

    static PersonYearBasis TryParseBasis(string text) => text.Trim() switch
    {
        "經文" or "經文直述" or "直述" => PersonYearBasis.Scripture,
        "傳統" => PersonYearBasis.Tradition,
        "史料" or "學術" => PersonYearBasis.Historical,
        "未記載" or "—" or "-" => PersonYearBasis.Unknown,
        _ => PersonYearBasis.Derived,
    };
}
