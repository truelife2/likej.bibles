using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class WorldHistoryTests
{
    private const string Sample = """
        事件	分類	西元年	備註
        吉薩金字塔	上古	前2560	埃及第四王朝。
        羅馬帝國	羅馬	前27	奧古斯都。
        登月	現代	1969	阿波羅 11 號。
        """;

    [Fact]
    public void Parses_years_categories_and_hebrew_years()
    {
        var events = WorldHistory.Parse(Sample);

        Assert.Equal(3, events.Count);
        Assert.Equal("前 2560", events[0].YearText);
        Assert.Equal("前 27", events.Single(item => item.Event == "羅馬帝國").YearText);
        Assert.Equal("1969", events[^1].YearText);
        Assert.All(events, item => Assert.True(item.HebrewYear > 0));
    }

    [Fact]
    public void Skips_header_comments_blank_lines_and_broken_rows()
    {
        const string text = """
            # 註解
            事件	分類	西元年	備註
            金字塔	上古	前2560	-
            壞列	上古
            壞年	上古	不知道	-
            缺分類		前1000	-
            """;

        Assert.Single(WorldHistory.Parse(text));
    }

    [Fact]
    public void Filters_by_category_and_search_text()
    {
        var events = WorldHistory.Parse(Sample);

        Assert.Single(WorldHistory.Filter(events, "羅馬", null));
        Assert.Equal("登月", Assert.Single(WorldHistory.Filter(events, null, "阿波羅")).Event);
        Assert.Equal(3, WorldHistory.Filter(events, "全部", null).Count);
    }

    [Fact]
    public void Real_file_keeps_the_world_wars_and_declared_category_order()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        var events = WorldHistory.Load(folder);
        Assert.Equal(2, events.Count);

        var categories = WorldHistory.CategoriesIn(events);
        Assert.Equal(
            categories.OrderBy(item => WorldHistory.Categories.ToList().IndexOf(item)).ToList(),
            categories);
    }

    private static string? FindPersonFolder()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "data", "人物");
            if (File.Exists(Path.Combine(candidate, WorldHistory.FileName))) return candidate;

            directory = directory.Parent;
        }

        return null;
    }
}
