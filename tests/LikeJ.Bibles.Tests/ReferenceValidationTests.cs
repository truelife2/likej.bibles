using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

/// <summary>表單存檔要收多段經文（「太 1:1；路 3:23」），不再只認單節。</summary>
public class ReferenceValidationTests
{
    [Fact]
    public void Person_life_accepts_multiple_references()
    {
        Assert.True(PersonLives.TryCreate(
            "耶穌", "", "新約", "", "", "", "太 1:1；路 3:23；約 19:30", "降生年份有爭議",
            PersonYearBasis.Unknown, out var item, out var error));

        Assert.Equal(string.Empty, error);
        Assert.Equal("太 1:1；路 3:23；約 19:30", item!.Reference);
    }

    [Fact]
    public void Person_life_rejects_a_broken_reference_part()
    {
        Assert.False(PersonLives.TryCreate(
            "耶穌", "", "新約", "", "", "", "太 1:1；不是經文", "",
            PersonYearBasis.Unknown, out _, out var error));

        Assert.Contains("經文", error);
    }

    [Fact]
    public void Sacred_event_accepts_multiple_references()
    {
        Assert.True(SacredEvents.TryCreate(
            "洪水", "族長", "1656", "經文直述", "創 7:13；創 8:4", "",
            out var item, out var error));

        Assert.Equal(string.Empty, error);
        Assert.Equal("創 7:13；創 8:4", item!.Reference);
    }

    [Fact]
    public void Sacred_event_rejects_a_broken_reference_part()
    {
        Assert.False(SacredEvents.TryCreate(
            "洪水", "族長", "1656", "經文直述", "創 7:13；不是經文", "",
            out _, out var error));

        Assert.Contains("經文", error);
    }
}
