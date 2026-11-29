using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class SacredEventsTests
{
    [Fact]
    public void Parses_sacred_events_with_year_and_basis()
    {
        const string text = """
            事件	期別	西元年	希伯來年	依據	經文	備註
            洪水	族長	前2105	1656	經文推算	創 7:6	挪亞 600 歲時洪水。
            出埃及	出埃及	前1313	2448	傳統	出 12:40	430 年。
            """;

        var events = SacredEvents.Parse(text);

        Assert.Equal(2, events.Count);
        Assert.Equal("洪水", events[0].Title);
        Assert.Equal("族長", events[0].Period);
        Assert.Equal(1656, events[0].HebrewYear);
        Assert.Equal(-2104, events[0].GregorianYear);
        Assert.Equal("前 2105", events[0].YearText);
        Assert.Equal("經文推算", events[0].BasisText);
        Assert.Equal("AM 1656", events[0].HebrewYearText);

        Assert.Equal("出埃及", events[1].Title);
        Assert.Equal("傳統", events[1].BasisText);
        Assert.Equal(2448, events[1].HebrewYear);
    }

    [Fact]
    public void Skips_broken_rows_and_bad_basis()
    {
        const string text = """
            事件	期別	西元年	希伯來年	依據	經文	備註
            好列	族長	前2105	1656	經文	創 7:6	-
            壞年	族長	不知道	1656	經文	創 7:6	-
            壞依據	族長	前2105	1656	猜的	創 7:6	-
            少欄	族長	前2105	1656	經文
            """;

        var item = Assert.Single(SacredEvents.Parse(text));
        Assert.Equal("好列", item.Title);
    }

    [Fact]
    public void Creates_and_matches_sacred_events()
    {
        Assert.True(SacredEvents.TryCreate(
            "洪水", "族長", "1656", "經文推算", "創 7:6", "備註",
            out var item, out var error));
        Assert.Equal(string.Empty, error);
        Assert.NotNull(item);
        Assert.Equal(-2104, item!.GregorianYear);
        Assert.True(item.Matches("洪水"));
        Assert.True(item.Matches("族長"));
        Assert.True(item.Matches("經文"));
        Assert.True(item.Matches("AM 1656"));

        Assert.False(SacredEvents.TryCreate("", "族長", "1656", "傳統", "創 7:6", "", out _, out error));
        Assert.Equal("請填事件。", error);
        Assert.False(SacredEvents.TryCreate("洪水", "族長", "0", "傳統", "創 7:6", "", out _, out error));
        Assert.False(SacredEvents.TryCreate("洪水", "族長", "1656", "傳統", "不是經文", "", out _, out error));
    }

    [Fact]
    public void Save_round_trip_without_bom()
    {
        var folder = Path.Combine(Path.GetTempPath(), "likej-sacred-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.True(SacredEvents.TryCreate(
                "洪水", "族長", "1656", "經文推算", "創 7:6", "測試",
                out var item, out _));

            Assert.Equal(string.Empty, SacredEvents.Save(folder, [item!]));

            var path = Path.Combine(folder, SacredEvents.FileName);
            var bytes = File.ReadAllBytes(path);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);

            var single = Assert.Single(SacredEvents.Load(folder));
            Assert.Equal("洪水", single.Title);
            Assert.Equal("族長", single.Period);
            Assert.Equal(PersonYearBasis.Derived, single.Basis);

            Assert.Equal(string.Empty, SacredEvents.Save(folder, []));
            Assert.Empty(SacredEvents.Load(folder));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Filters_by_period_and_query()
    {
        Assert.True(SacredEvents.TryCreate("洪水", "族長", "1656", "經文推算", "創 7:6", "", out var flood, out _));
        Assert.True(SacredEvents.TryCreate("出埃及", "出埃及", "2448", "傳統", "出 12:40", "", out var exodus, out _));
        IReadOnlyList<SacredEvent> all = [flood!, exodus!];

        Assert.Equal(2, SacredEvents.Filter(all, "全部", null).Count);
        Assert.Equal("洪水", Assert.Single(SacredEvents.Filter(all, "族長", null)).Title);
        Assert.Equal("出埃及", Assert.Single(SacredEvents.Filter(all, "全部", "出埃及")).Title);
        Assert.Equal(["族長", "出埃及"], SacredEvents.PeriodsIn(all));
    }
}
