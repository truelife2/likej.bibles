using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class BibleTextFileTests
{
    [Fact]
    public void Parses_chapters_and_verses()
    {
        const string text = """
            # 創世記

            來源：bible.fhl.net，版本 unv
            章數：50/50

            ## 第 1 章

            1 起初， 神創造天地。
            2 地是空虛混沌。

            ## 第 2 章

            1 天地萬物都造齊了。
            """;

        var chapters = BibleTextFile.Parse(text);

        Assert.Equal(2, chapters.Count);
        Assert.Equal(1, chapters[0].Number);
        Assert.Equal(2, chapters[0].Verses.Count);
        Assert.Equal("起初， 神創造天地。", chapters[0].Verses[0].Text);
        Assert.Equal(2, chapters[1].Number);
    }

    [Fact]
    public void Removes_inline_footnote_from_verse_text()
    {
        const string text = "## 第 3 章\n\n16 「上帝愛世人」( [ 3.16] 「他獨一的兒子」或譯「他的獨生子」；18節同。)賜給他們。\n";

        var verse = BibleTextFile.Parse(text)[0].Verses[0];

        Assert.Equal("「上帝愛世人」賜給他們。", verse.Text);
    }

    [Fact]
    public void Keeps_verse_ranges_intact()
    {
        const string text = "## 第 1 章\n\n5-15 下面是協助恁的人的名單。\n20-43 下面是雅各的後代。\n";

        var verses = BibleTextFile.Parse(text)[0].Verses;

        Assert.Equal(2, verses.Count);
        Assert.Equal((5, 15), (verses[0].Start, verses[0].End));
        Assert.Equal((20, 43), (verses[1].Start, verses[1].End));
        Assert.Equal("5–15", verses[0].Label);
    }
}

public class BibleReferenceTests
{
    [Theory]
    [InlineData("創1:1-5", "創世記", 1, 1, 5)]
    [InlineData("創世記 1:1–5", "創世記", 1, 1, 5)]
    [InlineData("詩23", "詩篇", 23, null, null)]
    [InlineData("太5:3~12", "馬太福音", 5, 3, 12)]
    [InlineData("約一4:8", "約翰一書", 4, 8, 8)]
    public void Parses_reference(string input, string book, int chapter, int? from, int? to)
    {
        var reference = BibleReference.TryParse(input);

        Assert.NotNull(reference);
        Assert.Equal(book, reference.Book.Name);
        Assert.Equal(chapter, reference.Chapter);
        Assert.Equal(from, reference.FromVerse);
        Assert.Equal(to, reference.ToVerse);
    }

    [Fact]
    public void Exact_short_name_wins_over_longer_prefix()
    {
        Assert.Equal("約翰福音", BibleBooks.Find("約")?.Name);
        Assert.Equal("約書亞記", BibleBooks.Find("書")?.Name);
        Assert.Equal("約翰一書", BibleBooks.Find("約一")?.Name);
    }

    [Fact]
    public void Finds_deuterocanon_books_by_short_name_and_full_name()
    {
        Assert.Equal("以諾一書", BibleBooks.Find("以諾")?.Name);
        Assert.Equal("禧年書", BibleBooks.Find("禧年書")?.Name);
        Assert.True(BibleBooks.Find("禧年")?.IsDeuterocanon);
        Assert.Equal(BibleSection.Deuterocanon, BibleBooks.Find("以諾一書")?.Section);
    }

    [Fact]
    public void Deuterocanon_reference_uses_its_own_chapter_count()
    {
        var enoch = BibleReference.TryParse("以諾一書 108:1");

        Assert.NotNull(enoch);
        Assert.Equal((108, 1), (enoch.Chapter, enoch.FromVerse));
        Assert.Null(BibleReference.TryParse("以諾一書 109:1"));
        Assert.Null(BibleReference.TryParse("禧年書 51:1"));
    }

    [Fact]
    public void Splits_multiple_references()
    {
        var references = BibleReference.ParseMany("創1:1-5；詩23；太5:3");

        Assert.Equal(3, references.Count);
        Assert.Equal("詩篇", references[1].Book.Name);
    }

