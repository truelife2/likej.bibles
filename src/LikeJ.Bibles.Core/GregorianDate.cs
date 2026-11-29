namespace LikeJ.Bibles.Core;

/// <summary>
/// 西元日期，支援西元前的年份（天文年號：0 = 西元前 1 年、-1 = 西元前 2 年）。
/// <see cref="DateOnly"/> 只收西元 1–9999 年，而希伯來 3761 年以前會落在西元前，
/// 所以六千年表（希伯來 1–6000）用這個型別，不用 DateOnly。
/// 採 proleptic Gregorian：1582 年以前也照現行閏年規則回推，與 <see cref="DateOnly"/> 的算法一致。
/// </summary>
public readonly record struct GregorianDate
{
    /// <summary>年號下限（西元前 100000 年）；只是防手滑，六千年表用不到。</summary>
    public const int MinYear = -99999;

    /// <summary>年號上限。</summary>
    public const int MaxYear = 99999;

    public GregorianDate(int year, int month, int day)
    {
        if (year is < MinYear or > MaxYear)
            throw new ArgumentOutOfRangeException(nameof(year), year, $"年號只支援 {MinYear}–{MaxYear}。");
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), month, "月份只支援 1–12。");
        if (day < 1 || day > DaysInMonth(year, month))
            throw new ArgumentOutOfRangeException(nameof(day), day, $"{YearDisplayOf(year)} 年 {month} 月沒有第 {day} 天。");

        Year = year;
        Month = month;
        Day = day;
    }

    public int Year { get; }

    public int Month { get; }

    public int Day { get; }

    public static bool IsLeapYear(int year) =>
        year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);

    public static int DaysInMonth(int year, int month) => month switch
    {
        2 => IsLeapYear(year) ? 29 : 28,
        4 or 6 or 9 or 11 => 30,
        1 or 3 or 5 or 7 or 8 or 10 or 12 => 31,
        _ => throw new ArgumentOutOfRangeException(nameof(month), month, "月份只支援 1–12。"),
    };

    /// <summary>Rata Die：西元 0001-01-01 記為 1，與 <see cref="HebrewCalendarMath"/> 的固定日同一套。</summary>
    public int DayNumber => (int)(365L * (Year - 1) + FloorDiv(Year - 1, 4) - FloorDiv(Year - 1, 100)
        + FloorDiv(Year - 1, 400) + (367L * Month - 362) / 12
        + (Month <= 2 ? 0 : IsLeapYear(Year) ? -1 : -2) + Day);

    public static GregorianDate FromDayNumber(int dayNumber)
    {
        // Reingold & Dershowitz：先拆 400 年一輪（146097 天），再拆 100 年、4 年、1 年。
        var d0 = dayNumber - 1L;
        var n400 = FloorDiv(d0, 146097);
        var d1 = d0 - 146097 * n400;
        var n100 = FloorDiv(d1, 36524);
        var d2 = d1 - 36524 * n100;
        var n4 = FloorDiv(d2, 1461);
        var d3 = d2 - 1461 * n4;
        var n1 = FloorDiv(d3, 365);
        var year = 400 * n400 + 100 * n100 + 4 * n4 + n1;
        if (n100 != 4 && n1 != 4) year++;

        if (year is < MinYear or > MaxYear)
            throw new ArgumentOutOfRangeException(
                nameof(dayNumber), dayNumber, $"換算出來是西元 {year} 年，超出支援範圍。");

        var remaining = dayNumber - new GregorianDate((int)year, 1, 1).DayNumber;
        var month = 1;
        while (remaining >= DaysInMonth((int)year, month))
        {
            remaining -= DaysInMonth((int)year, month);
            month++;
        }

        return new GregorianDate((int)year, month, remaining + 1);
    }

    public GregorianDate AddDays(int days) => FromDayNumber(DayNumber + days);

    /// <summary>給 <see cref="DateOnly"/> 用的範圍檢查：西元 1–9999 年才換得過去。</summary>
    public bool FitsDateOnly => Year is >= 1 and <= 9999;

    public DateOnly ToDateOnly() => DateOnly.FromDayNumber(DayNumber - 1);

    public static GregorianDate FromDateOnly(DateOnly date) => FromDayNumber(date.DayNumber + 1);

    /// <summary>例如「2028」「西元前 3761」，年表拿來排範圍用。</summary>
    public string YearDisplay => YearDisplayOf(Year);

    /// <summary>例如「西元 2028 年 9 月 21 日」「西元前 3761 年 9 月 7 日」。</summary>
    public string Display => $"{YearDisplay} 年 {Month} 月 {Day} 日";

    /// <summary>例如「2028–2029」「西元前 3761–3760」「西元前 1－西元 1」。</summary>
    public static string FormatYearRange(GregorianDate start, GregorianDate end)
    {
        if (start.Year == end.Year) return start.YearDisplay;
        if (start.Year <= 0 && end.Year <= 0) return $"{start.YearDisplay}–{1 - end.Year}";
        if (start.Year <= 0) return $"{start.YearDisplay}－西元 {end.Year}";

        return $"{start.Year}–{end.Year}";
    }

    /// <summary>
    /// 月單位的範圍，例如「2022/9–2023/9」「西元前 3761/9–3760/9」。
    /// 年表格子放得下，日就留給 ToolTip 與頁尾。
    /// </summary>
    public static string FormatMonthRange(GregorianDate start, GregorianDate end)
    {
        if (start.Year == end.Year) return $"{start.YearDisplay}/{start.Month}";

        if (start.Year <= 0 && end.Year <= 0)
            return $"西元前 {1 - start.Year}/{start.Month}–{1 - end.Year}/{end.Month}";
        if (start.Year <= 0)
            return $"西元前 {1 - start.Year}/{start.Month}－西元 {end.Year}/{end.Month}";

        return $"{start.Year}/{start.Month}–{end.Year}/{end.Month}";
    }

    /// <summary>例如「西元 2022 年 9 月 26 日 – 2023 年 9 月 15 日」。</summary>
    public static string FormatDateRange(GregorianDate start, GregorianDate end) =>
        $"{start.Display} – {end.Display}";

    static string YearDisplayOf(int year) => year <= 0 ? $"西元前 {1 - year}" : $"西元 {year}";

    static long FloorDiv(long value, long divisor) =>
        value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);
}
