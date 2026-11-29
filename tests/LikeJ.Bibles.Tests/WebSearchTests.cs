using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

/// <summary>右鍵「用瀏覽器搜尋選取的字」：網址組法與空白處理。</summary>
public class WebSearchTests
{
    [Fact]
    public void Builds_a_google_search_url()
    {
        var url = WebSearch.UrlFor("因信稱義");

        Assert.StartsWith(WebSearch.Prefix, url, StringComparison.Ordinal);
        Assert.Equal("因信稱義", Uri.UnescapeDataString(url[WebSearch.Prefix.Length..]));
    }

    [Fact]
    public void Trims_the_selection()
    {
        Assert.Equal(
            WebSearch.Prefix + "grace",
            WebSearch.UrlFor("  grace  "));
    }

    [Fact]
    public void Escapes_spaces_inside_the_query()
    {
        Assert.Equal(
            WebSearch.Prefix + "love%20one%20another",
            WebSearch.UrlFor("love one another"));
    }

    [Fact]
    public void Empty_selection_has_no_url()
    {
        Assert.Equal(string.Empty, WebSearch.UrlFor(null));
        Assert.Equal(string.Empty, WebSearch.UrlFor("   "));
    }
}
