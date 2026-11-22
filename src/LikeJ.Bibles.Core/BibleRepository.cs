namespace LikeJ.Bibles.Core;

/// <summary>版本資料所在的大分類；正典在 data\聖經，次經在 data\次經。</summary>
public enum BibleCorpus
{
    Canon,
    Deuterocanon,
}

/// <summary>一個譯本的代號與顯示名稱；次經版本只包含一部作品。</summary>
public sealed record BibleVersion(
    string Code,
    string Name,
    int Verses,
    BibleCorpus Corpus = BibleCorpus.Canon,
    IReadOnlyList<string>? Books = null)
{
    /// <summary>畫面與 UI Automation 一律用譯本名稱，不要露出 record 的欄位。</summary>
    public override string ToString() => Name;

    /// <summary>這個版本有沒有這卷；Books 為 null 代表整本正典 66 卷都有。</summary>
    public bool Contains(BibleBook book) => Books is null || Books.Contains(book.Name);
}

/// <summary>
/// 搜尋版本下拉的一筆：一個正典譯本，或一組同語言的次經版本。
/// 分組只用在搜尋，閱讀欄的譯本下拉仍是單一譯本。
/// </summary>
public sealed record SearchScope(string Code, string Name, IReadOnlyList<BibleVersion> Editions)
{
    /// <summary>畫面與 UI Automation 一律用名稱，跟譯本下拉一致。</summary>
    public override string ToString() => Name;

    /// <summary>這組裡讀得到這一卷的版本；讀不到（例如拿正典譯本查次經）回傳 null。</summary>
    public BibleVersion? EditionFor(BibleBook book) =>
        Editions.FirstOrDefault(edition => (book.IsDeuterocanon ? edition.Corpus == BibleCorpus.Deuterocanon : edition.Corpus == BibleCorpus.Canon)
                                           && edition.Contains(book));
}

/// <summary>
/// 讀取 data\聖經 下「一節一行」的經文檔，並快取已載入的卷。
/// </summary>
public sealed class BibleRepository
{
    /// <summary>譯本清單；節數以 data\聖經\&lt;版本&gt;\統計.md 的總計為準。</summary>
    public static readonly IReadOnlyList<BibleVersion> Versions =
    [
        new("rcuv1", "和合本（2010，神版）", 31088),
        new("cunp1", "新標點和合本（神版）", 31092),
        new("recover", "恢復本", 31219),
        new("tcv2019", "現代中文譯本（2019）", 31097),
        new("rcuv", "和合本（2010，上帝版）", 31098),
        new("unv", "和合本（1919，上帝版）", 31103),
        new("ttvhl2021", "現代台語漢文（2021）", 31091),
        new("tghg", "巴克禮台漢本（1933）", 31102),
        new("kjv", "英王欽定本（1611）", 31102),
    ];

    /// <summary>
    /// 次經版本。每個版本只包含一部作品，所以名稱自帶作品與語言，
    /// 在搜尋版本下拉裡也看得懂；節數見 docs\07-次經資料規格.md。
    /// </summary>
    public static readonly IReadOnlyList<BibleVersion> DeuterocanonVersions =
    [
        new("enoch_zh", "以諾一書（中文）", 1058, BibleCorpus.Deuterocanon, ["以諾一書"]),
        new("enoch_charles1917", "以諾一書（Charles 1917）", 1058, BibleCorpus.Deuterocanon, ["以諾一書"]),
        new("jubilees_zh", "禧年書（中文）", 1285, BibleCorpus.Deuterocanon, ["禧年書"]),
        new("jubilees_charles1917", "禧年書（Charles 1917）", 1290, BibleCorpus.Deuterocanon, ["禧年書"]),
    ];

    /// <summary>正典九個譯本＋次經四個單卷版本。</summary>
    public static readonly IReadOnlyList<BibleVersion> AllVersions = [.. Versions, .. DeuterocanonVersions];

    /// <summary>
    /// 搜尋版本下拉的清單：正典九個譯本各自一筆，次經依語言併成「次經（中文）」「次經（英文）」兩筆，
    /// 一次查同一語言的兩部作品；結果列仍會顯示書名，分得出是哪一本。
    /// </summary>
    public static readonly IReadOnlyList<SearchScope> SearchScopes =
    [
        .. Versions.Select(version => new SearchScope(version.Code, version.Name, [version])),
        new("deuterocanon_zh", "次經（中文）", [.. DeuterocanonVersions.Where(version => version.Code.EndsWith("_zh", StringComparison.Ordinal))]),
        new("deuterocanon_en", "次經（英文）", [.. DeuterocanonVersions.Where(version => version.Code.EndsWith("_charles1917", StringComparison.Ordinal))]),
    ];

