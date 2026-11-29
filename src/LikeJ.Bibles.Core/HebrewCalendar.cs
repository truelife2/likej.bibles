namespace LikeJ.Bibles.Core;

/// <summary>
/// 自製的希伯來曆（Hillel II 定下、至今通用的算術曆），不依賴 <c>System.Globalization.HebrewCalendar</c>。
/// 照 Reingold &amp; Dershowitz《Calendrical Calculations》的 molad 與四條延後規則（dechiyot）實作：
/// 猶太新年不得落在週日、週三、週五（Lo ADU Rosh），再用前後年長補正蓋掉另外兩條
/// （GaTaRaD：前一年長 356 天；BeTU'TaKPaT：本年長 382 天），所以年長只會是 353–355 或 383–385 天。
/// 月號沿用 .NET 與以色列民用曆的編法：1 = 提斯利月（猶太新年），閏年 6 = 亞達月一、7 = 亞達月二。
/// 曆法本身可算希伯來 1 年到很遠（見 <see cref="FirstYear"/>／<see cref="LastYear"/>）；
/// 需要 <see cref="DateOnly"/> 的 API（<see cref="RoshHashanah"/>、<see cref="ToDate"/>）只支援
/// 西元 1–9999 年，完整的一年是 3762–13759，邊界年 3761 與 13760 只有部分日期換得過去。
/// 需要西元前的日期（六千年表）請用 <see cref="StartOfYear"/>／<see cref="EndOfYear"/> 的
/// <see cref="GregorianDate"/>。
/// </summary>
public static class HebrewCalendarMath
{
    /// <summary>閏年週期：19 年一輪。</summary>
    public const int LeapCycle = 19;

    /// <summary>六千年表的第一年（亞當被造那年之後算起的第一個完整年）。</summary>
    public const int FirstYear = 1;

    /// <summary>六千年表的最後一年；猶太傳統把歷史畫成六千年，現在是 5787。</summary>
    public const int LastYear = 6000;

    /// <summary>1 提斯利 AM 1 的固定日（Rata Die；西元 0001-01-01 記為 1）。</summary>
    const int EpochFixedDate = -1373427;

    /// <summary>一天有 25920 個 parts（1 part = 3⅓ 秒）。</summary>
    const int PartsPerDay = 25920;

    /// <summary>一個朔望月的長度：29 天 12 小時 793 parts。</summary>
    const int MoladIntervalParts = 13753;

    /// <summary>AM 1 提斯利月的 molad 偏移（11 小時 204 parts）。</summary>
    const int MoladOffsetParts = 12084;

    /// <summary>起訖都落在 <see cref="DateOnly"/> 範圍內的最早希伯來年（3762）。</summary>
    public static int FirstDateOnlyYear { get; } = YearOf(DateOnly.MinValue) + 1;

    /// <summary>起訖都落在 <see cref="DateOnly"/> 範圍內的最晚希伯來年（13759）。</summary>
    public static int LastDateOnlyYear { get; } = YearOf(DateOnly.MaxValue) - 1;

    /// <summary>19 年一輪：第 3、6、8、11、14、17、19 年是閏年。</summary>
    public static bool IsLeapYear(int year) => (7 * year + 1) % LeapCycle < 7;

    /// <summary>這一年有 12 或 13 個月。</summary>
    public static int MonthsInYear(int year) => IsLeapYear(year) ? 13 : 12;

    /// <summary>以猶太新年為界，這一年有幾天：平年 353–355，閏年 383–385。</summary>
    public static int DaysInYear(int year) => NewYearFixedDate(year + 1) - NewYearFixedDate(year);

    /// <summary>六千年表的年界：該年提斯利月 1 日；可以是西元前的日期。</summary>
    public static GregorianDate StartOfYear(int year)
    {
        if (year < FirstYear || year > LastYear)
            throw new ArgumentOutOfRangeException(
                nameof(year), year, $"六千年表只算 {FirstYear}–{LastYear} 年。");

        return GregorianDate.FromDayNumber(NewYearFixedDate(year));
    }

