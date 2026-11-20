using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

/// <summary>直接對 data\聖經 的真實資料做煙霧測試；資料不在時視為失敗，提醒把資料補回。</summary>
public class BibleRepositoryTests
{
    static readonly BibleRepository Repository = CreateRepository();

    static BibleRepository CreateRepository()
    {
        var root = BibleRepository.ResolveDataRoot();
        Assert.NotNull(root);
        return new BibleRepository(root!);
    }

    [Fact]
    public void Every_version_has_all_66_books()
    {
        foreach (var version in BibleRepository.Versions)
        {
            foreach (var book in BibleBooks.All)
            {
                var file = Path.Combine(Repository.DataRoot, version.Code, $"{book.Name}.txt");
                Assert.True(File.Exists(file), $"缺少 {version.Code}\\{book.Name}.txt");
            }
        }
    }

    [Fact]
    public void Reads_genesis_1()
    {
        var reference = BibleReference.TryParse("創1:1-3");

        var verses = Repository.Read("ttvhl2021", reference!);

        Assert.Equal(3, verses.Count);
        Assert.Equal(1, verses[0].Start);
        Assert.Contains("起頭", verses[0].Text);
    }

    [Fact]
    public void Returns_whole_range_verse_on_overlap()
    {
        // 台語版把民數記 1:5-15 併成一段，查 1:5 要整段回傳。
        var reference = BibleReference.TryParse("民1:5");

        var verse = Assert.Single(Repository.Read("ttvhl2021", reference!));

        Assert.Equal((5, 15), (verse.Start, verse.End));
    }

    [Fact]
    public void Psalms_has_150_chapters()
    {
        var psalms = Repository.LoadBook("unv", BibleBooks.Find("詩")!);

        Assert.Equal(150, psalms.Count);
    }

    [Fact]
    public void Rcuv_john_3_16_has_no_inline_footnote()
    {
        var reference = BibleReference.TryParse("約3:16");

        var verse = Assert.Single(Repository.Read("rcuv", reference!));

        Assert.DoesNotContain("[ 3.16]", verse.Text);
        Assert.DoesNotContain("或譯", verse.Text);
    }

    [Fact]
    public void Kjv_is_english_and_uses_the_same_book_names()
    {
        // KJV 是英文譯本，但卷名檔名與其他版本一致（中文卷名），才能直接並排對照。
        var reference = BibleReference.TryParse("創1:1");

        var verse = Assert.Single(Repository.Read("kjv", reference!));

        Assert.Equal("In the beginning God created the heaven and the earth.", verse.Text);
    }
}
