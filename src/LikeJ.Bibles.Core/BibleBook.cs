namespace LikeJ.Bibles.Core;

/// <summary>書卷所屬的大分類；次經不併入舊約，索引與版本挑選都要分開。</summary>
public enum BibleSection
{
    OldTestament,
    NewTestament,
    Deuterocanon,
}

/// <summary>聖經各卷的簡寫、全名與章數；簡寫沿用台灣教會常用的單字縮寫。</summary>
public sealed record BibleBook(
    string Short,
    string Name,
    int Chapters,
    bool OldTestament,
    BibleSection? SectionHint = null)
{
    public BibleSection Section =>
        SectionHint ?? (OldTestament ? BibleSection.OldTestament : BibleSection.NewTestament);

    public string Testament => Section switch
    {
        BibleSection.OldTestament => "舊約",
        BibleSection.NewTestament => "新約",
        _ => "次經",
    };

    public bool IsDeuterocanon => Section == BibleSection.Deuterocanon;
}

public static class BibleBooks
{
    /// <summary>66 卷，順序即聖經正典順序；目錄與統計表都以這個順序為準。</summary>
    public static readonly IReadOnlyList<BibleBook> All =
    [
        new("創", "創世記", 50, true),
        new("出", "出埃及記", 40, true),
        new("利", "利未記", 27, true),
        new("民", "民數記", 36, true),
        new("申", "申命記", 34, true),
        new("書", "約書亞記", 24, true),
        new("士", "士師記", 21, true),
        new("得", "路得記", 4, true),
        new("撒上", "撒母耳記上", 31, true),
        new("撒下", "撒母耳記下", 24, true),
        new("王上", "列王紀上", 22, true),
        new("王下", "列王紀下", 25, true),
        new("代上", "歷代志上", 29, true),
        new("代下", "歷代志下", 36, true),
        new("拉", "以斯拉記", 10, true),
        new("尼", "尼希米記", 13, true),
        new("斯", "以斯帖記", 10, true),
        new("伯", "約伯記", 42, true),
        new("詩", "詩篇", 150, true),
        new("箴", "箴言", 31, true),
        new("傳", "傳道書", 12, true),
        new("歌", "雅歌", 8, true),
        new("賽", "以賽亞書", 66, true),
        new("耶", "耶利米書", 52, true),
        new("哀", "耶利米哀歌", 5, true),
        new("結", "以西結書", 48, true),
        new("但", "但以理書", 12, true),
        new("何", "何西阿書", 14, true),
        new("珥", "約珥書", 3, true),
        new("摩", "阿摩司書", 9, true),
        new("俄", "俄巴底亞書", 1, true),
        new("拿", "約拿書", 4, true),
        new("彌", "彌迦書", 7, true),
        new("鴻", "那鴻書", 3, true),
        new("哈", "哈巴谷書", 3, true),
        new("番", "西番雅書", 3, true),
        new("該", "哈該書", 2, true),
        new("亞", "撒迦利亞書", 14, true),
        new("瑪", "瑪拉基書", 4, true),

        new("太", "馬太福音", 28, false),
        new("可", "馬可福音", 16, false),
        new("路", "路加福音", 24, false),
        new("約", "約翰福音", 21, false),
        new("徒", "使徒行傳", 28, false),
        new("羅", "羅馬書", 16, false),
        new("林前", "哥林多前書", 16, false),
        new("林後", "哥林多後書", 13, false),
        new("加", "加拉太書", 6, false),
        new("弗", "以弗所書", 6, false),
        new("腓", "腓立比書", 4, false),
        new("西", "歌羅西書", 4, false),
        new("帖前", "帖撒羅尼迦前書", 5, false),
        new("帖後", "帖撒羅尼迦後書", 3, false),
        new("提前", "提摩太前書", 6, false),
        new("提後", "提摩太後書", 4, false),
        new("多", "提多書", 3, false),
        new("門", "腓利門書", 1, false),
        new("來", "希伯來書", 13, false),
        new("雅", "雅各書", 5, false),
        new("彼前", "彼得前書", 5, false),
        new("彼後", "彼得後書", 3, false),
        new("約一", "約翰一書", 5, false),
        new("約二", "約翰二書", 1, false),
        new("約三", "約翰三書", 1, false),
        new("猶", "猶大書", 1, false),
        new("啟", "啟示錄", 22, false),
    ];

    /// <summary>
    /// 正典以外的兩部作品。資料在 data\次經，與 66 卷分開放；
    /// 卷名、章數以 docs\07-次經資料規格.md 為準。
    /// </summary>
    public static readonly IReadOnlyList<BibleBook> Deuterocanon =
    [
        new("以諾", "以諾一書", 108, false, BibleSection.Deuterocanon),
        new("禧年", "禧年書", 50, false, BibleSection.Deuterocanon),
    ];

    /// <summary>正典在前、次經在後；標記排序與參照查找用。</summary>
    public static readonly IReadOnlyList<BibleBook> Everything = [.. All, .. Deuterocanon];

    /// <summary>
    /// 下一章；到卷末就接下一卷第 1 章，啟示錄最後一章之後回傳 null。
    /// 次經只在同一部作品內前進，不跨到別的作品（版本會跟著對不上）。
    /// 放在 Core 是因為「跨卷接續」是規則，不是畫面細節。
    /// </summary>
    public static (BibleBook Book, int Chapter)? Next(BibleBook book, int chapter)
    {
        if (chapter < book.Chapters) return (book, chapter + 1);
        if (book.IsDeuterocanon) return null;

        var index = CanonicalIndexOf(book);
        return index >= 0 && index + 1 < All.Count ? (All[index + 1], 1) : null;
    }

    /// <summary>上一章；到卷首就接上一卷最後一章，創世記第 1 章之前回傳 null。</summary>
    public static (BibleBook Book, int Chapter)? Previous(BibleBook book, int chapter)
    {
        if (chapter > 1) return (book, chapter - 1);
        if (book.IsDeuterocanon) return null;

        var index = CanonicalIndexOf(book);
        return index > 0 ? (All[index - 1], All[index - 1].Chapters) : null;
    }

    /// <summary>在正典 66 卷中的位置；找不到時 -1。</summary>
    static int CanonicalIndexOf(BibleBook book)
    {
        for (var i = 0; i < All.Count; i++)
            if (All[i] == book) return i;

        return -1;
    }

    /// <summary>在正典加次經的順序中的位置（標記載入面板後的排序）；找不到時 -1。</summary>
    public static int IndexOf(BibleBook book)
    {
        for (var i = 0; i < Everything.Count; i++)
            if (Everything[i] == book) return i;

        return -1;
    }

    /// <summary>
    /// 先比對簡寫或全名，再比對全名前綴。
    /// 順序很重要：「約」必須先命中約翰福音，不能被「約書亞記」的前綴攔走。
    /// </summary>
    public static BibleBook? Find(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        var text = value.Trim();

        var exact = Everything.FirstOrDefault(book => book.Short == text || book.Name == text);
        if (exact is not null) return exact;

        return Everything.FirstOrDefault(book => book.Name.StartsWith(text, StringComparison.Ordinal));
    }
}
