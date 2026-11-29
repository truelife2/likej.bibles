using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class PersonLivesTests
{
    private const string Sample = """
        人物	別名	期別	生年	卒年	享年	依據	經文	備註
        亞當	—	太古	1	930	930	傳統	創 5:5	創世記只記享年。
        塞特	—	太古	130	1042	912	推算	創 5:3-8	亞當 130 歲生塞特。
        亞伯拉罕	亞伯蘭	族長	1948	—	—	推算	創 12:1	卒年未記載的測試列。
        """;

    [Fact]
    public void Parses_life_spans_and_missing_years()
    {
        var lives = PersonLives.Parse(Sample);

        Assert.Equal(3, lives.Count);
        Assert.Equal(1, lives[0].BirthYear);
        Assert.Equal(930, lives[0].DeathYear);
        Assert.Equal("930 歲", lives[0].AgeText);
        Assert.Equal("AM 1–930", lives[0].LifeRangeText);
        Assert.Null(lives[2].DeathYear);
        Assert.Equal("未記載", lives[2].DeathText);
        Assert.Equal("亞伯拉罕（亞伯蘭）", lives[2].PersonDisplay);
    }

    [Fact]
    public void Skips_header_blank_lines_comments_and_broken_rows()
    {
        const string text = """
            # 註解
            人物	別名	期別	生年	卒年	享年	依據	經文	備註
            亞當	—	太古	1	930	930	傳統	創 5:5	-
            壞列	—	太古	只有幾欄
            壞年	—	太古	不知道	930	930	傳統	創 5:5	-
            無年	—	太古	—	—	—	傳統	創 5:5	-
            """;

        var lives = PersonLives.Parse(text);

        Assert.Single(lives);
        Assert.Equal("亞當", lives[0].Person);
    }

    [Fact]
    public void Filters_by_period_and_search_text()
    {
        var lives = PersonLives.Parse(Sample);

        Assert.Equal(["亞當", "塞特"], PersonLives.Filter(lives, "太古", "").Select(item => item.Person));
        Assert.Equal(["亞伯拉罕"], PersonLives.Filter(lives, "", "亞伯蘭").Select(item => item.Person));
        Assert.Equal(["亞當"], PersonLives.Filter(lives, "", "930").Select(item => item.Person));
        Assert.Empty(PersonLives.Filter(lives, "", "不存在"));
    }

    [Fact]
    public void Periods_in_the_data_follow_the_declared_order()
    {
        var lives = PersonLives.Parse(Sample);

        Assert.Equal(["太古", "族長"], PersonLives.PeriodsIn(lives));
    }

    [Fact]
    public void Keeps_named_people_without_years_when_basis_is_unknown()
    {
        const string text = """
            人物	別名	期別	生年	卒年	享年	依據	經文	備註
            流便	—	族長	—	—	—	未記載	創 29:32	雅各長子。
            """;

        var lives = PersonLives.Parse(text);

        var item = Assert.Single(lives);
        Assert.Equal("流便", item.Person);
        Assert.Null(item.BirthYear);
        Assert.Null(item.DeathYear);
        Assert.Null(item.Age);
        Assert.Equal("未記載", item.BasisText);
        Assert.Equal("生歿未記載", item.LifeRangeText);
    }

    [Fact]
    public void Real_file_lists_the_twelve_tribes_in_birth_order()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        string[] expected =
        [
            "流便", "西緬", "利未", "猶大", "但", "拿弗他利",
            "迦得", "亞設", "以薩迦", "西布倫", "約瑟", "便雅憫",
        ];
        var lives = PersonLives.Filter(PersonLives.Load(folder), "族長", "");

        Assert.Equal(expected, lives.Where(item => expected.Contains(item.Person)).Select(item => item.Person));
    }

    [Fact]
    public void Real_file_lists_the_egypt_generation_in_order()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        var lives = PersonLives.Filter(PersonLives.Load(folder), "在埃及", "");

        Assert.Equal(["哥轄", "暗蘭"], lives.Select(item => item.Person));
    }

    [Fact]
    public void Real_file_lists_the_kingdom_in_chronological_order()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        string[] expected =
        [
            "伊施波設", "大衛", "羅波安", "約沙法", "約蘭", "亞哈謝",
            "約阿施", "耶何耶大", "亞瑪謝", "烏西雅", "約坦", "亞哈斯",
            "希西家", "瑪拿西", "亞們", "約西亞", "約雅敬", "西底家",
        ];
        var lives = PersonLives.Filter(PersonLives.Load(folder), "王國", "");

        Assert.Equal(expected, lives.Select(item => item.Person));
    }

    [Fact]
    public void Real_file_includes_lifespans_that_scripture_records()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        var lives = PersonLives.Load(folder);
        var ages = new Dictionary<string, int>
        {
            ["約書亞"] = 110,
            ["以利"] = 98,
            ["大衛"] = 70,
            ["耶何耶大"] = 130,
            ["烏西雅"] = 68,
        };

        foreach (var (name, age) in ages)
        {
            var item = Assert.Single(lives, life => life.Person == name);
            Assert.Equal(age, item.Age);
            Assert.Null(item.BirthYear);
            Assert.Null(item.DeathYear);
        }
    }

    [Fact]
    public void Real_file_lists_noahs_sons_after_him_in_the_antediluvian_period()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        var lives = PersonLives.Filter(PersonLives.Load(folder), "太古", "").ToList();
        var shem = lives.FindIndex(item => item.Person == "閃");

        Assert.True(shem > lives.FindIndex(item => item.Person == "挪亞"));
        Assert.Equal(["閃", "含", "雅弗"], lives.Skip(shem).Take(3).Select(item => item.Person));
    }

    [Fact]
    public void Real_file_has_all_people_and_consistent_ages()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        var lives = PersonLives.Load(folder);
        Assert.Equal(77, lives.Count);

        foreach (var item in lives)
        {
            // 一筆可能列多段經文（用「；」分隔）；至少第一段要解析得到。
            var firstReference = item.Reference.Split('；', ';')[0].Trim();
            Assert.NotNull(BibleReference.TryParse(firstReference));
            Assert.True(item.Basis == PersonYearBasis.Unknown
                || item.BirthYear is not null || item.DeathYear is not null || item.Age is not null);

            // 聖經的年數有時採含首尾年的算法（例如亞當 AM 1 生、享年 930、卒於 AM 930），
            // 所以允許卒年比「生年＋享年」少一年。
            if (item.BirthYear is { } birth && item.DeathYear is { } death && item.Age is { } age)
                Assert.InRange(death, birth + age - 1, birth + age);
        }
    }

    [Fact]
    public void Real_file_marks_enoch_as_taken()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        var lives = PersonLives.Load(folder);
        Assert.True(Assert.Single(lives, life => life.Person == "以諾").IsTaken);
        Assert.False(Assert.Single(lives, life => life.Person == "亞當").IsTaken);
    }

    [Fact]
    public void Real_file_only_writes_years_derived_from_scripture()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        var lives = PersonLives.Load(folder);

        // 傳統年表與外部史料定年先不用；只留經文直述、經文推算與未記載。
        Assert.DoesNotContain(lives, item =>
            item.Basis is PersonYearBasis.Tradition or PersonYearBasis.Historical);
    }

    [Fact]
    public void Real_file_leaves_moses_and_aaron_without_absolute_years()
    {
        var folder = FindPersonFolder();
        Assert.NotNull(folder);

        var lives = PersonLives.Load(folder);
        foreach (var name in new[] { "摩西", "亞倫" })
        {
            var item = Assert.Single(lives, life => life.Person == name);
            Assert.Null(item.BirthYear);
            Assert.Null(item.DeathYear);
            Assert.NotNull(item.Age);
        }
    }

    private static string? FindPersonFolder()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "data", "人物");
            if (File.Exists(Path.Combine(candidate, PersonLives.FileName))) return candidate;

            directory = directory.Parent;
        }

        return null;
    }
}
