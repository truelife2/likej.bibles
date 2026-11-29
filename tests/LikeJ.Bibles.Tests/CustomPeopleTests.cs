using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class CustomPeopleTests
{
    [Fact]
    public void Parses_birth_and_death_dates_with_optional_fields()
    {
        const string text = """
            姓名	生日期	歿日期	備註
            陳乙樂	1981/4/26	—	自己加的人物
            王小明	—	2020/1/2	只有歿日
            林小華	—	—	沒有日期
            """;

        var people = CustomPeople.Parse(text);

        Assert.Equal(3, people.Count);
        Assert.Equal("陳乙樂", people[0].Name);
        Assert.Equal("1981/4/26", people[0].BirthText);
        Assert.Equal("未填", people[0].DeathText);
        Assert.Equal(HebrewCalendarMath.YearOf(new GregorianDate(1981, 4, 26)), people[0].BirthHebrewYear);
        Assert.Equal("只有歿日", people.Single(person => person.Name == "王小明").Note);
        Assert.Equal("沒有日期", people.Single(person => person.Name == "林小華").Note);
    }

    [Fact]
    public void Skips_header_bad_dates_and_broken_rows()
    {
        const string text = """
            姓名	生日期	歿日期	備註
            好列	1981/4/26	—	-
            壞日	1981/2/31	—	-
            少欄	1981/4/26
            """;

        var item = Assert.Single(CustomPeople.Parse(text));
        Assert.Equal("好列", item.Name);
    }

    [Fact]
    public void Creates_validates_and_matches_people()
    {
        Assert.True(CustomPeople.TryCreate("陳乙樂", "1981/4/26", "—", "備註", out var item, out var error));
        Assert.Equal(string.Empty, error);
        Assert.NotNull(item);
        Assert.True(item!.Matches("陳乙樂"));
        Assert.True(item.Matches("1981"));
        Assert.True(item.Matches("備註"));

        Assert.False(CustomPeople.TryCreate("", "1981/4/26", "", "", out _, out error));
        Assert.Equal("請填姓名。", error);

        Assert.False(CustomPeople.TryCreate("陳乙樂", "1981/4/26", "1980/1/1", "", out _, out error));
        Assert.Equal("歿日期不能早於生日期。", error);

        Assert.False(CustomPeople.TryCreate("陳乙樂", "", "", "", out _, out error));
        Assert.Equal("至少要填一個日期或備註。", error);
    }

    [Fact]
    public void Append_and_save_round_trip_without_bom()
    {
        var folder = Path.Combine(Path.GetTempPath(), "likej-custom-people-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.True(CustomPeople.TryCreate("陳乙樂", "1981/4/26", "—", "測試", out var item, out _));
            Assert.Equal(string.Empty, CustomPeople.Append(folder, item!));

            var path = Path.Combine(folder, CustomPeople.FileName);
            var bytes = File.ReadAllBytes(path);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);

            var loaded = CustomPeople.Load(folder);
            var single = Assert.Single(loaded);
            Assert.Equal("陳乙樂", single.Name);

            Assert.Equal(string.Empty, CustomPeople.Save(folder, []));
            Assert.Empty(CustomPeople.Load(folder));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }
}