    [Fact]
    public void Parse_many_does_not_split_on_spaces_inside_a_reference()
    {
        var references = BibleReference.ParseMany("創 1:1；詩 23");

        Assert.Equal(2, references.Count);
        Assert.Equal(1, references[0].Chapter);
    }
}

public class BibleNavigationTests
{
    [Fact]
    public void Next_chapter_stays_in_the_same_book()
    {
        var next = BibleBooks.Next(BibleBooks.All[0], 1);

        Assert.NotNull(next);
        Assert.Equal(("創世記", 2), (next.Value.Book.Name, next.Value.Chapter));
    }

    [Fact]
    public void Next_chapter_crosses_into_the_following_book()
    {
        var genesis = BibleBooks.All[0];

        var next = BibleBooks.Next(genesis, genesis.Chapters);

        Assert.NotNull(next);
        Assert.Equal(("出埃及記", 1), (next.Value.Book.Name, next.Value.Chapter));
    }

    [Fact]
    public void Previous_chapter_enters_the_last_chapter_of_the_previous_book()
    {
        var previous = BibleBooks.Previous(BibleBooks.All[1], 1);

        Assert.NotNull(previous);
        Assert.Equal(("創世記", 50), (previous.Value.Book.Name, previous.Value.Chapter));
    }

    [Fact]
    public void There_is_nothing_after_revelation_22()
    {
        var revelation = BibleBooks.All[^1];

        Assert.Null(BibleBooks.Next(revelation, revelation.Chapters));
    }

    [Fact]
    public void There_is_nothing_before_genesis_1()
    {
        Assert.Null(BibleBooks.Previous(BibleBooks.All[0], 1));
    }

    [Fact]
    public void Deuterocanon_navigation_stays_inside_the_same_work()
    {
        var enoch = BibleBooks.Find("以諾一書")!;

        var next = BibleBooks.Next(enoch, 107);

        Assert.NotNull(next);
        Assert.Equal(("以諾一書", 108), (next.Value.Book.Name, next.Value.Chapter));
        Assert.Null(BibleBooks.Next(enoch, enoch.Chapters));
        Assert.Null(BibleBooks.Previous(enoch, 1));

        // 正典最後一卷仍不跨到次經。
        var revelation = BibleBooks.All[^1];
        Assert.Null(BibleBooks.Next(revelation, revelation.Chapters));
    }

    [Fact]
    public void Deuterocanon_sorts_after_the_canon()
    {
        Assert.Equal(66, BibleBooks.IndexOf(BibleBooks.Find("以諾一書")!));
        Assert.Equal(67, BibleBooks.IndexOf(BibleBooks.Find("禧年書")!));
        Assert.Equal(65, BibleBooks.IndexOf(BibleBooks.All[^1]));
    }
}

public class VerseAlignerTests
{
    static BibleVerse V(int start, int end, string text) => new(start, end, text);

    static string Text(VerseRow row, int column) => row[column]?.Text ?? string.Empty;

    [Fact]
    public void Puts_same_verse_numbers_on_one_row()
    {
        var rows = VerseAligner.Align([V(1, 1, "a"), V(2, 2, "b")], [V(1, 1, "x"), V(2, 2, "y")]);

        Assert.Equal(2, rows.Count);
        Assert.Equal(("a", "x"), (Text(rows[0], 0), Text(rows[0], 1)));
        Assert.Equal(("b", "y"), (Text(rows[1], 0), Text(rows[1], 1)));
    }

    [Fact]
    public void Range_verse_appears_once_then_leaves_its_side_empty()
    {
        // 台語版 5–15 節共用一段文字；右欄逐節，後續列左側留空但節號列仍對齊。
        var rows = VerseAligner.Align([V(5, 15, "range")], [V(5, 5, "a"), V(6, 6, "b"), V(7, 7, "c")]);

        Assert.Equal(3, rows.Count);
        Assert.Equal("5–15", rows[0][0]?.Label);
        Assert.Equal((string.Empty, "b"), (Text(rows[1], 0), Text(rows[1], 1)));
    }

    [Fact]
    public void Keeps_psalm_title_verse_zero()
    {
        var rows = VerseAligner.Align([V(0, 0, "標題")], [V(0, 0, "標題")]);

        var row = Assert.Single(rows);
        Assert.Equal("0", row[0]?.Label);
    }

