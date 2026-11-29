using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class CustomPersonEventsTests
{
    [Fact]
    public void Parses_person_events_and_converts_to_hebrew_year()
    {
        const string text = """
            姓名	事件	西元日期	備註
            陳乙樂	結婚	2010/5/20	自己加的事件
            陳乙樂	搬家	2015-01-02	-
            """;

        var events = CustomPersonEvents.Parse(text);

        Assert.Equal(2, events.Count);
        Assert.Equal("陳乙樂", events[0].Person);
        Assert.Equal("結婚", events[0].Title);
        Assert.Equal("2010/5/20", events[0].DateText);
        Assert.Equal(HebrewCalendarMath.YearOf(new GregorianDate(2010, 5, 20)), events[0].HebrewYear);
        Assert.StartsWith("AM ", events[0].HebrewYearText);
        Assert.Equal("搬家", events[1].Title);
    }

    [Fact]
    public void Skips_broken_rows_and_bad_dates()
    {
        const string text = """
            姓名	事件	西元日期	備註
            好列	事件	2010/5/20	-
            壞日	事件	2010/2/31	-
            少欄	事件	2010/5/20
            """;

        var item = Assert.Single(CustomPersonEvents.Parse(text));
        Assert.Equal("好列", item.Person);
    }

    [Fact]
    public void Creates_events_and_writes_the_file_without_bom()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"likej-person-events-{Guid.NewGuid():N}");
        try
        {
            Assert.True(CustomPersonEvents.TryCreate(
                "陳乙樂", "結婚", "2010/5/20", "備註", out var item, out var error));
            Assert.Equal(string.Empty, error);
            Assert.NotNull(item);

            Assert.Equal(string.Empty, CustomPersonEvents.Append(folder, item!));

            var path = Path.Combine(folder, CustomPersonEvents.FileName);
            var bytes = File.ReadAllBytes(path);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);

            var loaded = Assert.Single(CustomPersonEvents.Load(folder));
            Assert.Equal("陳乙樂", loaded.Person);
            Assert.Equal("結婚", loaded.Title);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }
}
