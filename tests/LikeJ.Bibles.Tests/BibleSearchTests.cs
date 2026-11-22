using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

/// <summary>全文搜尋直接用 data\聖經 的真實資料驗；資料不在時視為失敗。</summary>
public class BibleSearchTests
{
    static readonly BibleRepository Repository = CreateRepository();

    static BibleRepository CreateRepository()
    {
        var root = BibleRepository.ResolveDataRoot();
        Assert.NotNull(root);
        return new BibleRepository(root!);
    }

    [Fact]
    public void Finds_a_known_verse()
    {
        var hits = BibleSearch.Search(Repository, "rcuv", "起初");

        var first = Assert.Single(hits.Take(1));

        Assert.Equal("創世記 1:1", first.Reference);
        Assert.Contains("起初", first.Text);
    }

    [Fact]
    public void Finds_verses_across_books()
    {
        var hits = BibleSearch.Search(Repository, "rcuv", "牧者");

        Assert.True(hits.Count > 1);
        Assert.Contains(hits, hit => hit.Reference == "詩篇 23:1");
    }

    [Fact]
    public void Blank_query_finds_nothing()
    {
        Assert.Empty(BibleSearch.Search(Repository, "rcuv", "   "));
        Assert.Empty(BibleSearch.Search(Repository, "rcuv", null));
    }

    [Fact]
    public void Stops_at_the_limit()
    {
        var hits = BibleSearch.Search(Repository, "rcuv", "神", limit: 5);

        Assert.Equal(5, hits.Count);
    }

    [Fact]
    public void Trims_the_query_and_keeps_range_verse_label()
    {
        // 台語版 民 1:5-15 是一段共用的範圍節，搜到的結果要能標出整段。
        var hits = BibleSearch.Search(Repository, "ttvhl2021", "  以色列  ", limit: 400);

        Assert.NotEmpty(hits);
        Assert.Contains(hits, hit => hit.Book.Name == "民數記" && hit.Label.Contains('–'));
    }

    [Fact]
    public void Deuterocanon_group_searches_every_work_of_that_language()
    {
        var scope = BibleRepository.FindSearchScope("deuterocanon_zh");
        Assert.NotNull(scope);

        var hits = BibleSearch.Search(Repository, scope!, "神", limit: int.MaxValue);

        Assert.Contains(hits, hit => hit.Book.Name == "以諾一書");
        Assert.Contains(hits, hit => hit.Book.Name == "禧年書");
        // 每一筆都要標出自哪個版本，點結果才知道該開哪一本。
        Assert.All(hits, hit => Assert.EndsWith("_zh", hit.Version));
    }

    [Fact]
    public void Canon_scope_stays_in_the_canon()
    {
        var scope = BibleRepository.FindSearchScope("rcuv");
        Assert.NotNull(scope);

        var hits = BibleSearch.Search(Repository, scope!, "神", limit: 20);

        Assert.NotEmpty(hits);
        Assert.All(hits, hit => Assert.False(hit.Book.IsDeuterocanon));
        Assert.All(hits, hit => Assert.Equal("rcuv", hit.Version));
    }
}
