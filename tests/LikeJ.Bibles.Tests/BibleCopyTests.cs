using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

/// <summary>複製格式：一節一行、帶參照時「書名 章:節　經文」，範圍節保留原節號。</summary>
public class BibleCopyTests
{
    [Fact]
    public void Formats_a_verse_with_its_reference() =>
        Assert.Equal(
            "創世記 2:1　天地及萬象已經創造完成。",
            BibleCopy.Verse("創世記", 2, "1", "天地及萬象已經創造完成。", withReference: true));

    [Fact]
    public void Plain_copy_keeps_only_the_text() =>
        Assert.Equal(
            "天地及萬象已經創造完成。",
            BibleCopy.Verse("創世記", 2, "1", "天地及萬象已經創造完成。", withReference: false));

    [Fact]
    public void Joins_verses_one_per_line_in_the_given_order()
    {
        var text = BibleCopy.Verses(
            "詩篇",
            23,
            [("1", "上主是我的牧者。"), ("2", "伊互我倒佇青翠的草埔。")],
            withReference: true);

        Assert.Equal(
            "詩篇" + Environment.NewLine +
            "23:1　上主是我的牧者。" + Environment.NewLine +
            "23:2　伊互我倒佇青翠的草埔。",
            text);
    }

    [Fact]
    public void Book_name_gets_its_own_line()
    {
        var text = BibleCopy.Verses(
            "約翰福音",
            3,
            [("16", "上帝疼世間。"), ("17", "上帝差祂的囝來。"), ("18", "信祂的人無被定罪。")],
            withReference: true);

        var lines = text.Split(Environment.NewLine);

        Assert.Equal(4, lines.Length);
        Assert.Equal("約翰福音", lines[0]);
        Assert.StartsWith("3:16　", lines[1]);
        Assert.StartsWith("3:17　", lines[2]);
        Assert.StartsWith("3:18　", lines[3]);
    }

    [Fact]
    public void Plain_multi_verse_copy_has_no_numbers_at_all()
    {
        var text = BibleCopy.Verses("詩篇", 23, [("1", "上主是我的牧者。"), ("2", "青翠的草埔。")], withReference: false);

        Assert.Equal("上主是我的牧者。" + Environment.NewLine + "青翠的草埔。", text);
    }

    [Fact]
    public void Keeps_a_range_label_as_the_translation_writes_it()
    {
        var text = BibleCopy.Verses("民數記", 1, [("5–15", "以色列的族長…")], withReference: true);

        Assert.Equal("民數記" + Environment.NewLine + "1:5–15　以色列的族長…", text);
    }

    // 同一節在不同譯本只有譯文不同，貼出去要看得出是哪個譯本（第二十六輪）。
    [Fact]
    public void Single_verse_with_reference_names_the_translation() =>
        Assert.Equal(
            "創世記（和合本（2010）） 2:1　天地萬物都造齊了。",
            BibleCopy.Verse("創世記", 2, "1", "天地萬物都造齊了。", withReference: true, versionName: "和合本（2010）"));

    [Fact]
    public void Plain_copy_never_adds_a_translation_name() =>
        Assert.Equal(
            "天地萬物都造齊了。",
            BibleCopy.Verse("創世記", 2, "1", "天地萬物都造齊了。", withReference: false, versionName: "和合本（2010）"));

    [Fact]
    public void Multi_verse_book_line_names_the_translation()
    {
        var text = BibleCopy.Verses("詩篇", 23, [("1", "上主是我的牧者。")], withReference: true, versionName: "現代台語漢字（2021）");

        Assert.Equal("詩篇（現代台語漢字（2021））" + Environment.NewLine + "23:1　上主是我的牧者。", text);
    }
}
