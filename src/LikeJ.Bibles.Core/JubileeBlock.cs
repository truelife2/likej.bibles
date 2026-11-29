namespace LikeJ.Bibles.Core;

/// <summary>
/// 禧年的一框：七個安息年週期（7 × 7 = 49 年），第 50 年才是禧年。
/// Rambam《Mishneh Torah・Shemitah veYovel》10:9：第 49 年是安息年、第 50 年是禧年，
/// 禧年不計入七年週期（第 51 年才開始下一輪）；但 10:7 說第二聖殿被毀後只數七年週期、
/// 不再數第 50 年（現代實務依此）。所以本專案的禧年只是「每 49 年之後的第 50 年」這個位置標記，
/// 不宣稱歷史上真的宣布過禧年，也不宣稱年號是 50 的倍數就是禧年——七年與五十年兩個連續計數
/// 本來就對不齊（7 與 50 互質）。畫面上要寫明這件事。
/// 六千年表的最後一框（5979–6000）被 6000 截斷，<see cref="Cycles"/> 的最後一列可能不滿七年。
/// </summary>
public sealed record JubileeBlock(int FirstYear, IReadOnlyList<HebrewYear> Years)
{
    /// <summary>一框 49 年：七個安息年週期。</summary>
    public const int YearsPerBlock = 49;

    /// <summary>七年週期一列一列排（週期表 UI 直接用）；最後一列可能不滿七年。</summary>
    public IReadOnlyList<IReadOnlyList<HebrewYear>> Cycles => Years
        .Chunk(Shmita.CycleLength)
        .Select(row => (IReadOnlyList<HebrewYear>)[.. row])
        .ToList();

    /// <summary>框內實際有的最後一年；最後一框會被六千年表的 6000 截斷。</summary>
    public int LastYear => Years[^1].Number;

    /// <summary>第 50 年（禧年）。</summary>
    public int JubileeYear => FirstYear + YearsPerBlock;

    /// <summary>禧年還在六千年表內才算得到。</summary>
    public bool HasJubilee => JubileeYear <= Shmita.NewestYear;

    /// <summary>例如「5783–5831」。</summary>
    public string Display => $"{FirstYear}–{LastYear}";

    /// <summary>
    /// 從 AM 1 起算的禧年框編號：第 1 框是 1–49 年，所以 5734–5782 是第 118 框
    /// （5734 = 49 × 117 + 1）。這是算術編號，不宣稱歷史上宣布過 118 次禧年。
    /// </summary>
    public int Number => (FirstYear - 1) / YearsPerBlock + 1;

    public static JubileeBlock Containing(int hebrewYear)
    {
        if (hebrewYear < Shmita.OldestYear || hebrewYear > Shmita.NewestYear)
            throw new ArgumentOutOfRangeException(
                nameof(hebrewYear), hebrewYear,
                $"只支援 {Shmita.OldestYear}–{Shmita.NewestYear} 年的希伯來年號。");

        var first = (hebrewYear - 1) / YearsPerBlock * YearsPerBlock + 1;
        var last = Math.Min(first + YearsPerBlock - 1, Shmita.NewestYear);

        return new JubileeBlock(first, [.. Enumerable.Range(first, last - first + 1).Select(HebrewYear.From)]);
    }
}
