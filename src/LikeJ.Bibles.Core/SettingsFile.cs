using System.Text;
using System.Text.Json;

namespace LikeJ.Bibles.Core;

/// <summary>
/// 一個閱讀頁籤存下來的位置。字級、字型、粗體是全域偏好，不跟著頁籤跑，
/// 免得切頁籤時整段字忽大忽小。
/// </summary>
public sealed record TabSettings(
    string? Reference,
    string? LeftVersion,
    string? RightVersion,
    string? Mode,
    string? RightReference)
{
    /// <summary>並排幾欄（1–4）。舊檔沒有就從 Mode 推（single／compare3／compare4）。</summary>
    public int? ColumnCount { get; init; }

    /// <summary>每一欄各自讀到的位置（自由對照用）；第 0 筆就是主參照。</summary>
    public IReadOnlyList<string>? References { get; init; }

    /// <summary>每一欄的譯本代碼，順序與 References 相同。</summary>
    public IReadOnlyList<string>? Versions { get; init; }

    /// <summary>
    /// 每一欄最上面那一節的節號（0＝沒有記錄）。頁籤切回來時直接捲到那一節，
    /// 不必存像素位置：字級、視窗大小改了也照樣對得上。
    /// </summary>
    public IReadOnlyList<int>? Verses { get; init; }
}

/// <summary>
/// 上次關閉時的閱讀狀態。全部可為 null：舊檔缺欄位或第一次啟動就用預設值。
/// 只存「讀到哪、怎麼讀、視窗多大」，不存資料快取。
/// </summary>
public sealed record AppSettings
{
    /// <summary>上次成功顯示的參照（例：創世記 23:1–5）。</summary>
    public string? Reference { get; init; }

    public string? LeftVersion { get; init; }

    public string? RightVersion { get; init; }

    /// <summary>false 表示當時只看一版。</summary>
    public bool? IsComparing { get; init; }

    /// <summary>讀法："compare"（同章對照）、"free"（兩欄各自一章）、"single"（單欄）。</summary>
    public string? Mode { get; init; }

    /// <summary>自由對照時右欄自己的位置（例：詩篇 23）。</summary>
    public string? RightReference { get; init; }

    /// <summary>經文正文的字級。</summary>
    public double? FontSize { get; init; }

    /// <summary>經文正文主字型的代碼（例：serif、kai、hei）；罕字保底字型不存。</summary>
    public string? FontFamily { get; init; }

    /// <summary>正文是否用粗體。</summary>
    public bool? Bold { get; init; }

    public double? Width { get; init; }

    /// <summary>開著的閱讀頁籤，依顯示順序；舊檔沒有就只用 Reference 那個。</summary>
    public IReadOnlyList<TabSettings>? Tabs { get; init; }

    /// <summary>上次選取的是第幾個頁籤（從 0 起）。</summary>
    public int? ActiveTab { get; init; }

    public double? Height { get; init; }

    public double? Left { get; init; }

    public double? Top { get; init; }

    public bool? Maximized { get; init; }

    /// <summary>人物視窗上次的寬度；沒開過就沿用預設比例。</summary>
    public double? PersonWindowWidth { get; init; }

    /// <summary>人物視窗上次的高度。</summary>
    public double? PersonWindowHeight { get; init; }

    /// <summary>人物視窗上次的位置（螢幕座標）；沒開過就置中在主視窗。</summary>
    public double? PersonWindowLeft { get; init; }

    public double? PersonWindowTop { get; init; }

    /// <summary>經文標記：參照（例「創世記 1:3」）對應分類 1–20。</summary>
    public IReadOnlyList<MarkEntry>? Marks { get; init; }

    /// <summary>字詞標記：某一節的某幾個字，分譯本；與整節標記各自獨立。</summary>
    public IReadOnlyList<MarkSpanEntry>? MarkSpans { get; init; }

    /// <summary>20 類標記的自訂名稱，索引 0 對應分類 1；空白用「分類 N」。</summary>
    public IReadOnlyList<string>? MarkCategoryNames { get; init; }

    /// <summary>標記清單的篩選勾選狀態（20 個，索引 0 對應分類 1）；全 false＝全部顯示。</summary>
    public IReadOnlyList<bool>? MarkCategoryVisible { get; init; }

    /// <summary>標記清單要不要顯示整章標記（null＝要，相容沒有這個欄位的舊檔）。</summary>
    public bool? MarkShowChapters { get; init; }

    /// <summary>標記清單要不要顯示整節標記。</summary>
    public bool? MarkShowVerses { get; init; }

    /// <summary>標記清單要不要顯示文字（一節裡的幾個字）標記。</summary>
    public bool? MarkShowSpans { get; init; }

    /// <summary>最近查詢的字串，最新的在前；重複的只留一筆，最多 20 筆。</summary>
    public IReadOnlyList<string>? RecentQueries { get; init; }

    /// <summary>上次查詢用的譯本代碼（例：rcuv）；換了會記住，不必每次重選。</summary>
    public string? SearchVersion { get; init; }

    /// <summary>舊版的朗讀語音名稱；新版改用下面各引擎／語言的欄位，讀取時遷移到本機中文語音。</summary>
    public string? SpeechVoice { get; init; }

