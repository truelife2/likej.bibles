using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

/// <summary>多段經文：半形／全形分號、逗號續節、驗證與排序都用第一段。</summary>
public class BibleReferenceManyTests
{
    [Fact]
    public void Parses_full_width_semicolons_with_spaces()
    {
        Assert.True(BibleReference.TryParseMany("太 1:1；路 3:23；約 19:30", out var references));

        Assert.Equal(3, references.Count);
        Assert.Equal("馬太福音", references[0].Book.Name);
        Assert.Equal(3, references[1].Chapter);
        Assert.Equal(19, references[2].Chapter);
    }

    [Fact]
    public void Parses_comma_verse_list_as_the_same_chapter()
    {
        Assert.True(BibleReference.TryParseMany("創 41:46；創 50:22,26", out var references));

        Assert.Equal(3, references.Count);
        Assert.Equal(50, references[2].Chapter);
        Assert.Equal(26, references[2].FromVerse);
        Assert.Equal(26, references[2].ToVerse);
    }

    [Fact]
    public void Rejects_a_part_that_is_not_a_reference()
    {
        Assert.False(BibleReference.TryParseMany("太 1:1；不是經文", out _));
        Assert.False(BibleReference.TryParseMany("   ", out _));
    }

    [Fact]
    public void Order_uses_the_first_reference() =>
        Assert.Equal(
            BibleReferenceOrder.Of("太 1:1"),
            BibleReferenceOrder.Of("太 1:1；路 3:23；約 19:30"));
}
