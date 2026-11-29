using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class PersonTimelineTests
{
    private const string Sample = """
        人物	別名	期別	事件	西元年	希伯來年	依據	經文	備註
        大衛	-	王國	登基	前1010	2751	史料	撒下 5:4	約前 1010–970。
        亞當	-	族長	被造	前3761	1	傳統	創 1:27	創世記未給絕對年份。
        大衛	-	王國	定都耶路撒冷	前1003	2758	史料	撒下 5:7	攻取耶布斯。
        保羅	掃羅	新約	歸信	34	3794	史料	徒 9:3	約 34–35。
        """;

    [Fact]
    public void Parses_rows_and_converts_years_before_the_common_era()
    {
        var events = PersonTimeline.Parse(Sample);

        Assert.Equal(4, events.Count);
        Assert.Equal(-3760, events[0].GregorianYear);
        Assert.Equal("前 3761", events[0].YearText);
        Assert.Equal(34, events[^1].GregorianYear);
        Assert.Equal("34", events[^1].YearText);
        Assert.Equal("掃羅", events[^1].Alias);
    }

    [Fact]
    public void Keeps_the_basis_of_each_row()
    {
        var events = PersonTimeline.Parse(Sample);

        Assert.Equal("傳統", events[0].BasisText);
        Assert.Equal("史料", events.Single(item => item.Event == "登基").BasisText);
    }

    [Fact]
    public void Skips_the_header_blank_lines_comments_and_broken_rows()
    {
        const string text = """

            # 這是註解
            人物	別名	期別	事件	西元年	希伯來年	依據	經文	備註
            大衛	-	王國	登基	前1010	2751	史料	撒下 5:4	-
            壞列	-	王國	只有幾欄
            壞年	-	王國	事件	不知道	2751	史料	撒下 5:4	-
            壞依據	-	王國	事件	前1000	2761	聽說	撒下 5:4	-
            """;

        var events = PersonTimeline.Parse(text);

        Assert.Single(events);
        Assert.Equal("大衛", events[0].Person);
    }

    [Fact]
    public void Filters_individual_events_without_summarizing_people()
    {
        var events = PersonTimeline.Parse(Sample);

        var patriarchal = PersonTimeline.FilterEvents(events, "族長", null);
        Assert.Equal("亞當", Assert.Single(patriarchal).Person);

        var david = PersonTimeline.FilterEvents(events, "王國", "耶布斯");
        Assert.Equal("定都耶路撒冷", Assert.Single(david).Event);
    }

    [Fact]
    public void Historical_filter_leaves_out_births_and_deaths()
    {
        const string text = """
            人物	別名	期別	事件	西元年	希伯來年	依據	經文	備註
            挪亞	-	族長	出生	前2705	1056	推算	創 5:29	-
            挪亞	-	族長	洪水	前2105	1656	推算	創 7:6	-
            挪亞	-	族長	去世	前1755	2006	推算	創 9:29	-
            """;
        var events = PersonTimeline.Parse(text);

        Assert.False(events.Single(item => item.Event == "出生").IsHistorical);
        Assert.False(events.Single(item => item.Event == "去世").IsHistorical);
        Assert.True(events.Single(item => item.Event == "洪水").IsHistorical);

        var historical = PersonTimeline.FilterEvents(events, "族長", "", historicalOnly: true);
        Assert.Equal("洪水", Assert.Single(historical).Event);
    }

    [Fact]
    public void Sorts_events_in_the_same_year_by_scripture_reference()
    {
        const string text = """
            人物	別名	期別	事件	西元年	希伯來年	依據	經文	備註
            挪亞	-	族長	方舟停在亞拉臘	前2105	1656	經文	創 8:4	-
            挪亞	-	族長	洪水	前2105	1656	推算	創 7:6	-
            挪亞	-	族長	進方舟	前2105	1656	經文	創 7:13	-
            """;
        var events = PersonTimeline.Parse(text);

        Assert.Equal(["洪水", "進方舟", "方舟停在亞拉臘"], events.Select(item => item.Event));
    }

    [Fact]
    public void Summarizes_people_in_order_of_their_first_event()
    {
        var people = PersonTimeline.Summarize(PersonTimeline.Parse(Sample));

        Assert.Equal(["亞當", "大衛", "保羅"], people.Select(person => person.Name));
        Assert.Equal(2, people[1].Events.Count);
        Assert.Equal("前 1010–前 1003", people[1].YearRangeText);
        Assert.Equal("王國・2 筆", people[1].Subtitle);
    }

    [Fact]
    public void Filters_by_period_and_search_text()
    {
        var events = PersonTimeline.Parse(Sample);

        Assert.Equal(["大衛"], PersonTimeline.Filter(events, "王國", "").Select(person => person.Name));
        Assert.Equal(["保羅"], PersonTimeline.Filter(events, "", "掃羅").Select(person => person.Name));
        Assert.Equal(["大衛"], PersonTimeline.Filter(events, "", "耶布斯").Select(person => person.Name));
        Assert.Equal(["亞當", "大衛", "保羅"], PersonTimeline.Filter(events, "全部", "").Select(person => person.Name));
        Assert.Empty(PersonTimeline.Filter(events, "", "不存在"));
    }

    [Fact]
    public void Periods_in_the_data_follow_the_declared_order()
    {
        var periods = PersonTimeline.PeriodsIn(PersonTimeline.Parse(Sample));

        Assert.Equal(["族長", "王國", "新約"], periods);
    }

    [Fact]
    public void Resolves_the_person_folder_next_to_the_bible_data()
    {
        var folder = PersonTimeline.ResolveFolder(@"G:\impl\likej.bibles\data\聖經");

        Assert.Equal(@"G:\impl\likej.bibles\data\人物", folder);
    }

    [Fact]
    public void Shipped_timeline_matches_the_hebrew_year_of_its_gregorian_year()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        var events = PersonTimeline.Load(folder);
        Assert.NotEmpty(events);

        foreach (var item in events)
        {
            // 一個希伯來年從秋天跨到隔年秋天，所以會碰到兩個西元年。
            // 事件可能落在年初（例如亞當在 AM 1 開始時被造）或年尾（例如塞特在 AM 130 結束時出生），
            // 資料的西元年只要落在這個希伯來年涵蓋的兩個西元年之間就一致。
            var start = HebrewCalendarMath.StartOfYear(item.HebrewYear).Year;
            var end = HebrewCalendarMath.EndOfYear(item.HebrewYear).Year;
            Assert.True(
                item.GregorianYear >= start && item.GregorianYear <= end,
                $"{item.Person} {item.Event}：資料寫 {item.YearText}／AM {item.HebrewYear}，"
                + $"但 AM {item.HebrewYear} 只涵蓋西元 {new GregorianDate(start, 1, 1).YearDisplay}"
                + $"–{new GregorianDate(end, 1, 1).YearDisplay}。");
        }
    }

    [Fact]
    public void Shipped_timeline_has_a_known_reference_for_every_event()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        foreach (var item in PersonTimeline.Load(folder))
        {
            var parsed = BibleReference.TryParse(item.Reference);
            Assert.True(parsed is not null, $"{item.Person} {item.Event}：無法解析經文「{item.Reference}」。");
        }
    }

    [Fact]
    public void Birth_events_use_the_child_as_the_calendar_label()
    {
        var birth = new PersonEvent("挪亞", "-", "族長", "生閃", -2203, 1558, PersonYearBasis.Derived, "創 11:10", "");
        Assert.Equal("閃", birth.LabelPerson);
        Assert.Equal("出生", birth.CalendarEventText);

        var flood = new PersonEvent("挪亞", "-", "族長", "洪水", -2105, 1656, PersonYearBasis.Scripture, "創 7:6", "");
        Assert.Equal("挪亞", flood.LabelPerson);
        Assert.Equal("洪水", flood.CalendarEventText);
    }
    private static string? FindPersonFolder()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "data", "人物");
            if (File.Exists(Path.Combine(candidate, PersonTimeline.FileName))) return candidate;

            directory = directory.Parent;
        }

        return null;
    }
}
