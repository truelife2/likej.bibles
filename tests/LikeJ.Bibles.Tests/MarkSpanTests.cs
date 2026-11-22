using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class MarkSpanTests
{
    private static string TempFile() =>
        Path.Combine(Path.GetTempPath(), $"likej-settings-{Guid.NewGuid():N}.json");

    [Fact]
    public void Locates_the_text_at_the_hinted_position()
    {
        const string verse = "起初，上帝創造天地。";

        var located = MarkSpanLocator.Locate(verse, "上帝", 3);

        Assert.NotNull(located);
        Assert.Equal(3, located!.Value.Start);
        Assert.Equal(2, located.Value.Length);
    }

    [Fact]
    public void Finds_the_closest_occurrence_when_the_hint_moved()
    {
        const string verse = "神愛世人，神愛世人，神愛世人。";

        var located = MarkSpanLocator.Locate(verse, "神愛", 4);

        Assert.NotNull(located);
        Assert.Equal(5, located!.Value.Start);
    }

    [Fact]
    public void Returns_null_when_the_text_is_gone()
    {
        Assert.Null(MarkSpanLocator.Locate("起初，上帝創造天地。", "耶和華", 0));
        Assert.Null(MarkSpanLocator.Locate("", "上帝", 0));
        Assert.Null(MarkSpanLocator.Locate(null, "上帝", 0));
    }

    [Theory]
    [InlineData(0, 3, 2, 2, true)]
    [InlineData(0, 2, 2, 2, false)]
    [InlineData(2, 2, 0, 3, true)]
    public void Detects_overlapping_spans(int start, int length, int otherStart, int otherLength, bool expected) =>
        Assert.Equal(expected, MarkSpanLocator.Overlaps(start, length, otherStart, otherLength));

    [Fact]
    public void Saves_and_loads_word_marks()
    {
        var file = TempFile();
        try
        {
            var settings = new AppSettings
            {
                Marks = [new MarkEntry("創世記 1:1", 3)],
                MarkSpans =
                [
                    new MarkSpanEntry("創世記 1:1", "rcuv", "上帝", 5, 3),
                    new MarkSpanEntry("創世記 1:1", "ttvhl2021", "上帝", 2, 2),
                ],
                Tabs =
                [
                    new TabSettings("詩篇 91", "rcuv", "tcv2019", "compare", null) { Verses = [9, 0] },
                ],
            };

            SettingsFile.Save(settings, file);

            var loaded = SettingsFile.Load(file);

            Assert.Equal(settings.Marks, loaded.Marks);
            Assert.Equal(2, loaded.MarkSpans?.Count);
            Assert.Equal(new MarkSpanEntry("創世記 1:1", "rcuv", "上帝", 5, 3), loaded.MarkSpans![0]);
            Assert.Equal(new MarkSpanEntry("創世記 1:1", "ttvhl2021", "上帝", 2, 2), loaded.MarkSpans[1]);
            Assert.Equal(new[] { 9, 0 }, loaded.Tabs?[0].Verses);
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }
}