    /// <summary>該年的最後一天（下一年猶太新年的前一天）。</summary>
    public static GregorianDate EndOfYear(int year) =>
        GregorianDate.FromDayNumber(NewYearFixedDate(year + 1)).AddDays(-1);

    /// <summary>某年某個月有幾天；閏年才有第 13 個月。</summary>
    public static int DaysInMonth(int year, int month)
    {
        if (month < 1 || month > MonthsInYear(year))
            throw new ArgumentOutOfRangeException(
                nameof(month), month, $"{year} 年只有 {MonthsInYear(year)} 個月。");

        // 年長個位數：3 = 缺年（瑪西班月、基斯流月都 29 天），4 = 平年，5 = 滿年（兩個月都 30 天）。
        var yearKind = DaysInYear(year) % 10;
        var leap = IsLeapYear(year);

        return month switch
        {
            1 => 30,                              // 提斯利月
            2 => yearKind == 5 ? 30 : 29,         // 瑪西班月
            3 => yearKind == 3 ? 29 : 30,         // 基斯流月
            4 => 29,                              // 提別月
            5 => 30,                              // 細罷特月
            6 => leap ? 30 : 29,                  // 亞達月一（閏年）／亞達月（平年）
            7 => leap ? 29 : 30,                  // 亞達月二（閏年）／尼散月（平年）
            8 => leap ? 30 : 29,                  // 尼散月／以珥月
            9 => leap ? 29 : 30,                  // 以珥月／西彎月
            10 => leap ? 30 : 29,                 // 西彎月／搭模斯月
            11 => leap ? 29 : 30,                 // 搭模斯月／亞布月
            12 => leap ? 30 : 29,                 // 亞布月／以祿月
            _ => 29,                              // 以祿月（閏年第 13 個月）
        };
    }

    /// <summary>該年第一天：提斯利月 1 日（猶太新年）。</summary>
    public static DateOnly RoshHashanah(int year)
    {
        var fixedDate = NewYearFixedDate(year);
        if (fixedDate < 1 || fixedDate > DateOnly.MaxValue.DayNumber + 1)
            throw new ArgumentOutOfRangeException(
                nameof(year), year, $"只支援 {FirstDateOnlyYear - 1}–{LastDateOnlyYear + 1} 年的希伯來年號。");

        return FixedToDate(fixedDate);
    }

    /// <summary>
    /// 把希伯來曆的年月日換成西元日期。年號本身可以落在邊界年（3761、13760），
    /// 只要換算結果還在 <see cref="DateOnly"/> 的範圍內就給過。
    /// </summary>
    public static DateOnly ToDate(int year, int month, int day)
    {
        if (year < 1)
            throw new ArgumentOutOfRangeException(nameof(year), year, "希伯來年號從 1 起算。");
        if (day < 1 || day > DaysInMonth(year, month))
            throw new ArgumentOutOfRangeException(nameof(day), day, $"{year} 年第 {month} 個月沒有第 {day} 天。");

        var fixedDate = NewYearFixedDate(year);
        for (var earlier = 1; earlier < month; earlier++)
            fixedDate += DaysInMonth(year, earlier);
        fixedDate += day - 1;

        if (fixedDate < 1 || fixedDate > DateOnly.MaxValue.DayNumber + 1)
            throw new ArgumentOutOfRangeException(
                nameof(year), year, $"{year} 年 {month} 月 {day} 日超出 DateOnly 能表示的西元 1–9999 年。");

        return FixedToDate(fixedDate);
    }

    /// <summary>
    /// 同 <see cref="ToDate"/>，但回傳可表示西元前的 <see cref="GregorianDate"/>；
    /// 六千年表與節期用這個（希伯來 1 年 = 西元前 3761 年）。
    /// </summary>
    public static GregorianDate ToGregorianDate(int year, int month, int day)
    {
        if (year < FirstYear || year > LastYear)
            throw new ArgumentOutOfRangeException(
                nameof(year), year, $"只支援 {FirstYear}–{LastYear} 年的希伯來年號。");
        if (day < 1 || day > DaysInMonth(year, month))
            throw new ArgumentOutOfRangeException(nameof(day), day, $"{year} 年第 {month} 個月沒有第 {day} 天。");

        var fixedDate = NewYearFixedDate(year);
        for (var earlier = 1; earlier < month; earlier++)
            fixedDate += DaysInMonth(year, earlier);
        fixedDate += day - 1;

        return GregorianDate.FromDayNumber(fixedDate);
    }

