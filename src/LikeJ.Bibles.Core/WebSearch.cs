namespace LikeJ.Bibles.Core;

/// <summary>
/// 右鍵「用瀏覽器搜尋選取的字」：把選取的字組成搜尋網址。
/// App 只負責交給系統預設瀏覽器開啟，網址怎麼組留在 Core 方便測試。
/// </summary>
public static class WebSearch
{
    /// <summary>搜尋引擎前綴（Google）；關鍵字接在後面。</summary>
    public const string Prefix = "https://www.google.com/search?q=";

    /// <summary>
    /// 把選取的字組成搜尋網址；前後空白會去掉。
    /// 空白字串（沒選字）回空字串，呼叫端據此把選單項收起來。
    /// </summary>
    public static string UrlFor(string? text)
    {
        var query = (text ?? string.Empty).Trim();
        return query.Length == 0 ? string.Empty : Prefix + Uri.EscapeDataString(query);
    }
}
