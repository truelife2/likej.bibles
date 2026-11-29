using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class CustomEventsTests
{
    [Fact]
    public void Parses_custom_events_and_converts_to_hebrew_year()
    {
        const string text = """
            事件	西元日期	備註
            陳乙樂結婚	1981/4/26	自己加的事件
            搬家	2001-05-20	-
            """;

        var events = CustomEvents.Parse(text);

        Assert.Equal(2, events.Count);
        Assert.Equal("陳乙樂結婚", events[0].Title);
        Assert.Equal("1981/4/26", events[0].DateText);
        Assert.Equal(HebrewCalendarMath.YearOf(new GregorianDate(1981, 4, 26)), events[0].HebrewYear);
        Assert.StartsWith("AM ", events[0].HebrewYearText);
        Assert.Equal("搬家", events[1].Title);
    }

    [Fact]
    public void Skips_broken_rows_and_bad_dates()
    {
        const string text = """
            事件	西元日期	備註
            好列	1981/4/26	-
            壞日	1981/2/31	-
            壞月	1981/13/1	-
            少欄	1981/4/26
            """;

        var item = Assert.Single(CustomEvents.Parse(text));
        Assert.Equal("好列", item.Title);
    }

    [Fact]
    public void Creates_and_matches_custom_events()
    {
        Assert.True(CustomEvents.TryCreate("搬家", "1981/4/26", "備註", out var item, out var error));
        Assert.Equal(string.Empty, error);
        Assert.NotNull(item);
        Assert.True(item!.Matches("搬家"));
        Assert.True(item.Matches("1981"));
        Assert.True(item.Matches("備註"));

        Assert.False(CustomEvents.TryCreate("", "1981/4/26", "", out _, out error));
        Assert.Equal("請填事件。", error);
        Assert.False(CustomEvents.TryCreate("搬家", "1981/2/31", "", out _, out error));
    }

    [Fact]
    public void Append_and_save_round_trip_without_bom()
    {
        var folder = Path.Combine(Path.GetTempPath(), "likej-custom-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.True(CustomEvents.TryCreate("搬家", "1981/4/26", "測試", out var item, out _));
            Assert.Equal(string.Empty, CustomEvents.Append(folder, item!));

            var path = Path.Combine(folder, CustomEvents.FileName);
            var bytes = File.ReadAllBytes(path);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);

            var loaded = CustomEvents.Load(folder);
            var single = Assert.Single(loaded);
            Assert.Equal("搬家", single.Title);

            Assert.Equal(string.Empty, CustomEvents.Save(folder, []));
            Assert.Empty(CustomEvents.Load(folder));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }
}
