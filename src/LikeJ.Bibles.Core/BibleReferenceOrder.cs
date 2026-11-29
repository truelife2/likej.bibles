namespace LikeJ.Bibles.Core;

/// <summary>
/// 依書卷順序、章、節給經文參照一個排序鍵；同一年的多筆事件靠這個排回經文順序。
/// 解析不到時排到最後。
/// </summary>
public static class BibleReferenceOrder
{
    public static int Of(string? reference)
    {
        // 多段參照（「創 41:46；創 50:22」）用第一段排；全部都看不懂才排到最後。
        if (!BibleReference.TryParseMany(reference, out var references) || references.Count == 0)
            return int.MaxValue;

        var parsed = references[0];

        var bookOrder = 0;
        foreach (var book in BibleBooks.All)
        {
            if (book.Short == parsed.Book.Short) break;
            bookOrder++;
        }

        return bookOrder * 1_000_000 + parsed.Chapter * 1_000 + (parsed.FromVerse ?? 0);
    }
}
