using System.ComponentModel;
using System.Runtime.CompilerServices;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.ViewModels;

/// <summary>曆法表的一列：一個安息年週期（七年），Number 是從 AM 1 起算的週期編號。</summary>
public sealed record CalendarRow(int Number, string Label, IReadOnlyList<CalendarCell> Cells);

/// <summary>跳轉目標的選項：Name 顯示在下拉，Hint 是輸入框的提示數字。</summary>
public sealed record CalendarJumpTarget(string Name, string Hint)
{
    public override string ToString() => Name;
}

/// <summary>
/// 曆法表的一格：一個希伯來年，加上對照的西元年份範圍；第 7 年是安息年。
/// 只有「目前顯示節期的那一年」會變（滑過就換），所以用可通知的類別，
/// 不重建整個表格——重建會讓滑鼠底下的格子換成新元素，又觸發一次滑過。
/// </summary>
public sealed class CalendarCell(
    int number,
    string rangeText,
    string detailText,
    bool isShmita,
    bool isCurrent,
    bool isTarget,
    string personLabel,
    int personCount,
    bool isFeastYear,
    string eventLabel,
    int eventCount,
    int customEventCount,
    string customPersonLabel,
    int customPersonCount,
    string eventTooltip,
    string personTooltip,
    string customPersonTooltip) : INotifyPropertyChanged
{
    public int Number { get; } = number;

    public string RangeText { get; } = rangeText;

    public string DetailText { get; } = detailText;

    public bool IsShmita { get; } = isShmita;

    public bool IsCurrent { get; } = isCurrent;

    public bool IsTarget { get; } = isTarget;

    /// <summary>這一年有記載的人物；同一年多人時只放代表寫法，例如「大衛」或「摩西 等2位」。</summary>
    public string PersonLabel { get; } = personLabel;

    /// <summary>這一年有幾位不同的人物（同一人的多筆事件只算一位）。</summary>
    public int PersonCount { get; } = personCount;

    public bool HasPersons => PersonCount > 0;

    /// <summary>這一年有幾筆可顯示的事件（聖經事件＋世界歷史），例如「事件 3」。</summary>
    public string EventLabel { get; } = eventLabel;

    public int EventCount { get; } = eventCount;

    public bool HasEvents => EventCount > 0;

    /// <summary>事件標籤的 tooltip：把這一年的人物、聖經大事、世界歷史、自訂事件與自訂人物全部列出。</summary>
    public string EventTooltip { get; } = eventTooltip;

    /// <summary>聖經人物標籤的 tooltip：列出這一年的人物與生、歿、事件。</summary>
    public string PersonTooltip { get; } = personTooltip;

    /// <summary>自訂人物標籤的 tooltip：列出這一年的自訂人物與生、歿、事件。</summary>
    public string CustomPersonTooltip { get; } = customPersonTooltip;

    /// <summary>其中幾筆是使用者自訂的事件；有的年份用不同顏色標示。</summary>
    public int CustomEventCount { get; } = customEventCount;

    public bool HasCustomEvents => CustomEventCount > 0;

    /// <summary>這一年有自訂人物的生或歿；顯示在年格裡，用不同顏色和聖經人物區隔。</summary>
    public string CustomPersonLabel { get; } = customPersonLabel;

    public int CustomPersonCount { get; } = customPersonCount;

    public bool HasCustomPeople => CustomPersonCount > 0;

    private bool _isFeastYear = isFeastYear;

    /// <summary>小卡正在顯示這一年的節期：左側加磚紅細條，和今年的框區隔。</summary>
    public bool IsFeastYear
    {
        get => _isFeastYear;
        set
        {
            if (_isFeastYear == value) return;

            _isFeastYear = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>節期小卡的一列：名稱、西元日期、出處；拉比節期（光明節、普珥節）用較淡的字。</summary>
public sealed record CalendarFeastItem(string Name, string DateText, string Note, bool IsBiblical);

/// <summary>
/// 曆法事件小卡的一列：聖經事件、世界歷史事件或使用者自訂事件。
/// 聖經事件的 Subtitle 是人物，世界歷史事件的 Subtitle 是分類，自訂事件的 Subtitle 是姓名。
/// </summary>
public sealed record CalendarEventItem(
    string Title,
    string Subtitle,
    string BasisText,
    string Reference,
    string Note,
    bool IsWorld,
    bool IsCustom = false)
{
    public bool IsSacred => !IsWorld && !IsCustom;

    public bool IsPlainReference => IsWorld || IsCustom;
}

/// <summary>曆法人物卡裡的自訂人物：姓名、生歿日期與備註，用不同顏色標示。</summary>
public sealed record CalendarCustomPersonItem(
    CustomPerson Person,
    bool IsBirth,
    string? EventTitle = null,
    int Extra = 0)
{
    public string Name => Person.Name;

    public bool IsEvent => EventTitle is not null;

    /// <summary>年格要寫的字：生、歿，或自訂事件名稱。</summary>
    public string Marker => EventTitle ?? (IsBirth ? "生" : "歿");

    public string BirthText => Person.BirthText;

    public string DeathText => Person.DeathText;

    public string BirthHebrewText => Person.BirthHebrewText;

    public string DeathHebrewText => Person.DeathHebrewText;

    public bool HasBirth => Person.HasBirth;

    public bool HasDeath => Person.HasDeath;

    public string Note => Person.Note;

    public string DateText => IsBirth ? Person.BirthText : Person.DeathText;

    public string HebrewYearText => IsBirth ? Person.BirthHebrewText : Person.DeathHebrewText;
}
