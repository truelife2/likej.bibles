namespace LikeJ.Bibles.Core;

/// <summary>
/// 對照列：同一節號在各欄的經文；該欄這一節沒有內容就是 null。
/// 範圍節（例如台語版把 5–15 節併成一段）只在第一列帶值，後續列該欄留空，
/// 這樣各欄的節號才會落在同一列上。
/// </summary>
public sealed record VerseRow(IReadOnlyList<BibleVerse?> Cells)
{
    public BibleVerse? this[int column] =>
        column >= 0 && column < Cells.Count ? Cells[column] : null;
}

/// <summary>把多個譯本的同章經文排成逐節對照列。</summary>
public static class VerseAligner
{
    /// <summary>兩欄對照的簡便入口。</summary>
    public static IReadOnlyList<VerseRow> Align(IReadOnlyList<BibleVerse> left, IReadOnlyList<BibleVerse> right) =>
        Align([left, right]);

    /// <summary>任意欄數（2–4 欄）的對照；欄序就是畫面由左到右。</summary>
    public static IReadOnlyList<VerseRow> Align(IReadOnlyList<IReadOnlyList<BibleVerse>> columns)
    {
        if (columns.Count == 0) return [];

        var first = int.MaxValue;
        var last = int.MinValue;
        foreach (var column in columns)
        {
            if (column.Count == 0) continue;
            if (column[0].Start < first) first = column[0].Start;
            if (column[^1].End > last) last = column[^1].End;
        }

        if (first == int.MaxValue) return [];

        var rows = new List<VerseRow>();
        var current = new BibleVerse?[columns.Count];
        var index = new int[columns.Count];

        for (var number = first; number <= last; number++)
        {
            for (var column = 0; column < columns.Count; column++)
            {
                var verses = columns[column];
                while (index[column] < verses.Count && verses[index[column]].End < number) index[column]++;
            }

            var unchanged = true;
            var next = new BibleVerse?[columns.Count];
            for (var column = 0; column < columns.Count; column++)
            {
                var verses = columns[column];
                next[column] = index[column] < verses.Count && verses[index[column]].Start <= number
                    ? verses[index[column]]
                    : null;
                if (!Equals(next[column], current[column])) unchanged = false;
            }

            if (unchanged) continue;

            // 一欄的範圍節還在延續、其他欄已經換節時，只有換節的那幾欄帶值，不新增空白列。
            var cells = new BibleVerse?[columns.Count];
            var any = false;
            for (var column = 0; column < columns.Count; column++)
            {
                if (next[column] is null || Equals(next[column], current[column])) continue;
                cells[column] = next[column];
                any = true;
            }

            for (var column = 0; column < columns.Count; column++) current[column] = next[column];

            if (any) rows.Add(new VerseRow(cells));
        }

        return rows;
    }
}
