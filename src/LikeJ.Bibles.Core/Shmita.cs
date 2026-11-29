namespace LikeJ.Bibles.Core;

/// <summary>
/// 猶太曆的安息年（Shmita，שמיטה）循環。七年一輪：前六年照常耕種，
/// 第七年土地休耕、田產歸所有人與牲畜共享、債務豁免（利 25:1–7；申 15:1–11）。
/// 禧年（Yovel）依利 25:8–12 接在七個安息年之後，但現代已不實行，
/// 所以這裡只按七年一輪計算：希伯來年號是 7 的倍數就是安息年。
/// 一年以猶太新年（Rosh Hashanah，提斯利月 1 日）為界，不是西元 1 月 1 日；
/// 日期換算走 <see cref="HebrewCalendarMath"/>（自製的算術曆），不依賴系統的曆法表。
/// </summary>
public static class Shmita
{
    /// <summary>一輪七年。</summary>
    public const int CycleLength = 7;

    /// <summary>
    /// 傳統上的定錨：第二聖殿被毀前後那一年（3829 AM，約 68–69 CE）是當時的安息年，
    /// 由此每七年一輪往下數，與「年號是 7 的倍數」的算法一致（5782、5789 都對得上）。
    /// </summary>
    public const int EpochYear = 3829;

    /// <summary>六千年表的第一年。</summary>
    public static int OldestYear => HebrewCalendarMath.FirstYear;

    /// <summary>六千年表的最後一年。</summary>
    public static int NewestYear => HebrewCalendarMath.LastYear;

    /// <summary>循環內第幾年，1–7；第 7 年就是安息年。</summary>
    public static int PositionInCycle(int hebrewYear)
    {
        var position = hebrewYear % CycleLength;
        return position == 0 ? CycleLength : position;
    }

    public static bool IsShmitaYear(int hebrewYear) => PositionInCycle(hebrewYear) == CycleLength;

    /// <summary>西元日期落在哪一個希伯來年；給「今天是循環第幾年」用。</summary>
    public static int YearOf(DateOnly date) => HebrewCalendarMath.YearOf(date);
}

/// <summary>
/// 一個希伯來年：年號、在安息年循環中的位置，以及換算成西元的起訖日。
/// </summary>
public sealed record HebrewYear(int Number, int Position, GregorianDate StartsOn, GregorianDate EndsOn)
{
    public bool IsShmita => Position == Shmita.CycleLength;

    /// <summary>循環內第幾年的說法，週期表與畫面直接用。</summary>
    public string PositionDisplay => IsShmita ? "第 7 年（安息年）" : $"第 {Position} 年";

    /// <summary>例如「5789（2028–2029）」「1（西元前 3761–3760）」。</summary>
    public string Display => $"{Number}（{GregorianDate.FormatYearRange(StartsOn, EndsOn)}）";

    public ShmitaCycle Cycle => ShmitaCycle.Containing(Number);

    public static HebrewYear From(int number)
    {
        if (number < Shmita.OldestYear || number > Shmita.NewestYear)
            throw new ArgumentOutOfRangeException(
                nameof(number), number, $"只支援 {Shmita.OldestYear}–{Shmita.NewestYear} 年的希伯來年號。");

        return new HebrewYear(
            number,
            Shmita.PositionInCycle(number),
            HebrewCalendarMath.StartOfYear(number),
            HebrewCalendarMath.EndOfYear(number));
    }
}

/// <summary>
/// 一輪安息年循環的七年，週期表就是這七筆；最後一筆固定是安息年。
/// </summary>
public sealed record ShmitaCycle(int FirstYear, IReadOnlyList<HebrewYear> Years)
{
    public int LastYear => FirstYear + Shmita.CycleLength - 1;

    public HebrewYear ShmitaYear => Years[^1];

    public GregorianDate StartsOn => Years[0].StartsOn;

    public GregorianDate EndsOn => ShmitaYear.EndsOn;

    /// <summary>例如「5783–5789」。</summary>
    public string Display => $"{FirstYear}–{LastYear}";

    /// <summary>
    /// 從 AM 1 起算的安息年週期編號：第 1 輪是 1–7 年，所以 5734–5740 是第 820 輪。
    /// 這是算術編號（創世第 1 年＝第 1 輪），不是歷史上實際宣布過的次數。
    /// </summary>
    public int Number => (FirstYear - 1) / Shmita.CycleLength + 1;

    public static ShmitaCycle Containing(int hebrewYear)
    {
        var first = hebrewYear - (Shmita.PositionInCycle(hebrewYear) - 1);
        var last = first + Shmita.CycleLength - 1;

        if (first < Shmita.OldestYear || last > Shmita.NewestYear)
            throw new ArgumentOutOfRangeException(
                nameof(hebrewYear), hebrewYear,
                $"整輪七年只支援 {Shmita.OldestYear + Shmita.CycleLength - 1}–{Shmita.NewestYear - Shmita.CycleLength + 1} 年的希伯來年號。");

        return new ShmitaCycle(first, [.. Enumerable.Range(first, Shmita.CycleLength).Select(HebrewYear.From)]);
    }
}
