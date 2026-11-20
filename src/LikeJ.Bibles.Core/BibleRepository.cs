namespace LikeJ.Bibles.Core;

/// <summary>一個譯本的代號與顯示名稱。</summary>
public sealed record BibleVersion(string Code, string Name, int Verses)
{
    /// <summary>畫面與 UI Automation 一律用譯本名稱，不要露出 record 的欄位。</summary>
    public override string ToString() => Name;
}

/// <summary>
/// 讀取 data\聖經 下「一節一行」的經文檔，並快取已載入的卷。
/// </summary>
public sealed class BibleRepository
{
    /// <summary>譯本清單；節數以 data\聖經\&lt;版本&gt;\統計.md 的總計為準。</summary>
    public static readonly IReadOnlyList<BibleVersion> Versions =
    [
        new("ttvhl2021", "現代台語漢文（2021）", 31091),
        new("rcuv", "和合本（2010）", 31098),
        new("tcv2019", "現代中文譯本（2019）", 31097),
        new("recover", "恢復本", 31219),
        new("tghg", "巴克禮台漢本（1933）", 31102),
        new("unv", "和合本（1919）", 31103),
        new("kjv", "英王欽定本（1611）", 31102),
    ];

    readonly Dictionary<(string Version, string Book), IReadOnlyList<BibleChapter>> cache = [];

    public BibleRepository(string dataRoot)
    {
        DataRoot = dataRoot;
    }

    /// <summary>data\聖經 的實際路徑。</summary>
    public string DataRoot { get; }

    public bool HasVersion(string code) => Versions.Any(version => version.Code == code);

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

            var file = Path.Combine(DataRoot, version, $"{book.Name}.txt");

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