    /// <summary>朗讀引擎：local（本機，離線）或 edge（Edge 線上，需網路）。</summary>
    public string? SpeechEngine { get; init; }

    /// <summary>本機引擎的中文語音名稱。</summary>
    public string? SpeechLocalChineseVoice { get; init; }

    /// <summary>本機引擎的英文語音名稱。</summary>
    public string? SpeechLocalEnglishVoice { get; init; }

    /// <summary>Edge 失敗改用本機後何時再試：never（本輪不再試）、chapter（下一章）、verse（下一節）。</summary>
    public string? SpeechEdgeRetry { get; init; }

    /// <summary>Edge 引擎的中文語音代碼（例：zh-TW-HsiaoChenNeural）。</summary>
    public string? SpeechEdgeChineseVoice { get; init; }

    /// <summary>Edge 引擎的英文語音代碼（例：en-US-AriaNeural）。</summary>
    public string? SpeechEdgeEnglishVoice { get; init; }

    /// <summary>朗讀語速 −10～10，0 是正常。</summary>
    public int? SpeechRate { get; init; }

    /// <summary>朗讀音量 0–100。</summary>
    public int? SpeechVolume { get; init; }

    /// <summary>章末要不要自動接下一章。</summary>
    public bool? SpeechAutoAdvance { get; init; }

    /// <summary>每一節前面要不要念節號。</summary>
    public bool? SpeechReadVerseNumbers { get; init; }

    /// <summary>每一章前面要不要念書名與章號。</summary>
    public bool? SpeechReadChapterHeading { get; init; }
}

/// <summary>一段被標記的經文；<see cref="Reference"/> 是「書名 章:節」。</summary>
public sealed record MarkEntry(string Reference, int Level, string? Text = null);

/// <summary>
/// settings.json 的讀寫。壞檔、權限不足都只回預設值或默默放棄，
/// 設定不能讓程式開不起來，也不能擋住關閉。
/// </summary>
public static class SettingsFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        // 讓中文直接寫在檔案裡：設定檔要能一看就懂，不轉成 \uXXXX。
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// 設定檔跟著程式走：放在專案（發佈後的 bin 的上一層）的 <c>config\settings.json</c>。
    /// 不放在 bin 裡，因為 publish.ps1 每次都會整個刪掉 bin；也不再用 %LOCALAPPDATA%，
    /// 使用者要求「設定檔放在專案內」，搬專案或備份時設定跟著走。
    /// </summary>
    public static string DefaultPath { get; } = ResolveDefaultPath();

    /// <summary>舊版放在 %LOCALAPPDATA% 的位置；新路徑還沒有檔案時拿它來接手。</summary>
    private static string LegacyPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LikeJ", "Bibles", "settings.json");

    private static string ResolveDefaultPath()
    {
        var baseDirectory = new DirectoryInfo(AppContext.BaseDirectory);

        for (var directory = baseDirectory; directory is not null; directory = directory.Parent)
        {
            if (string.Equals(directory.Name, "bin", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(directory.Parent?.FullName ?? directory.FullName, "config", "settings.json");
        }

        return Path.Combine(baseDirectory.FullName, "config", "settings.json");
    }

    public static AppSettings Load(string? path = null)
    {
        var file = path ?? DefaultPath;

        try
        {
            // 第一次搬到專案內時，把舊的 %LOCALAPPDATA% 設定接過來（搬完不刪舊檔，留給使用者自己決定）。
            if (path is null && !File.Exists(file) && File.Exists(LegacyPath)) file = LegacyPath;

            if (!File.Exists(file)) return new AppSettings();

            var json = File.ReadAllText(file, Encoding.UTF8);
            return JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings, string? path = null)
    {
        var file = path ?? DefaultPath;

        try
        {
            var directory = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var json = JsonSerializer.Serialize(settings, Options);

            // 新內容把標記清空時，先把舊檔留成 .bak：標記是使用者手動做的，弄丟救不回來。
            if (File.Exists(file))
            {
                var previous = File.ReadAllText(file, Encoding.UTF8);

                if ((HasMarks(previous) || HasMarkSpans(previous)) &&
                    !HasMarks(json) && !HasMarkSpans(json))
                    File.WriteAllText(file + ".bak", previous, new UTF8Encoding(false));
            }

            File.WriteAllText(file, json, new UTF8Encoding(false));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // 讀寫設定失敗不重要；下次啟動就用預設值。
        }
    }

    /// <summary>粗略判斷 JSON 裡的 <c>Marks</c> 是不是還有內容（陣列不是空的）。</summary>
    private static bool HasMarks(string json) => HasArrayContent(json, "Marks");

    /// <summary>字詞標記也是使用者手動做的，弄丟一樣救不回來。</summary>
    private static bool HasMarkSpans(string json) => HasArrayContent(json, "MarkSpans");

    private static bool HasArrayContent(string json, string name)
    {
        var token = $"\"{name}\":[";
        var start = json.IndexOf(token, StringComparison.Ordinal);
        if (start < 0) return false;

        for (var index = start + token.Length; index < json.Length; index++)
        {
            if (char.IsWhiteSpace(json[index]) || json[index] == '[') continue;
            return json[index] != ']';
        }

        return false;
    }
}
