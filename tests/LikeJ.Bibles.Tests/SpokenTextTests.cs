using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class SpokenTextTests
{
    [Theory]
    [InlineData(0, "零")]
    [InlineData(1, "一")]
    [InlineData(2, "二")]
    [InlineData(9, "九")]
    [InlineData(10, "十")]
    [InlineData(11, "十一")]
    [InlineData(15, "十五")]
    [InlineData(20, "二十")]
    [InlineData(21, "二十一")]
    [InlineData(99, "九十九")]
    [InlineData(100, "一百")]
    [InlineData(101, "一百零一")]
    [InlineData(110, "一百一十")]
    [InlineData(115, "一百一十五")]
    [InlineData(150, "一百五十")]
    [InlineData(1000, "一千")]
    [InlineData(1001, "一千零一")]
    [InlineData(1010, "一千零一十")]
    [InlineData(1050, "一千零五十")]
    [InlineData(9999, "九千九百九十九")]
    public void Numbers_are_spoken_as_mandarin(int value, string expected) =>
        Assert.Equal(expected, SpokenText.Number(value));

    [Fact]
    public void Numbers_outside_the_supported_range_use_digits() =>
        Assert.Equal("10000", SpokenText.Number(10000));

    [Fact]
    public void Clean_removes_private_use_glyphs()
    {
        // 台語版民數記的罕字在這個範圍；語音引擎念不出來，直接拿掉。
        Assert.Equal("耶和華曉諭摩西", SpokenText.Clean("耶和華\uE123曉諭\uF8FF摩西"));
    }

    [Fact]
    public void Clean_collapses_whitespace_and_trims()
    {
        Assert.Equal("起初 神創造天地", SpokenText.Clean("  起初\u3000神創造\r\n天地 \t"));
    }

    [Fact]
    public void Clean_returns_empty_for_blank_text()
    {
        Assert.Equal(string.Empty, SpokenText.Clean(null));
        Assert.Equal(string.Empty, SpokenText.Clean(" \r\n\u3000"));
    }

    [Fact]
    public void Chapter_heading_uses_the_book_name_and_chinese_number()
    {
        var genesis = BibleBooks.All[0];

        Assert.Equal("創世記，第一章。", SpokenText.AnnounceChapter(genesis, 1));
        Assert.Equal("創世記，第五十章。", SpokenText.AnnounceChapter(genesis, 50));
    }

    [Fact]
    public void Verse_heading_handles_single_and_range_verses()
    {
        Assert.Equal("第三節。", SpokenText.AnnounceVerse(3, 3));
        Assert.Equal("第五到十五節。", SpokenText.AnnounceVerse(5, 15));
    }

    [Fact]
    public void English_headings_use_english_book_names()
    {
        Assert.Equal("Genesis, chapter 1.", SpokenText.AnnounceChapter(BibleBooks.All[0], 1, english: true));
        Assert.Equal("Revelation, chapter 22.", SpokenText.AnnounceChapter(BibleBooks.All[65], 22, english: true));
        Assert.Equal("Psalms, chapter 23.", SpokenText.AnnounceChapter(BibleBooks.All[18], 23, english: true));
    }

    [Fact]
    public void English_verse_headings_handle_single_and_range()
    {
        Assert.Equal("Verse 3.", SpokenText.AnnounceVerse(3, 3, english: true));
        Assert.Equal("Verses 5 to 15.", SpokenText.AnnounceVerse(5, 15, english: true));
    }

    [Fact]
    public void Deuterocanon_books_have_english_names()
    {
        Assert.Equal("Enoch", SpokenText.EnglishBookName(BibleBooks.Deuterocanon[0]));
        Assert.Equal("Jubilees", SpokenText.EnglishBookName(BibleBooks.Deuterocanon[1]));
    }

    [Theory]
    [InlineData("起初，上帝創造天地。", true)]
    [InlineData("In the beginning God created", false)]
    [InlineData("第 1 節 verse", true)]
    [InlineData("", false)]
    public void ContainsChinese_detects_cjk_text(string text, bool expected) =>
        Assert.Equal(expected, SpokenText.ContainsChinese(text));
}