    /// <summary>西元日期落在希伯來曆的哪一年哪一月哪一天。</summary>
    public static HebrewDate FromDate(DateOnly date)
    {
        var year = YearOf(date);
        var remaining = FixedDateOf(date) - NewYearFixedDate(year);
        var month = 1;
        while (remaining >= DaysInMonth(year, month))
        {
            remaining -= DaysInMonth(year, month);
            month++;
        }

        return new HebrewDate(year, month, remaining + 1);
    }

    /// <summary>西元日期落在哪一個希伯來年（以猶太新年為界）。</summary>
    public static int YearOf(DateOnly date) => YearOf(GregorianDate.FromDateOnly(date));

    /// <summary>西元日期（含西元前）落在哪一個希伯來年；六千年表與跳轉用。</summary>
    public static int YearOf(GregorianDate date)
    {
        var fixedDate = date.DayNumber;

        // 平均年長約 365.2468 天；先除以 366 低估，再用猶太新年微調，最多加減兩三年。
        var estimate = (int)((fixedDate - EpochFixedDate) / 366) + 1;
        while (NewYearFixedDate(estimate + 1) <= fixedDate) estimate++;
        while (NewYearFixedDate(estimate) > fixedDate) estimate--;

        return estimate;
    }

    /// <summary>該年猶太新年的固定日；不做範圍檢查，供年長推算用。</summary>
    static int NewYearFixedDate(int year) =>
        (int)(EpochFixedDate + ElapsedDays(year) + YearLengthCorrection(year));

    /// <summary>從 AM 1 到該年猶太新年之間累積的天數（molad 加 Lo ADU Rosh）。</summary>
    static int ElapsedDays(int year)
    {
        var monthsElapsed = (int)FloorDiv(235L * year - 234, LeapCycle);
        var partsElapsed = MoladOffsetParts + (long)MoladIntervalParts * monthsElapsed;

        // 年號 0 的 parts 會是負數，除法與取餘都要用數學定義（向下取整、非負餘數），
        // 否則 AM 1 的猶太新年會晚一天（3761 BCE 9 月 8 日，正確是 9 月 7 日）。
        var day = 29L * monthsElapsed + FloorDiv(partsElapsed, PartsPerDay);

        // Lo ADU Rosh：猶太新年不得是週日（1）、週三（4）、週五（6）。
        return (int)(Mod(3 * (day + 1), 7) < 3 ? day + 1 : day);
    }

    /// <summary>把年長 356（前一年）或 382（本年）這兩個不可能的長度延後一天補正。</summary>
    static int YearLengthCorrection(int year)
    {
        var previous = ElapsedDays(year - 1);
        var current = ElapsedDays(year);
        var next = ElapsedDays(year + 1);

        if (next - current == 356) return 2;
        return current - previous == 382 ? 1 : 0;
    }

    static int FixedDateOf(DateOnly date) => date.DayNumber + 1;

    static DateOnly FixedToDate(int fixedDate) => DateOnly.FromDayNumber(fixedDate - 1);

    static long FloorDiv(long value, long divisor) =>
        value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);

    static long Mod(long value, long divisor) => ((value % divisor) + divisor) % divisor;
}

/// <summary>希伯來曆的一個日期；月號 1 = 提斯利月，閏年的 6／7 是亞達月一／二。</summary>
public readonly record struct HebrewDate(int Year, int Month, int Day)
{
    public static HebrewDate FromDate(DateOnly date) => HebrewCalendarMath.FromDate(date);

    public DateOnly ToDate() => HebrewCalendarMath.ToDate(Year, Month, Day);
}