    [Fact]
    public void Skips_verses_missing_on_one_side()
    {
        var rows = VerseAligner.Align([V(1, 1, "a"), V(3, 3, "c")], [V(1, 1, "x"), V(2, 2, "y"), V(3, 3, "z")]);

        Assert.Equal(3, rows.Count);
        Assert.Equal(string.Empty, Text(rows[1], 0));
        Assert.Equal("y", Text(rows[1], 1));
        Assert.Equal("z", Text(rows[2], 1));
    }

    [Fact]
    public void Aligns_four_columns_on_the_same_verse_numbers()
    {
        var rows = VerseAligner.Align(
        [
            [V(1, 1, "a1"), V(2, 2, "a2")],
            [V(1, 1, "b1"), V(2, 2, "b2")],
            [V(2, 2, "c2")],
            [V(1, 1, "d1"), V(2, 2, "d2")],
        ]);

        Assert.Equal(2, rows.Count);
        Assert.Equal(["a1", "b1", "", "d1"], new[] { 0, 1, 2, 3 }.Select(column => Text(rows[0], column)));
        Assert.Equal(["a2", "b2", "c2", "d2"], new[] { 0, 1, 2, 3 }.Select(column => Text(rows[1], column)));
    }

    [Fact]
    public void Range_verse_only_fills_its_own_column_across_four_columns()
    {
        // 第 2 欄是範圍節：只有第一列有字，其他列該欄留空，其他欄照樣逐節。
        var rows = VerseAligner.Align(
        [
            [V(1, 1, "a1"), V(2, 2, "a2"), V(3, 3, "a3")],
            [V(1, 3, "range")],
            [V(1, 1, "c1"), V(2, 2, "c2"), V(3, 3, "c3")],
        ]);

        Assert.Equal(3, rows.Count);
        Assert.Equal("range", Text(rows[0], 1));
        Assert.Equal(string.Empty, Text(rows[1], 1));
        Assert.Equal("c2", Text(rows[1], 2));
    }
}

public class BibleVersionTests
{
    [Fact]
    public void Prints_its_name_for_pickers_and_automation()
    {
        Assert.Equal("和合本（2010，上帝版）", BibleRepository.FindVersion("rcuv")!.ToString());
    }

    [Fact]
    public void Only_offers_the_editions_that_contain_the_book()
    {
        var genesis = BibleBooks.Find("創")!;
        var enoch = BibleBooks.Find("以諾一書")!;

        Assert.Equal(9, BibleRepository.VersionsFor(genesis).Count);
        Assert.All(BibleRepository.VersionsFor(genesis), version => Assert.Equal(BibleCorpus.Canon, version.Corpus));

        Assert.Equal(["enoch_zh", "enoch_charles1917"], BibleRepository.VersionsFor(enoch).Select(version => version.Code));
        Assert.All(BibleRepository.VersionsFor(enoch), version => Assert.Equal(BibleCorpus.Deuterocanon, version.Corpus));
    }

    [Fact]
    public void Finds_deuterocanon_editions_by_code()
    {
        var version = BibleRepository.FindVersion("jubilees_charles1917");

        Assert.NotNull(version);
        Assert.Equal("禧年書（Charles 1917）", version.Name);
        Assert.True(version.Contains(BibleBooks.Find("禧年")!));
        Assert.False(version.Contains(BibleBooks.All[0]));
    }
}
public class BibleFontsTests
{
    [Fact]
    public void Puts_the_chosen_font_first_and_keeps_the_rare_character_fallbacks()
    {
        Assert.Equal(
            "DFKai-SB, Open Han Bible TC, MingLiU-ExtB, MingLiU_HKSCS, Microsoft JhengHei UI",
            BibleFonts.Chain(BibleFonts.Kai));
    }

    [Fact]
    public void Does_not_repeat_a_fallback_as_the_chosen_font()
    {
        Assert.Equal(
            "Open Han Bible TC, MingLiU-ExtB, MingLiU_HKSCS, Microsoft JhengHei UI",
            BibleFonts.Chain(BibleFonts.Han));
    }

    [Fact]
    public void Uses_the_serif_font_when_nothing_is_chosen()
    {
        Assert.StartsWith("Noto Serif TC, Open Han Bible TC", BibleFonts.Chain(null));
    }
}