    public static SearchScope? FindSearchScope(string? code) =>
        SearchScopes.FirstOrDefault(scope => scope.Code == code);

    readonly Dictionary<(string Version, string Book), IReadOnlyList<BibleChapter>> cache = [];

    public BibleRepository(string dataRoot)
    {
        DataRoot = dataRoot;
        DeuterocanonRoot = ResolveDeuterocanonRoot(dataRoot);
    }

    /// <summary>data\聖經 的實際路徑。</summary>
    public string DataRoot { get; }

    /// <summary>data\次經 的實際路徑；預設與 data\聖經 同層。</summary>
    public string DeuterocanonRoot { get; }

    static string ResolveDeuterocanonRoot(string dataRoot)
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_DEUTEROCANON_DATA");

        if (!string.IsNullOrWhiteSpace(fromEnvironment) && Directory.Exists(fromEnvironment))
            return Path.GetFullPath(fromEnvironment);

        var parent = Path.GetDirectoryName(Path.GetFullPath(dataRoot));
        return Path.Combine(parent ?? dataRoot, "次經");
    }

    public static BibleVersion? FindVersion(string code) =>
        AllVersions.FirstOrDefault(version => version.Code == code);

    /// <summary>這卷書可用的版本：正典九個，次經則只有該作品的版本。</summary>
    public static IReadOnlyList<BibleVersion> VersionsFor(BibleBook book) =>
        book.IsDeuterocanon
            ? DeuterocanonVersions.Where(version => version.Contains(book)).ToList()
            : Versions;

    public bool HasVersion(string code) => FindVersion(code) is not null;

    /// <summary>
    /// 找資料目錄：先看 LIKEJ_BIBLES_DATA，再從執行檔目錄與目前目錄往上找 data\聖經。
    /// 發佈成單一執行檔時，資料要放在 exe 旁的 data\聖經，或設定環境變數。
    /// </summary>
    public static string? ResolveDataRoot()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_DATA");

        if (!string.IsNullOrWhiteSpace(fromEnvironment) && Directory.Exists(fromEnvironment))
            return Path.GetFullPath(fromEnvironment);

        // 專案內：執行檔在 bin 底下時，優先用專案根（bin 的上一層）的 data\聖經，
        // 跟 config\settings.json 同一套定位。開發時改專案根的資料立刻生效；
        // 發佈的 bin 仍自帶 data\聖經，搬到別台也照樣往上找到它。
        var baseDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        if (baseDirectory.Name.Equals("bin", StringComparison.OrdinalIgnoreCase) &&
            baseDirectory.Parent is { } projectRoot)
        {
            var projectData = Path.Combine(projectRoot.FullName, "data", "聖經");
            if (Directory.Exists(projectData)) return projectData;
        }

        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(start);

            while (directory is not null)
            {
                var candidate = Path.Combine(directory.FullName, "data", "聖經");
                if (Directory.Exists(candidate)) return candidate;
                directory = directory.Parent;
            }
        }

        return null;
    }

    /// <summary>讀取整卷；檔案不存在時回傳空清單。</summary>
    public IReadOnlyList<BibleChapter> LoadBook(string version, BibleBook book)
    {
        var key = (version, book.Name);

        // 解析一卷要幾百毫秒（大的卷更久），所以面板會把「標記沒存到經文」的那幾筆丟到背景執行緒補；
        // 背景與 UI 會同時問同一本卷，快取本身要上鎖，不然 Dictionary 可能被寫壞。
        lock (cache)
        {
            if (cache.TryGetValue(key, out var cached)) return cached;

            var root = FindVersion(version)?.Corpus == BibleCorpus.Deuterocanon
                ? DeuterocanonRoot
                : DataRoot;
            var file = Path.Combine(root, version, $"{book.Name}.txt");

            IReadOnlyList<BibleChapter> chapters = File.Exists(file)
                ? BibleTextFile.Parse(File.ReadAllText(file))
                : [];

            cache[key] = chapters;
            return chapters;
        }
    }

    /// <summary>取一章；沒有該章時回傳 null。</summary>
    public BibleChapter? LoadChapter(string version, BibleBook book, int chapter) =>
        LoadBook(version, book).FirstOrDefault(item => item.Number == chapter);

    /// <summary>
    /// 依參照取節；範圍節只要與查詢範圍重疊就整段回傳。
    /// 只給章（例如「詩23」）時回傳整章。
    /// </summary>
    public IReadOnlyList<BibleVerse> Read(string version, BibleReference reference)
    {
        var chapter = LoadChapter(version, reference.Book, reference.Chapter);
        if (chapter is null) return [];

        var (from, to) = reference.VerseRange;
        return chapter.Verses.Where(verse => verse.Overlaps(from, to)).ToList();
    }
}
