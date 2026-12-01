using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using LikeJ.Bibles.App.Controls;
using LikeJ.Bibles.App.Speech;
using LikeJ.Bibles.App.ViewModels;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    /// <summary>人物與事件清單是獨立視窗；關掉視窗時把面板還回曆法圖層。</summary>
    private Window? _personWindow;
    private Panel? _personPanelHome;
    private int _personPanelHomeIndex;
    private Thickness _personPanelHomeMargin;
    private HorizontalAlignment _personPanelHomeHorizontal;
    private VerticalAlignment _personPanelHomeVertical;
    private double _personPanelHomeWidth;
    private Thickness _personPanelHomeBorder;
    private Transform? _personPanelHomeTransform;
    private Visibility _personPanelHomeResizeVisibility;
    private Effect? _personPanelHomeEffect;
    private CornerRadius _personPanelHomeCorner;
    private int _personPanelHomeRow;
    private Brush? _personPanelHomeBorderBrush;

    /// <summary>截圖模式只負責拍圖，不覆寫使用者真正的設定檔。</summary>
    private readonly bool _isScreenshot;

    /// <summary>
    /// 人物卡開著時，點年格只負責收起卡片；這一次的 MouseUp 不要讓年格再開節期卡。
    /// 由 PreviewMouseUp 消費掉，避免「關人物卡順便跳成節期」。
    /// </summary>
    private bool _dismissingPersonCard;

    /// <summary>事件卡開著時，點年格只負責收起卡片；這一次的 MouseUp 不要讓年格再開節期卡。</summary>
    private bool _dismissingEventCard;

    /// <summary>人物年表抽屜的拖曳狀態：記住按下時的滑鼠位置與面板位移。</summary>
    private bool _personLookupDragging;
    private Point _personLookupDragStartPoint;
    private Point _personLookupDragOriginStart;
    private double _personLookupDragTranslateXStart;
    private double _personLookupDragTranslateYStart;

    /// <summary>曆法小卡的拖曳狀態；按下先記錄，移動超過門檻才開始拖，避免吃掉連結點擊。</summary>
    private FrameworkElement? _cardDragCandidate;
    private FrameworkElement? _cardDragging;
    private Point _cardDragStartPoint;
    private Thickness _cardDragStartMargin;
    private bool _personCardPinned;
    private bool _eventCardPinned;

    /// <summary>人物視窗上次的寬高；下次開啟沿用，截圖模式不寫。</summary>
    private double? _personWindowWidth;
    private double? _personWindowHeight;
    private double? _personWindowLeft;
    private double? _personWindowTop;

    public MainWindow()
    {
        InitializeComponent();

        _isScreenshot = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SCREENSHOT"));

        // 上次關閉時的視窗大小與位置；截圖、驗收仍可用環境變數覆寫。
        var saved = SettingsFile.Load(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SETTINGS"));
        ApplyGeometry(saved);
        _personWindowWidth = saved.PersonWindowWidth;
        _personWindowHeight = saved.PersonWindowHeight;
        _personWindowLeft = saved.PersonWindowLeft;
        _personWindowTop = saved.PersonWindowTop;

        if (int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_WIDTH"), out var width) && width >= 800)
            Width = width;
        if (int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_HEIGHT"), out var height) && height >= 500)
            Height = height;

        var dataRoot = BibleRepository.ResolveDataRoot();
        _viewModel = new MainViewModel(
            dataRoot is null ? null : new BibleRepository(dataRoot),
            dataRoot,
            saved);
        DataContext = _viewModel;
        _viewModel.ContentReset += OnContentReset;
        _viewModel.VerseLocate += OnVerseLocate;
        _viewModel.ColumnVerseLocate += OnColumnVerseLocate;
        _viewModel.SearchCompleted += OnSearchCompleted;

        // 滾輪一次一節：清單是 CanContentScroll（單位＝列），預設一次跳系統設定的 3 列；
        // 讀經時一格一節比較好對。自由對照每一欄有自己的捲軸，往來源找最近的 ScrollViewer。
        // 閱讀區的捲軸在 ItemsControl 模板裡，要等 Loaded 才拿得到（建構子取用會丟 XamlParseException）。
        FreeColumns.AddHandler(PreviewMouseWheelEvent, new MouseWheelEventHandler(OnFreeColumnMouseWheel), true);

        // 自由對照每一欄都有自己的捲軸；任何一欄在捲動都順手記住位置。
        FreeColumns.AddHandler(
            ScrollViewer.ScrollChangedEvent,
            new ScrollChangedEventHandler((_, _) => RememberCurrentScrollSoon()));

        // 經文清單的捲軸在 ItemsControl 模板裡（虛擬化需要它直接包著 VirtualizingStackPanel），
        // 所以等版面建立好再掛 ScrollChanged：記住看到哪一節。
        // 視窗大小或最大化狀態改變時，經文（尤其是多欄）要重新依新寬度排版；
        // 只靠 WPF 自己的無效化在「最大化 → 還原」這條路徑上會漏掉，行寬會停在舊值。
        SizeChanged += (_, _) => RefreshReadingLayout();
        StateChanged += (_, _) => RefreshReadingLayout();

        Loaded += (_, _) =>
        {
            ReadingScroller.ScrollChanged += OnReadingScrollChanged;
            // 一次滾輪一節（預設是 SystemParameters.WheelScrollLines 列）。
            ReadingScroller.PreviewMouseWheel += OnReadingMouseWheel;
        };
        // 開程式時頁籤記住的各欄位置：ViewModel 在建立時就載入過一次，訂閱之後才補捲。
        Loaded += (_, _) => RestorePendingScroll();

        if (saved.Maximized == true) WindowState = WindowState.Maximized;

        // 設計審核截圖用：LIKEJ_BIBLES_INDEX=books|chapters 讓視窗一開就停在索引頁。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_INDEX") is { Length: > 0 } indexMode)
            _viewModel.OpenIndex(string.Equals(indexMode, "chapters", StringComparison.OrdinalIgnoreCase));

        // 設計審核截圖用：LIKEJ_BIBLES_MARK_PANEL=1 開標記面板；
        // LIKEJ_BIBLES_HIDE_LEVELS=3,5 只顯示其餘分類（預設全不勾＝全顯示，所以要把其餘的勾起來）。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_MARK_PANEL") == "1")
            _viewModel.OpenMarkPanel();

        // 設計審核截圖用：LIKEJ_BIBLES_CALENDAR=1 開曆法表；
        // LIKEJ_BIBLES_CALENDAR_YEAR=5734 再跳到那一年所在的 49 年框；
        // LIKEJ_BIBLES_CALENDAR_JUMP 走跟畫面同一套解析（西元2028、輪827、禧119）。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CALENDAR") == "1")
        {
            _viewModel.OpenCalendar();

            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CALENDAR_YEAR") is { Length: > 0 } calendarYear)
            {
                _viewModel.CalendarJumpText = calendarYear;
                _viewModel.JumpToCalendarYear();
            }

            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CALENDAR_JUMP") is { Length: > 0 } calendarJump)
            {
                if (int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CALENDAR_JUMP_MODE"), out var jumpMode))
                    _viewModel.CalendarJumpMode = jumpMode;

                _viewModel.CalendarJumpText = calendarJump;
                _viewModel.JumpToCalendarYear();
            }

            // 設計審核截圖用：LIKEJ_BIBLES_CALENDAR_FEASTS=5789 打開那一年的節期小卡。
            if (int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CALENDAR_FEASTS"), out var feastYear))
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _viewModel.SelectCalendarYear(feastYear);
                    // 面板剛打開時表格的容器還沒產生，先跑一次版面才找得到那一格。
                    UpdateLayout();
                    if (FindCalendarCell(feastYear) is UIElement cell)
                        ShowFeastCardFor((FrameworkElement)cell);

                    // 再模擬滑到另一年：LIKEJ_BIBLES_CALENDAR_HOVER=5831 走跟滑鼠同一條路徑。
                    if (int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CALENDAR_HOVER"), out var hoverYear)
                        && FindCalendarCell(hoverYear) is UIElement hoverCell)
                    {
                        HoverCalendarCell((FrameworkElement)hoverCell);
                    }
                }), DispatcherPriority.Loaded);
            }

            // 設計審核截圖用：LIKEJ_BIBLES_PERSON_CARD=1656 直接開那一年的曆法人物卡。
            if (int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_CARD"), out var personCardYear))
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _viewModel.SelectCalendarYear(personCardYear);
                    UpdateLayout();
                    if (FindCalendarCell(personCardYear) is UIElement cell)
                        ShowPersonCardFor((FrameworkElement)cell);
                }), DispatcherPriority.Loaded);
            }

            // 設計審核截圖用：LIKEJ_BIBLES_EVENT_CARD=1656 直接開那一年的曆法事件卡。
            if (int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_EVENT_CARD"), out var eventCardYear))
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _viewModel.SelectCalendarYear(eventCardYear);
                    UpdateLayout();
                    if (FindCalendarCell(eventCardYear) is UIElement cell)
                        ShowEventCardFor((FrameworkElement)cell);
                }), DispatcherPriority.Loaded);
            }
        }

        // 設計審核截圖用：LIKEJ_BIBLES_CALENDAR_PERSONS=1 在曆法內開人物清單；
        // LIKEJ_BIBLES_PERSON_PERIOD=王國、LIKEJ_BIBLES_PERSON_QUERY=耶路撒冷 先套篩選。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CALENDAR_PERSONS") == "1")
        {
            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_PERIOD") is { Length: > 0 } personPeriod)
                _viewModel.SelectedPersonPeriod = personPeriod;

            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_QUERY") is { Length: > 0 } personQuery)
                _viewModel.PersonQuery = personQuery;

            _viewModel.OpenPersonLookup();
        }

        // 設計審核截圖用：LIKEJ_BIBLES_PERSON_CHART=1 直接把人物抽屜切成年代圖。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_CHART") == "1")
        {
            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_PERIOD") is { Length: > 0 } chartPeriod)
                _viewModel.SelectedPersonPeriod = chartPeriod;

            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_QUERY") is { Length: > 0 } chartQuery)
                _viewModel.PersonQuery = chartQuery;

            _viewModel.TogglePersonChart();
        }

        // 設計審核截圖用：LIKEJ_BIBLES_PERSON_EVENTS=1／PERSON_HISTORY=1 切到事件或世界歷史。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_EVENTS") == "1")
        {
            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_QUERY") is { Length: > 0 } eventQuery)
                _viewModel.PersonQuery = eventQuery;

            _viewModel.OpenPersonEvents();
        }

        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_HISTORY") == "1")
        {
            _viewModel.OpenPersonHistory();

            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_PERIOD") is { Length: > 0 } historyCategory)
                _viewModel.SelectedPersonPeriod = historyCategory;

            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_QUERY") is { Length: > 0 } historyQuery)
                _viewModel.PersonQuery = historyQuery;
        }

        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_LIFE_FORM") == "1")
        {
            _viewModel.OpenPersonLives();
            _viewModel.BeginPersonLife();
        }

        // 設計審核截圖用：LIKEJ_BIBLES_PERSON_LIFE_EDIT=挪亞 直接開那個人的修改表單（含事件清單）。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_LIFE_EDIT") is { Length: > 0 } editPerson)
        {
            _viewModel.OpenPersonLives();

            if (_viewModel.PersonList.FirstOrDefault(item => item.Person == editPerson) is { } personLife)
                _viewModel.BeginEditPersonLife(personLife);
        }

        // 設計審核截圖用：LIKEJ_BIBLES_PERSON_EVENT_EDIT=挪亞 直接開那個人的第一筆事件表單（人物欄唯讀）。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_EVENT_EDIT") is { Length: > 0 } eventPersonName)
        {
            _viewModel.OpenPersonLives();

            if (_viewModel.PersonList.FirstOrDefault(item => item.Person == eventPersonName) is { } personLife)
            {
                _viewModel.BeginEditPersonLife(personLife);

                if (_viewModel.PersonLifeEvents.FirstOrDefault() is { } personEvent)
                    _viewModel.BeginEditPersonalEvent(personEvent);
            }
        }

        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_WORLD_EVENT_FORM") == "1")
        {
            _viewModel.OpenPersonHistory();
            _viewModel.BeginWorldEvent();
        }

        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SACRED_EVENT_FORM") == "1")
        {
            _viewModel.OpenPersonEvents();
            _viewModel.BeginSacredEvent();
        }

        // 設計審核截圖用：LIKEJ_BIBLES_PERSON_CUSTOM=1 開自訂清單；CUSTOM_FORM=1 再打開新增表單。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_CUSTOM") == "1")
        {
            _viewModel.OpenPersonCustom();

            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CUSTOM_EVENTS") == "1")
                _viewModel.OpenCustomEvents();

            if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CUSTOM_FORM") == "1")
                _viewModel.BeginCustomPerson();
            else if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CUSTOM_PERSON_EVENT") == "1"
                && _viewModel.CustomPersonList.FirstOrDefault() is { } eventPerson)
                _viewModel.BeginCustomPersonEvent(eventPerson);
            else if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CUSTOM_EDIT") == "1"
                && _viewModel.CustomPersonList.FirstOrDefault() is { } customPerson)
                _viewModel.BeginEditCustomPerson(customPerson);
        }

        // 設計審核截圖用：LIKEJ_BIBLES_DELETE_CONFIRM=1 直接開刪除確認浮層（自訂人物第一筆）。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_DELETE_CONFIRM") == "1")
        {
            _viewModel.OpenPersonCustom();

            if (_viewModel.CustomPersonList.FirstOrDefault() is { } confirmPerson)
                _viewModel.AskDelete($"自訂人物「{confirmPerson.Name}」", () => { });
        }

        // 設計審核截圖用：LIKEJ_BIBLES_PERSON_READ=關鍵字 直接讀事件表第一筆符合的經文，
        // 驗證帶出整章後捲到該節。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_PERSON_READ") is { Length: > 0 } readQuery)
        {
            _viewModel.OpenPersonEvents();
            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    _viewModel.PersonQuery = readQuery;
                    if (_viewModel.PersonEventList.FirstOrDefault() is { } readItem)
                        _viewModel.ReadScripture(readItem.Reference);
                }),
                DispatcherPriority.Loaded);
        }

        // 設計審核截圖用：LIKEJ_BIBLES_COMPARE_FROM_COLUMN=2（1 起算）在畫面載好之後，
        // 以第 2 欄的卷章開一個對照頁籤；LIKEJ_BIBLES_COMPARE_FROM_VERSE 可指定捲到第幾節。
        if (int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_COMPARE_FROM_COLUMN"), out var compareFromColumn)
            && compareFromColumn is >= 1 and <= 4)
        {
            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    var verse = int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_COMPARE_FROM_VERSE"), out var shotVerse)
                                && shotVerse > 0
                        ? shotVerse
                        : CaptureFreeAnchors() is { } anchors && anchors.TryGetValue(compareFromColumn - 1, out var anchorVerse)
                            ? anchorVerse
                            : 1;

                    _viewModel.OpenCompareTabFromColumn(compareFromColumn - 1, verse);
                }),
                DispatcherPriority.Loaded);
        }

        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_HIDE_LEVELS") is { Length: > 0 } hiddenLevels)
        {
            var hidden = hiddenLevels
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(part => int.TryParse(part, out var value) ? value : 0)
                .ToHashSet();

            for (var level = 1; level <= MainViewModel.MarkCategoryCount; level++)
                _viewModel.SetMarkLevelVisible(level - 1, !hidden.Contains(level));
        }

        // 設計審核截圖用：LIKEJ_BIBLES_SPEECH=play 直接從指定欄（SPEECH_COLUMN）
        // 的指定節（SPEECH_VERSE）開始朗讀，用來驗證高亮與換節；選單本身不佔版面。
        var speechMode = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SPEECH");
        if (speechMode == "play")
        {
            var speechColumn = int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SPEECH_COLUMN"), out var column)
                ? Math.Clamp(column, 0, 3)
                : 0;
            var speechVerse = int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SPEECH_VERSE"), out var verse) ? verse : 0;

            Dispatcher.BeginInvoke(
                new Action(() => _viewModel.ReadAloud.StartAt(speechColumn, speechVerse)),
                DispatcherPriority.Loaded);
        }

        // 設計審核截圖用：LIKEJ_BIBLES_SELECT=5,6 一開就把第 1 欄這幾節選取起來，
        // 方便比對「選取底色」這種只有選取時才看得到的樣式。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SELECT") is { Length: > 0 } selectVerses)
        {
            foreach (var part in selectVerses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (int.TryParse(part, out var verse) && verse > 0)
                    _viewModel.SelectVerse(0, verse, extend: true);
        }
    }

    /// <summary>Enter 送出：看得懂就跳參照，看不懂就當關鍵字搜尋內文。</summary>
    private void OnReferenceKeyDown(object sender, KeyEventArgs e)
    {
        // 中文輸入法組字中：Enter 是「確認選字」，不要當成「送出查詢」。
        if (e.Key == Key.ImeProcessed) return;
        if (e.Key != Key.Enter) return;

        // 查詢框是 LostFocus 更新（為了不斷開輸入法組字），所以直接讀控制項目前的字。
        _viewModel.SubmitQuery(ReferenceBox.Text);
        ReferenceBox.SelectAll();
        e.Handled = true;
    }

    /// <summary>點進查詢框時全選，直接打字就換掉舊參照。</summary>
    private void OnReferenceFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox box) box.SelectAll();
    }

    // ── 滑鼠導覽：書卷索引與章節切換 ───────────────────────────

    /// <summary>點哪一欄的書名就改哪一欄；對照時各欄共用同一個位置。</summary>
    private static int ColumnIndex(object sender) =>
        sender is FrameworkElement { DataContext: VerseColumn column } ? column.Index : 0;

    private void OnColumnBookClick(object sender, RoutedEventArgs e) =>
        _viewModel.OpenIndex(column: ColumnIndex(sender));

    private void OnColumnChaptersClick(object sender, RoutedEventArgs e) =>
        _viewModel.OpenIndex(true, ColumnIndex(sender));

    private void OnColumnPreviousClick(object sender, RoutedEventArgs e)
    {
        RememberScroll();
        _viewModel.StepColumnChapter(ColumnIndex(sender), -1);
    }

    private void OnColumnNextClick(object sender, RoutedEventArgs e)
    {
        RememberScroll();
        _viewModel.StepColumnChapter(ColumnIndex(sender), 1);
    }

    /// <summary>譯本列右端的 ×：把這一欄移除，後面各欄左移補上。</summary>
    private void OnRemoveColumnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement button) return;

        // 兩段式：第一次只把 × 換成「確定？」，四秒內再按同一顆才真的移除。
        if (ReferenceEquals(_pendingColumnClose, button))
        {
            _columnCloseTimer?.Stop();
            _columnCloseTimer = null;
            _pendingColumnClose = null;
            if (button is ContentControl confirmed) confirmed.Content = "×";

            RememberScroll();
            _viewModel.RemoveColumn(ColumnIndex(button));
            return;
        }

        // 換一顆按（或先前那顆逾時）就把上一顆的字還原。
        if (_pendingColumnClose is ContentControl previous) previous.Content = "×";
        _columnCloseTimer?.Stop();

        _pendingColumnClose = button;
        if (button is ContentControl pending) pending.Content = "確定？";

        _columnCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _columnCloseTimer.Tick += (_, _) =>
        {
            _columnCloseTimer?.Stop();
            _columnCloseTimer = null;
            if (_pendingColumnClose is ContentControl stale) stale.Content = "×";
            _pendingColumnClose = null;
        };
        _columnCloseTimer.Start();
    }

    /// <summary>等第二下確認的欄位 × ；同一時間只會有一顆在等。</summary>
    private FrameworkElement? _pendingColumnClose;

    private DispatcherTimer? _columnCloseTimer;

    private void OnCloseIndexClick(object sender, RoutedEventArgs e) => _viewModel.CloseIndex();

    // ── 人物年表（曆法內查詢） ───────────────────────────────

    private void OnCalendarPersonsClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsPersonLookupOpen)
        {
            ClosePersonWindow();
            _viewModel.ClosePersonLookup();
            return;
        }

        HideFeastCard();
        HidePersonCard();
        _viewModel.OpenPersonLookup();
        EnsurePersonWindow();
    }

    private void OnClosePersonLookupClick(object sender, RoutedEventArgs e)
    {
        ClosePersonWindow();
        _viewModel.ClosePersonLookup();
    }

    /// <summary>把人物面板搬進獨立視窗；截圖模式仍留在曆法圖層，RenderTargetBitmap 才拍得到。</summary>
    void EnsurePersonWindow()
    {
        if (_isScreenshot || _personWindow is not null || PersonLookupPanel.Parent is not Panel home) return;

        _personPanelHome = home;
        _personPanelHomeIndex = home.Children.IndexOf(PersonLookupPanel);
        _personPanelHomeMargin = PersonLookupPanel.Margin;
        _personPanelHomeHorizontal = PersonLookupPanel.HorizontalAlignment;
        _personPanelHomeVertical = PersonLookupPanel.VerticalAlignment;
        _personPanelHomeWidth = PersonLookupPanel.Width;
        _personPanelHomeBorder = PersonLookupPanel.BorderThickness;
        _personPanelHomeTransform = PersonLookupPanel.RenderTransform;
        _personPanelHomeResizeVisibility = PersonLookupResize.Visibility;
        _personPanelHomeEffect = PersonLookupPanel.Effect;
        _personPanelHomeCorner = PersonLookupPanel.CornerRadius;
        _personPanelHomeRow = Grid.GetRow(PersonLookupPanel);
        _personPanelHomeBorderBrush = PersonLookupPanel.BorderBrush;

        home.Children.Remove(PersonLookupPanel);
        Grid.SetRow(PersonLookupPanel, 0);
        PersonLookupPanel.DataContext = _viewModel;
        PersonLookupPanel.Width = double.NaN;
        PersonLookupPanel.Height = double.NaN;
        PersonLookupPanel.Margin = default;
        PersonLookupPanel.HorizontalAlignment = HorizontalAlignment.Stretch;
        PersonLookupPanel.VerticalAlignment = VerticalAlignment.Stretch;
        PersonLookupPanel.BorderThickness = new Thickness(1);
        PersonLookupPanel.BorderBrush = TryFindResource("RuleBrush") as Brush ?? Brushes.Gray;
        PersonLookupPanel.CornerRadius = new CornerRadius(0);
        PersonLookupPanel.RenderTransform = Transform.Identity;
        PersonLookupPanel.ClipToBounds = true;
        // 視窗本身就是紙面：不要再做卡片陰影與圓角，否則視窗邊緣和面板邊框會變成「邊外有邊」。
        PersonLookupPanel.Effect = null;
        PersonLookupResize.Visibility = Visibility.Collapsed;

        var host = new Grid();
        host.Children.Add(PersonLookupPanel);

        // 沿用上次拖出來的大小，但不要超過目前桌面。
        var workArea = SystemParameters.WorkArea;
        var personWidth = Math.Min(_personWindowWidth ?? Math.Max(760, Width * 0.62), workArea.Width);
        var personHeight = Math.Min(_personWindowHeight ?? Math.Max(820, Height * 0.86), workArea.Height);

        var window = new Window
        {
            Owner = this,
            Title = "人物",
            Width = personWidth,
            Height = personHeight,
            MinWidth = 460,
            MinHeight = 420,
            WindowStyle = WindowStyle.None,
            // 透明視窗在 Windows 上沒有原生縮放邊框；改用 WindowChrome 保留系統的拖邊縮放。
            AllowsTransparency = false,
            Background = TryFindResource("PaperBrush") as Brush ?? Brushes.White,
            ResizeMode = ResizeMode.CanResize,
            ShowInTaskbar = false,
            Content = host,
        };

        System.Windows.Shell.WindowChrome.SetWindowChrome(window, new System.Windows.Shell.WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(8),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
        });
        // 上次的位置若還看得到就由那裡開，否則置中在主視窗。
        if (_personWindowLeft is { } savedLeft && _personWindowTop is { } savedTop
            && IsVisibleOnScreen(savedLeft, savedTop, personWidth, personHeight))
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = savedLeft;
            window.Top = savedTop;
        }
        else
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        window.SizeChanged += (_, _) =>
        {
            if (_isScreenshot) return;
            if (window.ActualWidth >= window.MinWidth) _personWindowWidth = window.ActualWidth;
            if (window.ActualHeight >= window.MinHeight) _personWindowHeight = window.ActualHeight;
        };
        window.PreviewKeyDown += (_, args) =>
        {
            if (args.Key != Key.Escape) return;
            args.Handled = true;

            if (_viewModel.IsDeleteConfirmOpen)
            {
                _viewModel.CancelDelete();
                return;
            }

            ClosePersonWindow();
            _viewModel.ClosePersonLookup();
        };
        window.Closed += (_, _) =>
        {
            if (!ReferenceEquals(_personWindow, window)) return;
            _personWindow = null;
            RememberPersonWindowSize(window);
            if (window.Content is Panel host) host.Children.Remove(PersonLookupPanel);
            window.Content = null;
            RestorePersonPanel();
            _viewModel.ClosePersonLookup();
        };

        _personWindow = window;
        window.Show();
        window.Activate();
    }

    void ClosePersonWindow()
    {
        if (_personWindow is not { } window) return;

        _personWindow = null;
        RememberPersonWindowSize(window);
        if (window.Content is Panel host) host.Children.Remove(PersonLookupPanel);
        window.Content = null;
        window.Close();
        RestorePersonPanel();
    }

    /// <summary>記住使用者最後拖出的人物視窗大小與位置，下次開啟沿用。</summary>
    void RememberPersonWindowSize(Window window)
    {
        if (_isScreenshot) return;

        if (window.ActualWidth >= window.MinWidth) _personWindowWidth = window.ActualWidth;
        if (window.ActualHeight >= window.MinHeight) _personWindowHeight = window.ActualHeight;
        if (!double.IsNaN(window.Left)) _personWindowLeft = window.Left;
        if (!double.IsNaN(window.Top)) _personWindowTop = window.Top;
        SaveSettings();
    }

    /// <summary>存下來的位置至少還有一角在虛擬螢幕上才拿來用，免得拔掉外接螢幕後開在看不到的地方。</summary>
    static bool IsVisibleOnScreen(double left, double top, double width, double height)
    {
        const double margin = 60;
        var screenLeft = SystemParameters.VirtualScreenLeft;
        var screenTop = SystemParameters.VirtualScreenTop;
        var screenRight = screenLeft + SystemParameters.VirtualScreenWidth;
        var screenBottom = screenTop + SystemParameters.VirtualScreenHeight;

        return left + width > screenLeft + margin
            && left < screenRight - margin
            && top + height > screenTop + margin
            && top < screenBottom - margin;
    }

    void RestorePersonPanel()
    {
        if (_personPanelHome is null) return;

        PersonLookupPanel.DataContext = null;
        PersonLookupPanel.Width = _personPanelHomeWidth;
        PersonLookupPanel.Height = double.NaN;
        PersonLookupPanel.Margin = _personPanelHomeMargin;
        PersonLookupPanel.HorizontalAlignment = _personPanelHomeHorizontal;
        PersonLookupPanel.VerticalAlignment = _personPanelHomeVertical;
        PersonLookupPanel.BorderThickness = _personPanelHomeBorder;
        PersonLookupPanel.BorderBrush = _personPanelHomeBorderBrush;
        PersonLookupPanel.RenderTransform = _personPanelHomeTransform;
        PersonLookupPanel.Effect = _personPanelHomeEffect;
        PersonLookupPanel.CornerRadius = _personPanelHomeCorner;
        Grid.SetRow(PersonLookupPanel, _personPanelHomeRow);
        PersonLookupPanel.ClipToBounds = false;
        PersonLookupResize.Visibility = _personPanelHomeResizeVisibility;

        var home = _personPanelHome;
        _personPanelHome = null;
        var index = Math.Clamp(_personPanelHomeIndex, 0, home.Children.Count);
        home.Children.Insert(index, PersonLookupPanel);
    }

    /// <summary>
    /// 標題列的模式按鈕只切換清單內容，不負責關閉抽屜；
    /// 關閉只能用「關閉」、Esc，或曆法工具列的「收起人物」。
    /// </summary>
    private void ShowPersonMode(Action open)
    {
        HideFeastCard();
        open();
        EnsurePersonWindow();
    }

    private void OnPersonLivesClick(object sender, RoutedEventArgs e) =>
        ShowPersonMode(_viewModel.OpenPersonLives);

    private void OnPersonChartClick(object sender, RoutedEventArgs e) =>
        ShowPersonMode(_viewModel.OpenPersonChart);

    private void OnPersonEventsClick(object sender, RoutedEventArgs e) =>
        ShowPersonMode(_viewModel.OpenPersonEvents);

    private void OnPersonHistoryClick(object sender, RoutedEventArgs e) =>
        ShowPersonMode(_viewModel.OpenPersonHistory);

    private void OnPersonCustomClick(object sender, RoutedEventArgs e) =>
        ShowPersonMode(_viewModel.OpenPersonCustom);

    private void OnCustomPeopleClick(object sender, RoutedEventArgs e) =>
        _viewModel.OpenCustomPeople();

    private void OnCustomEventsClick(object sender, RoutedEventArgs e) =>
        _viewModel.OpenCustomEvents();

    private void OnAddCustomPersonClick(object sender, RoutedEventArgs e) =>
        _viewModel.BeginCustomPerson();

    private void OnEditCustomPersonClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CustomPerson item }) return;
        _viewModel.BeginEditCustomPerson(item);
    }

    private void OnSaveCustomPersonClick(object sender, RoutedEventArgs e) =>
        _viewModel.SaveCustomPerson();

    private void OnCancelCustomPersonClick(object sender, RoutedEventArgs e) =>
        _viewModel.CancelCustomPerson();

    private void OnDeleteCustomPersonClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CustomPerson item }) return;
        _viewModel.AskDelete($"自訂人物「{item.Name}」", () => _viewModel.DeleteCustomPerson(item));
    }

    private void OnCustomPersonBirthClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Hyperlink { Tag: CustomPerson item }) return;
        HideFeastCard();
        _viewModel.ShowCustomPersonInCalendar(item, birth: true);
    }

    private void OnCustomPersonDeathClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Hyperlink { Tag: CustomPerson item }) return;
        HideFeastCard();
        _viewModel.ShowCustomPersonInCalendar(item, birth: false);
    }

    private void OnAddCustomPersonEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CustomPerson item }) return;
        _viewModel.BeginCustomPersonEvent(item);
    }

    private void OnEditCustomPersonEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CustomPersonEvent item }) return;
        _viewModel.BeginEditCustomPersonEvent(item);
    }

    private void OnSaveCustomPersonEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.SaveCustomPersonEvent();

    private void OnCancelCustomPersonEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.CancelCustomPersonEvent();

    private void OnDeleteCustomPersonEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CustomPersonEvent item }) return;
        _viewModel.AskDelete($"「{item.Person}」的事件「{item.Title}」", () => _viewModel.DeleteCustomPersonEvent(item));
    }

    private void OnCustomPersonEventYearClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Hyperlink { Tag: CustomPersonEvent item }) return;
        HideFeastCard();
        _viewModel.ShowCustomPersonEventInCalendar(item);
    }

    private void OnAddCustomEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.BeginCustomEvent();

    private void OnEditCustomEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CustomEvent item }) return;
        _viewModel.BeginEditCustomEvent(item);
    }

    private void OnSaveCustomEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.SaveCustomEvent();

    private void OnCancelCustomEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.CancelCustomEvent();

    private void OnCustomEventYearClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Hyperlink { Tag: CustomEvent item }) return;
        HideFeastCard();
        _viewModel.ShowCustomEventInCalendar(item);
    }

    private void OnDeleteCustomEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CustomEvent item }) return;
        _viewModel.AskDelete($"自訂事件「{item.Title}」", () => _viewModel.DeleteCustomEvent(item));
    }

    private void OnPersonEventReadClick(object sender, RoutedEventArgs e)
    {
        if (GetPersonEvent(sender) is not { } item) return;
        HideFeastCard();
        _viewModel.ReadPersonEvent(item);
    }

    /// <summary>事件年份做成連結：直接跳到曆法那一年，不再另外放「看那年」按鈕。</summary>
    private void OnPersonEventYearClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Hyperlink link) return;

        var item = link.Tag switch
        {
            PersonEventYearGroup group => group.Events.FirstOrDefault(),
            PersonEvent single => single,
            _ => null,
        };

        if (item is null) return;

        HideFeastCard();
        _viewModel.ShowPersonEventInCalendar(item);
    }

    /// <summary>聖經大事的年份連結：跳到曆法那一年。</summary>
    private void OnSacredEventYearClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Hyperlink { Tag: SacredEvent item }) return;
        HideFeastCard();
        _viewModel.ShowSacredEventInCalendar(item);
    }

    /// <summary>人物生年、卒年各自可點：跳到曆法的那一年。</summary>
    private void OnPersonLifeYearClick(object sender, PersonLifeYearEventArgs e)
    {
        HideFeastCard();
        _viewModel.ShowPersonLifeYearInCalendar(e.Year);
    }

    static PersonEvent? GetPersonEvent(object sender) => sender switch
    {
        FrameworkElement { Tag: PersonEvent item } => item,
        Hyperlink { Tag: PersonEvent item } => item,
        _ => null,
    };

    /// <summary>世界歷史的年份也直接做成連結，不再放「看那年」按鈕。</summary>
    private void OnWorldEventYearClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Hyperlink { Tag: WorldEvent item }) return;
        HideFeastCard();
        _viewModel.ShowWorldEventInCalendar(item);
    }

    private void OnAddPersonLifeClick(object sender, RoutedEventArgs e) =>
        _viewModel.BeginPersonLife();

    private void OnEditPersonLifeClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: PersonLife item }) return;
        _viewModel.BeginEditPersonLife(item);
    }

    private void OnSavePersonLifeClick(object sender, RoutedEventArgs e) =>
        _viewModel.SavePersonLife();

    private void OnCancelPersonLifeClick(object sender, RoutedEventArgs e) =>
        _viewModel.CancelPersonLife();

    private void OnDeletePersonLifeClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: PersonLife item }) return;
        _viewModel.AskDelete($"人物「{item.PersonDisplay}」", () => _viewModel.DeletePersonLife(item));
    }

    private void OnDeleteSacredEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: SacredEvent item }) return;
        _viewModel.AskDelete($"聖經事件「{item.Title}」", () => _viewModel.DeleteSacredEvent(item));
    }

    private void OnDeletePersonalEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: PersonEvent item }) return;
        _viewModel.AskDelete($"「{item.Person}」的事件「{item.Event}」", () => _viewModel.DeletePersonEvent(item));
    }

    private void OnAddSacredEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.BeginSacredEvent();

    private void OnEditSacredEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: SacredEvent item }) return;
        _viewModel.BeginEditSacredEvent(item);
    }

    private void OnEditPersonalEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: PersonEvent item }) return;
        _viewModel.BeginEditPersonalEvent(item);
    }

    private void OnAddPersonLifeEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.BeginAddPersonEvent();

    private void OnSaveSacredEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.SaveSacredEvent();

    private void OnCancelSacredEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.CancelSacredEvent();

    private void OnAddWorldEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.BeginWorldEvent();

    private void OnEditWorldEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: WorldEvent item }) return;
        _viewModel.BeginEditWorldEvent(item);
    }

    private void OnDeleteWorldEventClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: WorldEvent item }) return;
        _viewModel.AskDelete($"世界歷史事件「{item.Event}」", () => _viewModel.DeleteWorldEvent(item));
    }

    private void OnConfirmDeleteClick(object sender, RoutedEventArgs e) =>
        _viewModel.ConfirmDelete();

    private void OnCancelDeleteClick(object sender, RoutedEventArgs e) =>
        _viewModel.CancelDelete();

    private void OnSaveWorldEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.SaveWorldEvent();

    private void OnCancelWorldEventClick(object sender, RoutedEventArgs e) =>
        _viewModel.CancelWorldEvent();

    /// <summary>人物列的經文（通常是推算依據）也可點，帶出整章並定位該節。</summary>
    private void OnPersonReferenceClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Hyperlink { Tag: string reference }) return;
        HideFeastCard();
        _viewModel.ReadScripture(reference);
    }

    /// <summary>切換期別後清單回到最上面，不要停在上一期的捲動位置。</summary>
    private void OnPersonPeriodChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_viewModel.IsPersonLookupOpen) return;

        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                PersonListScroll?.ScrollToTop();
                PersonChartScroll?.ScrollToTop();
                PersonEventScroll?.ScrollToTop();
                PersonHistoryScroll?.ScrollToTop();
                PersonCustomScroll?.ScrollToTop();
            }),
            DispatcherPriority.Loaded);
    }

    /// <summary>抽屜自己吃掉滑鼠事件，點清單不會被外層當成「點表格空白」。</summary>
    private void OnPersonLookupSurfaceClick(object sender, MouseButtonEventArgs e) => e.Handled = true;

    /// <summary>按住標題列拖曳人物年表；放開後留在新位置。</summary>
    private void OnPersonLookupHeaderMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || PersonLookupPanel.Visibility != Visibility.Visible) return;
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;

        if (_personWindow is not null)
        {
            _personWindow.DragMove();
            e.Handled = true;
            return;
        }

        _personLookupDragging = true;
        _personLookupDragStartPoint = e.GetPosition(CalendarOverlay);
        _personLookupDragOriginStart = PersonLookupPanel.TranslatePoint(new Point(0, 0), CalendarOverlay);
        _personLookupDragTranslateXStart = PersonLookupDrag.X;
        _personLookupDragTranslateYStart = PersonLookupDrag.Y;
        PersonLookupPanel.CaptureMouse();
        e.Handled = true;
    }

    private void OnPersonLookupDragMove(object sender, MouseEventArgs e)
    {
        if (!_personLookupDragging) return;

        var point = e.GetPosition(CalendarOverlay);
        var left = _personLookupDragOriginStart.X + (point.X - _personLookupDragStartPoint.X);
        var top = _personLookupDragOriginStart.Y + (point.Y - _personLookupDragStartPoint.Y);

        var maxLeft = Math.Max(0, CalendarOverlay.ActualWidth - PersonLookupPanel.ActualWidth);
        var maxTop = Math.Max(0, CalendarOverlay.ActualHeight - PersonLookupPanel.ActualHeight);
        left = Math.Clamp(left, 0, maxLeft);
        top = Math.Clamp(top, 0, maxTop);

        PersonLookupDrag.X = _personLookupDragTranslateXStart + (left - _personLookupDragOriginStart.X);
        PersonLookupDrag.Y = _personLookupDragTranslateYStart + (top - _personLookupDragOriginStart.Y);
        e.Handled = true;
    }

    private void OnPersonLookupDragEnd(object sender, MouseButtonEventArgs e)
    {
        if (!_personLookupDragging) return;

        _personLookupDragging = false;
        PersonLookupPanel.ReleaseMouseCapture();
        e.Handled = true;
    }

    /// <summary>拖抽屜左緣調寬；右緣固定在右側，寬度夾在 360–960。</summary>
    private void OnPersonLookupResizeDragDelta(object sender, DragDeltaEventArgs e)
    {
        var maxWidth = Math.Max(360, CalendarOverlay.ActualWidth - 24);
        var width = Math.Clamp(PersonLookupPanel.Width - e.HorizontalChange, 360, Math.Min(960, maxWidth));
        PersonLookupPanel.Width = width;
        PersonLookupPanel.UpdateLayout();

        var origin = PersonLookupPanel.TranslatePoint(new Point(0, 0), CalendarOverlay);
        var maxLeft = Math.Max(0, CalendarOverlay.ActualWidth - PersonLookupPanel.ActualWidth);
        if (origin.X < 0) PersonLookupDrag.X -= origin.X;
        else if (origin.X > maxLeft) PersonLookupDrag.X -= origin.X - maxLeft;

        e.Handled = true;
    }

    // ── 曆法小卡拖曳 ─────────────────────────────────────────

    /// <summary>按下小卡：先記錄起點，移動超過一點距離才開始拖，避免吃掉卡片裡的連結點擊。</summary>
    private void OnCardDragStart(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (sender is not FrameworkElement card) return;
        if (!ReferenceEquals(card, PersonCard) && !ReferenceEquals(card, EventCard)) return;

        var source = e.OriginalSource as DependencyObject;
        if (IsInsideButton(source) || IsInsideScrollBar(source)) return;

        _cardDragCandidate = card;
        _cardDragging = null;
        _cardDragStartPoint = e.GetPosition(CalendarOverlay);
        _cardDragStartMargin = card.Margin;
    }

    private void OnCardDragMove(object sender, MouseEventArgs e)
    {
        if (_cardDragCandidate is not { } card) return;

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            ResetCardDrag();
            return;
        }

        var point = e.GetPosition(CalendarOverlay);
        var dx = point.X - _cardDragStartPoint.X;
        var dy = point.Y - _cardDragStartPoint.Y;

        if (_cardDragging is null && Math.Abs(dx) < 3 && Math.Abs(dy) < 3) return;

        if (_cardDragging is null)
        {
            _cardDragging = card;
            card.CaptureMouse();
            if (ReferenceEquals(card, PersonCard)) _personCardPinned = true;
            else if (ReferenceEquals(card, EventCard)) _eventCardPinned = true;
        }

        var left = Math.Clamp(
            _cardDragStartMargin.Left + dx,
            8,
            Math.Max(8, CalendarOverlay.ActualWidth - card.ActualWidth - 8));
        var top = Math.Clamp(
            _cardDragStartMargin.Top + dy,
            8,
            Math.Max(8, CalendarOverlay.ActualHeight - card.ActualHeight - 8));

        card.Margin = new Thickness(left, top, 0, 0);
        e.Handled = true;
    }

    private void OnCardDragEnd(object sender, MouseButtonEventArgs e)
    {
        if (_cardDragging is { } card)
        {
            card.ReleaseMouseCapture();
            e.Handled = true;
        }

        ResetCardDrag();
    }

    void ResetCardDrag()
    {
        _cardDragCandidate = null;
        _cardDragging = null;
    }

    // ── 曆法（六千年表） ─────────────────────────────────────

    private void OnOpenCalendarClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsCalendarOpen)
        {
            HideFeastCard();
            _viewModel.CloseCalendar();
            return;
        }

        HideFeastCard();
        _viewModel.OpenCalendar();
    }

    private void OnCloseCalendarClick(object sender, RoutedEventArgs e)
    {
        HideFeastCard();
        _viewModel.CloseCalendar();
    }

    private void OnPreviousCalendarBlockClick(object sender, RoutedEventArgs e)
    {
        HideFeastCard();
        _viewModel.PreviousCalendarBlock();
    }

    private void OnNextCalendarBlockClick(object sender, RoutedEventArgs e)
    {
        HideFeastCard();
        _viewModel.NextCalendarBlock();
    }

    private void OnCalendarTodayClick(object sender, RoutedEventArgs e)
    {
        HideFeastCard();
        _viewModel.GoToCurrentCalendarYear();
    }

    private void OnCalendarJumpClick(object sender, RoutedEventArgs e)
    {
        HideFeastCard();
        _viewModel.JumpToCalendarYear();
    }

    /// <summary>年號框按 Enter 直接跳；組字中的 Enter 是選字，不算。</summary>
    private void OnCalendarJumpKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.ImeProcessed) return;
        if (e.Key != Key.Enter) return;

        HideFeastCard();
        _viewModel.JumpToCalendarYear();
        e.Handled = true;
    }

    /// <summary>點表格裡的一年：沒開就打開當年的節期卡；已經開著就再點一下收起。</summary>
    private void OnCalendarCellClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not CalendarCell cell) return;

        if (_dismissingPersonCard || _dismissingEventCard)
        {
            _dismissingPersonCard = false;
            _dismissingEventCard = false;
            e.Handled = true;
            return;
        }

        // 節期卡是切換式的：開著時再點一下（滑過跟隨後滑鼠所在的年份）就收起。
        if (FeastLayer.Visibility == Visibility.Visible)
        {
            HideFeastCard();
            e.Handled = true;
            return;
        }

        // 人物清單改成獨立視窗，點年格不再把它收起來。
        HideFeastCard();
        _viewModel.SelectCalendarYear(cell.Number);
        ShowFeastCardFor(element);
        e.Handled = true;
    }

    /// <summary>點年格裡的人物名：同一個名字再點一下收起人物卡。</summary>
    private void OnCalendarPersonLabelClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement label || label.DataContext is not CalendarCell cell) return;

        if (_dismissingPersonCard || _dismissingEventCard)
        {
            _dismissingPersonCard = false;
            _dismissingEventCard = false;
            e.Handled = true;
            return;
        }

        if (PersonLayer.Visibility == Visibility.Visible
            && _viewModel.CalendarSelectedYear == cell.Number)
        {
            HidePersonCard();
            e.Handled = true;
            return;
        }

        HideFeastCard();
        _viewModel.SelectCalendarYear(cell.Number);

        UpdateLayout();
        if (FindCalendarCell(cell.Number) is UIElement element)
            ShowPersonCardFor((FrameworkElement)element);
        else
            ShowPersonCardFor(label);

        e.Handled = true;
    }

    /// <summary>自訂人物也開同一張人物卡；再點同一年就收起。</summary>
    private void OnCalendarCustomPersonLabelClick(object sender, MouseButtonEventArgs e) =>
        OnCalendarPersonLabelClick(sender, e);

    /// <summary>點年格裡的事件數：同一個事件再點一下收起事件卡。</summary>
    private void OnCalendarEventLabelClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement label || label.DataContext is not CalendarCell cell) return;

        if (_dismissingPersonCard || _dismissingEventCard)
        {
            _dismissingPersonCard = false;
            _dismissingEventCard = false;
            e.Handled = true;
            return;
        }

        if (EventLayer.Visibility == Visibility.Visible
            && _viewModel.CalendarSelectedYear == cell.Number)
        {
            HideEventCard();
            e.Handled = true;
            return;
        }

        HideFeastCard();
        _viewModel.SelectCalendarYear(cell.Number);

        UpdateLayout();
        if (FindCalendarCell(cell.Number) is UIElement element)
            ShowEventCardFor((FrameworkElement)element);
        else
            ShowEventCardFor(label);

        e.Handled = true;
    }

    /// <summary>小卡開著時，滑到別的年就直接換那一年的節期，不用再點一次。</summary>
    private void OnCalendarCellHover(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement element) HoverCalendarCell(element);
    }

    /// <summary>滑過某一格：小卡沒開就什麼都不做，開著就換成那一年的節期並跟著移動。</summary>
    private void HoverCalendarCell(FrameworkElement element)
    {
        if (FeastLayer.Visibility != Visibility.Visible) return;
        if (element.DataContext is not CalendarCell cell) return;

        _viewModel.SelectCalendarYear(cell.Number);
        PositionFeastCard(element);
    }

    /// <summary>點到格子以外的地方（標頭、導覽、頁尾、表格空白）就收起年卡與人物清單。</summary>
    private void OnCalendarSurfaceClick(object sender, MouseButtonEventArgs e)
    {
        // 小卡自己吃滑鼠：點卡片本身不要關卡，也不要穿到後面的年格。
        var source = e.OriginalSource as DependencyObject;
        if (IsInsidePersonCard(source)) return;
        if (IsInsideEventCard(source)) return;
        if (IsInsideFeastCard(source)) return;

        // 人物清單是獨立視窗，點曆法空白處不會關掉它。

        // 人物卡不跟著滑鼠走；點年格時只收起卡片，不要順便換成節期卡。
        // 點另一個人物名時交給標籤處理，才能用同一個名字切換開關。
        if (PersonLayer.Visibility == Visibility.Visible && !IsInsidePersonLabel(source))
        {
            // 點年格其他位置則只收起，不要變成節期卡。
            _dismissingPersonCard = IsInsideCalendarCell(source);
            HidePersonCard();
        }

        // 事件卡同理：點事件名交給標籤處理，點其他地方只收起。
        if (EventLayer.Visibility == Visibility.Visible && !IsInsideEventLabel(source))
        {
            _dismissingEventCard = IsInsideCalendarCell(source);
            HideEventCard();
        }

        if (FeastLayer.Visibility != Visibility.Visible) return;
        if (IsInsideCalendarCell(source)) return;

        HideFeastCard();
    }

    private void OnClosePersonCardClick(object sender, RoutedEventArgs e) => HidePersonCard();

    private void OnCloseEventCardClick(object sender, RoutedEventArgs e) => HideEventCard();

    /// <summary>收起人物卡的那一次點擊只關卡片，不要讓年格的 MouseUp 再開節期卡。</summary>
    private void OnCalendarSurfacePreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dismissingPersonCard && !_dismissingEventCard) return;

        _dismissingPersonCard = false;
        _dismissingEventCard = false;
        e.Handled = true;
    }

    static bool IsInsideCalendarCell(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is FrameworkElement { DataContext: CalendarCell }) return true;
            node = VisualTreeHelper.GetParent(node);
        }

        return false;
    }

    static bool IsInsidePersonLabel(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is FrameworkElement { Tag: "PersonLabel" }) return true;
            node = VisualTreeHelper.GetParent(node);
        }

        return false;
    }

    bool IsInsidePersonCard(DependencyObject? node)
    {
        while (node is not null)
        {
            if (ReferenceEquals(node, PersonCard)) return true;
            node = VisualTreeHelper.GetParent(node);
        }

        return false;
    }

    bool IsInsideFeastCard(DependencyObject? node)
    {
        while (node is not null)
        {
            if (ReferenceEquals(node, FeastCard)) return true;
            node = VisualTreeHelper.GetParent(node);
        }

        return false;
    }

    bool IsInsideEventCard(DependencyObject? node)
    {
        while (node is not null)
        {
            if (ReferenceEquals(node, EventCard)) return true;
            node = VisualTreeHelper.GetParent(node);
        }

        return false;
    }

    static bool IsInsideEventLabel(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is FrameworkElement { Tag: "EventLabel" }) return true;
            node = VisualTreeHelper.GetParent(node);
        }

        return false;
    }

    static bool IsInsideScrollBar(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is ScrollBar or Thumb) return true;
            node = VisualTreeHelper.GetParent(node);
        }

        return false;
    }

    static bool IsInsideButton(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is ButtonBase) return true;
            node = VisualTreeHelper.GetParent(node);
        }

        return false;
    }

    private void HideFeastCard()
    {
        HidePersonCard();
        HideEventCard();

        if (FeastLayer.Visibility != Visibility.Visible) return;

        ResetCardDrag();
        FeastLayer.Visibility = Visibility.Collapsed;
        _viewModel.ClearCalendarFeasts();
    }

    private void HidePersonCard()
    {
        if (PersonLayer.Visibility != Visibility.Visible) return;

        _personCardPinned = false;
        ResetCardDrag();
        PersonLayer.Visibility = Visibility.Collapsed;
    }

    private void HideEventCard()
    {
        if (EventLayer.Visibility != Visibility.Visible) return;

        _eventCardPinned = false;
        ResetCardDrag();
        EventLayer.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// 把節期小卡放在格子旁邊：預設在下方，底部空間不夠就改放上方，
    /// 左右也夾在面板內（用 Popup 的話截圖拍不到，所以做成視窗內圖層）。
    /// </summary>
    private void ShowFeastCardFor(FrameworkElement cell)
    {
        PersonLayer.Visibility = Visibility.Collapsed;
        EventLayer.Visibility = Visibility.Collapsed;
        _personCardPinned = false;
        _eventCardPinned = false;
        ResetCardDrag();
        FeastLayer.Visibility = Visibility.Visible;
        FeastCard.UpdateLayout();
        PositionFeastCard(cell);
    }

    void PositionFeastCard(FrameworkElement cell)
    {
        FeastCard.UpdateLayout();

        var width = FeastCard.ActualWidth;
        var height = FeastCard.ActualHeight;
        var origin = cell.TranslatePoint(new Point(0, 0), FeastLayer);
        var layerWidth = FeastLayer.ActualWidth;
        var layerHeight = FeastLayer.ActualHeight;

        var left = Math.Clamp(origin.X, 8, Math.Max(8, layerWidth - width - 8));

        var below = origin.Y + cell.ActualHeight + 6;
        var above = origin.Y - height - 6;

        double top;
        if (below + height <= layerHeight - 8) top = below;
        else if (above >= 8) top = above;
        else top = Math.Clamp(below, 8, Math.Max(8, layerHeight - height - 8));

        FeastCard.Margin = new Thickness(left, top, 0, 0);
    }

    /// <summary>人物卡和節期卡分開；人物卡固定跟著被點的那一格，不隨滑鼠換年。</summary>
    private void ShowPersonCardFor(FrameworkElement cell)
    {
        FeastLayer.Visibility = Visibility.Collapsed;
        _personCardPinned = false;
        ResetCardDrag();
        PersonLayer.Visibility = Visibility.Visible;
        PersonCard.UpdateLayout();
        PositionPersonCard(cell);
    }

    void PositionPersonCard(FrameworkElement cell)
    {
        PersonCard.UpdateLayout();
        if (_personCardPinned) return;

        // 只限制最大高度，不要寫死 Height：寫死會讓下一張短卡片沿用上一個高度，
        // 出現一大片空白。內容少時保持自然高度，內容多時才由 ScrollViewer 自己捲。
        var available = Math.Max(240, PersonLayer.ActualHeight - 16);
        PersonCard.MaxHeight = available;
        PersonCard.Height = double.NaN;
        PersonCard.Measure(new Size(PersonCard.Width, double.PositiveInfinity));
        PersonCard.UpdateLayout();

        var width = PersonCard.ActualWidth;
        var height = PersonCard.ActualHeight;
        var origin = cell.TranslatePoint(new Point(0, 0), PersonLayer);
        var layerWidth = PersonLayer.ActualWidth;
        var layerHeight = PersonLayer.ActualHeight;

        var left = Math.Clamp(origin.X, 8, Math.Max(8, layerWidth - width - 8));

        var below = origin.Y + cell.ActualHeight + 6;
        var above = origin.Y - height - 6;

        double top;
        if (below + height <= layerHeight - 8) top = below;
        else if (above >= 8) top = above;
        else top = Math.Clamp(below, 8, Math.Max(8, layerHeight - height - 8));

        PersonCard.Margin = new Thickness(left, top, 0, 0);
    }

    /// <summary>事件卡：只列那一年的聖經大事與世界歷史，和人物卡分開。</summary>
    private void ShowEventCardFor(FrameworkElement cell)
    {
        FeastLayer.Visibility = Visibility.Collapsed;
        PersonLayer.Visibility = Visibility.Collapsed;
        _eventCardPinned = false;
        ResetCardDrag();
        EventLayer.Visibility = Visibility.Visible;
        EventCard.UpdateLayout();
        PositionEventCard(cell);
    }

    void PositionEventCard(FrameworkElement cell)
    {
        EventCard.UpdateLayout();
        if (_eventCardPinned) return;

        var available = Math.Max(240, EventLayer.ActualHeight - 16);
        EventCard.MaxHeight = available;
        EventCard.Height = double.NaN;
        EventCard.Measure(new Size(EventCard.Width, double.PositiveInfinity));
        EventCard.UpdateLayout();

        var width = EventCard.ActualWidth;
        var height = EventCard.ActualHeight;
        var origin = cell.TranslatePoint(new Point(0, 0), EventLayer);
        var layerWidth = EventLayer.ActualWidth;
        var layerHeight = EventLayer.ActualHeight;

        var left = Math.Clamp(origin.X, 8, Math.Max(8, layerWidth - width - 8));

        var below = origin.Y + cell.ActualHeight + 6;
        var above = origin.Y - height - 6;

        double top;
        if (below + height <= layerHeight - 8) top = below;
        else if (above >= 8) top = above;
        else top = Math.Clamp(below, 8, Math.Max(8, layerHeight - height - 8));

        EventCard.Margin = new Thickness(left, top, 0, 0);
    }

    /// <summary>在曆法表裡找出某一年的格子，供截圖時把小卡放在正確位置。</summary>
    DependencyObject? FindCalendarCell(int year) =>
        Descendants(CalendarRowsHost).FirstOrDefault(
            node => node is FrameworkElement { DataContext: CalendarCell cell } && cell.Number == year);

    // ── 全文搜尋結果 ─────────────────────────────────────────

    /// <summary>頂列「查詢」：開面板並把游標放進輸入框；面板已經開著時就收起來（按鈕此時顯示「關閉」）。</summary>
    private void OnOpenQueryPanelClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsSearchOpen)
        {
            _viewModel.CloseSearch();
            return;
        }

        _viewModel.OpenQueryPanel();
        FocusReferenceBox();
    }

    /// <summary>面板剛顯示時輸入框還拿不到焦點，等版面排完再放；順便全選，直接打字就換掉舊字。</summary>
    private void FocusReferenceBox() =>
        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                ReferenceBox.Focus();
                ReferenceBox.SelectAll();
            }),
            DispatcherPriority.Input);

    // ── 朗讀（TTS） ───────────────────────────────────────────

    private void OnSpeechPanelClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button) return;

        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>選單每次打開都重算：狀態文字、播放／暫停字樣、哪些項目可以按，都跟當下一致。</summary>
    private void OnSpeechMenuOpened(object sender, RoutedEventArgs e)
    {
        var speech = _viewModel.ReadAloud;

        SpeechStatusItem.Header = speech.MenuStatusText;
        SpeechPlayPauseItem.Header = speech.IsActive ? speech.PlayPauseText : "開始朗讀（第 1 欄）";
        SpeechPlayPauseItem.IsEnabled = speech.IsAvailable;
        SpeechStopItem.IsEnabled = speech.IsActive;
        SpeechPreviousItem.IsEnabled = speech.IsActive;
        SpeechNextItem.IsEnabled = speech.IsActive;

        // 欄位可能隨模式增減，每次打開重建成「第 N 欄：譯本名」。
        SpeechColumnItem.Items.Clear();
        var columns = _viewModel.Columns;
        SpeechColumnItem.Visibility = columns.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        SpeechColumnItem.IsEnabled = speech.IsAvailable;
        for (var index = 0; index < columns.Count; index++)
        {
            var item = new MenuItem
            {
                Header = $"第 {index + 1} 欄：{columns[index].Version.Name}",
                Style = (Style)FindResource("VerseMenuItem"),
                Tag = index,
                IsEnabled = speech.IsAvailable,
            };
            item.Click += OnSpeechColumnItemClick;
            SpeechColumnItem.Items.Add(item);
        }
    }

    private void OnSpeechColumnItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: int column }) _viewModel.SpeakColumnChapter(column);
    }

    private void OnSpeechPlayPauseClick(object sender, RoutedEventArgs e) =>
        _viewModel.ReadAloud.TogglePlay(0, _viewModel.SpeechStartVerse(0));

    /// <summary>欄位標頭的「朗讀」：播放中暫停、暫停中繼續；別欄在念時才切換到這一欄。</summary>
    private void OnColumnSpeakClick(object sender, RoutedEventArgs e) =>
        _viewModel.ToggleColumnChapter(ColumnIndex(sender));

    /// <summary>右鍵某一節：只念這一節，或從這一節一路念到章末。</summary>
    private void OnSpeakVerseClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;

        var (column, label) = item.Tag switch
        {
            VerseCell cell => (cell.Column, cell.Label),
            VerseColumn free when item.DataContext is VerseLine line => (free.Index, line.Label),
            _ => (-1, string.Empty),
        };

        if (column < 0) return;

        _viewModel.SpeakVerse(column, label, item.CommandParameter as string == "speakOne");
    }

    private void OnSpeechStopClick(object sender, RoutedEventArgs e) => _viewModel.ReadAloud.Stop();

    private void OnSpeechPreviousClick(object sender, RoutedEventArgs e) => _viewModel.ReadAloud.PreviousVerse();

    private void OnSpeechNextClick(object sender, RoutedEventArgs e) => _viewModel.ReadAloud.NextVerse();

    /// <summary>朗讀設定是模態小視窗：改完按關閉，設定立刻存回 settings.json。</summary>
    private void OnSpeechSettingsClick(object sender, RoutedEventArgs e)
    {
        var window = new SpeechSettingsWindow(_viewModel.ReadAloud) { Owner = this };
        window.ShowDialog();
        SaveSettings();
    }

    /// <summary>點最近查詢：把字放回輸入框並立刻再查一次（不會累積重複紀錄）。</summary>
    private void OnRecentQueryClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string text }) return;

        ReferenceBox.Text = text;
        _viewModel.SubmitQuery(text);
    }

    /// <summary>「清除紀錄」不可逆：第一次按只把按鈕改成「確定清除？」，四秒內再按一次才真的清。</summary>
    private DispatcherTimer? _clearRecentTimer;

    /// <summary>把「最近查詢」清單叫回來（查完之後結果會蓋住它），再挑一筆重查。</summary>
    private void OnToggleRecentListClick(object sender, RoutedEventArgs e) => _viewModel.OpenRecentList();

    /// <summary>「最近查詢」清單右上角的「回到結果」：切回搜尋結果。</summary>
    private void OnShowSearchResultsClick(object sender, RoutedEventArgs e) => _viewModel.ShowSearchResults();

    /// <summary>最近查詢每一列的 ×：兩段式，第一次只變「確定？」，四秒內再按同一顆才刪掉那一筆。</summary>
    private void OnRemoveRecentQueryClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement button || button.Tag is not string query) return;

        if (ReferenceEquals(_pendingRecentDelete, button))
        {
            _recentDeleteTimer?.Stop();
            _recentDeleteTimer = null;
            _pendingRecentDelete = null;
            if (button is ContentControl confirmed) confirmed.Content = "×";

            _viewModel.RemoveRecentQuery(query);
            return;
        }

        // 換一顆按（或先前那顆逾時）就把上一顆的字還原。
        if (_pendingRecentDelete is ContentControl previous) previous.Content = "×";
        _recentDeleteTimer?.Stop();

        _pendingRecentDelete = button;
        if (button is ContentControl pending) pending.Content = "確定？";

        _recentDeleteTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _recentDeleteTimer.Tick += (_, _) =>
        {
            _recentDeleteTimer?.Stop();
            _recentDeleteTimer = null;
            if (_pendingRecentDelete is ContentControl stale) stale.Content = "×";
            _pendingRecentDelete = null;
        };
        _recentDeleteTimer.Start();
    }

    /// <summary>等第二下確認的單筆刪除 ×；同一時間只會有一顆在等。</summary>
    private FrameworkElement? _pendingRecentDelete;

    private DispatcherTimer? _recentDeleteTimer;

    private void OnClearRecentQueriesClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button) return;

        if (_clearRecentTimer is not null)
        {
            _clearRecentTimer.Stop();
            _clearRecentTimer = null;
            ClearRecentButton.Content = "清除紀錄";
            _viewModel.ClearRecentQueries();
            return;
        }

        button.Content = "確定清除？";
        _clearRecentTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _clearRecentTimer.Tick += (_, _) =>
        {
            _clearRecentTimer?.Stop();
            _clearRecentTimer = null;
            ClearRecentButton.Content = "清除紀錄";
        };
        _clearRecentTimer.Start();
    }

    private void OnCloseSearchClick(object sender, RoutedEventArgs e) => _viewModel.CloseSearch();

    /// <summary>點結果列（或右邊的查詢範圍）＝帶出整章並捲到那一節；結果收起來但留著可再開。</summary>
    private void OnSearchHitClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SearchHit hit }) _viewModel.OpenHit(hit);
    }

    /// <summary>查詢結果右鍵「在新頁籤開啟」：另外開一頁停在這一節，原本這一頁不動。</summary>
    private void OnSearchHitNewTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SearchHitRow row }) _viewModel.OpenHitInNewTab(row.Hit);
    }

    /// <summary>查詢結果右鍵「以新欄開啟」：在目前這一頁多加一欄放這一節，最多四欄，並自動切到自由對照。</summary>
    private void OnSearchHitNewColumnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SearchHitRow row }) _viewModel.OpenHitInNewColumn(row.Hit);
    }

    /// <summary>捲到剛跳過去的那一節；版面排完才量得到位置，所以延後一個 dispatcher 週期。</summary>
    private void OnVerseLocate(object? sender, int verse) =>
        Dispatcher.BeginInvoke(() => ScrollToVerse(verse), DispatcherPriority.Background);

    /// <summary>新的一批搜尋結果從頭看：等清單重排完再把捲軸拉回頂端。</summary>
    private void OnSearchCompleted(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(SearchResultsScroller.ScrollToTop, DispatcherPriority.Background);

    /// <summary>自由對照帶入某一欄後只看那一欄：捲到那一節，其他欄留在原位。</summary>
    private void OnColumnVerseLocate(object? sender, (int Column, int Verse) target) =>
        Dispatcher.BeginInvoke(() => ScrollColumnToVerse(target.Column, target.Verse), DispatcherPriority.Background);

    /// <summary>對照／單欄的滾輪：一次一節，不要用系統預設的三列。</summary>
    private void OnReadingMouseWheel(object sender, MouseWheelEventArgs e) =>
        ScrollWheelOneStep(ReadingScroller, e);

    /// <summary>自由對照的滾輪：每一欄各自一節，往事件來源找那一欄的捲軸。</summary>
    private void OnFreeColumnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && AncestorScrollViewer(source) is { } scroller)
            ScrollWheelOneStep(scroller, e);
    }

    private static void ScrollWheelOneStep(ScrollViewer scroller, MouseWheelEventArgs e)
    {
        if (e.Delta == 0) return;

        var step = e.Delta > 0 ? -1 : 1;
        var target = Math.Clamp(scroller.VerticalOffset + step, 0, scroller.ScrollableHeight);
        scroller.ScrollToVerticalOffset(target);
        e.Handled = true;
    }

    private static ScrollViewer? AncestorScrollViewer(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is ScrollViewer scroller) return scroller;

            // 滑鼠在經文上時 OriginalSource 可能是 Run（ContentElement，不是 Visual）；
            // VisualTreeHelper.GetParent 對它會丟 InvalidOperationException，直接讓程式閃退。
            node = node switch
            {
                Visual => VisualTreeHelper.GetParent(node),
                ContentElement content => ContentOperations.GetParent(content),
                _ => LogicalTreeHelper.GetParent(node),
            };
        }

        return null;
    }

    private void ScrollColumnToVerse(int column, int verse)
    {
        if (verse <= 0) return;

        var scrollers = FreeScrollers();
        if (column < 0 || column >= scrollers.Count) return;

        var scroller = scrollers[column];
        if (scroller.Content is not ItemsControl list) return;

        for (var index = 0; index < list.Items.Count; index++)
        {
            if (list.Items[index] is not VerseLine line || !StartsAt(line.Label, verse)) continue;

            if (list.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement container)
            {
                var top = container.TransformToAncestor(scroller).Transform(new Point(0, 0)).Y;
                scroller.ScrollToVerticalOffset(scroller.VerticalOffset + top);
            }

            return;
        }
    }

    private void ScrollToVerse(int verse)
    {
        if (verse <= 0 || _viewModel.IsFreeCompare) return;

        for (var index = 0; index < VerseList.Items.Count; index++)
        {
            if (VerseList.Items[index] is not VerseRowView row) continue;
            if (!row.Cells.Any(cell => StartsAt(cell.Label, verse))) continue;

            // 捲軸單位是「列」（虛擬化 + CanContentScroll），所以直接跳第幾列。
            ReadingScroller.ScrollToVerticalOffset(index);
            return;
        }
    }

    /// <summary>節號欄可能是「5」或「5–15」，只比前面的起始節。</summary>
    private static bool StartsAt(string label, int verse) => verse > 0 && StartOf(label) == verse;

    private void OnBackToBooksClick(object sender, RoutedEventArgs e) => _viewModel.ShowBookList();

    private void OnBookClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: BookEntry entry })
        {
            RememberScroll();
            _viewModel.ChooseBook(entry.Book);
        }
    }

    private void OnChapterClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ChapterEntry entry })
        {
            RememberScroll();
            _viewModel.GoToBook(_viewModel.IndexBook, entry.Number);
        }
    }

    private void OnPreviousChapterClick(object sender, RoutedEventArgs e)
    {
        RememberScroll();
        _viewModel.StepChapter(-1);
    }

    private void OnNextChapterClick(object sender, RoutedEventArgs e)
    {
        RememberScroll();
        _viewModel.StepChapter(1);
    }

    // ── 整節選取與複製 ───────────────────────────────────────

    /// <summary>點節號＝選這一節；Shift 點同一欄另一節＝選一整段。經文本身仍可拖曳選字、Ctrl+C。</summary>
    private void OnVerseLabelClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: VerseCell cell }) return;

        var extend = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        _viewModel.SelectVerse(cell.Column, cell.Verse, extend);
    }

    /// <summary>
    /// 自由對照的節號：選取是「那一欄」的事——點另一欄的節號不會清掉原本那一欄選好的節，
    /// 所以兩個譯本的同一節可以一起複製出來比對。
    /// </summary>
    private void OnFreeVerseLabelClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: VerseLine line }) return;

        var extend = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        _viewModel.SelectVerse(line.Column, line.Verse, extend);
    }

    /// <summary>右鍵選單打開前才決定「複製選取」「取消選取」能不能按，選單不必跟著選取狀態重建。</summary>
    private void OnVerseContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not FrameworkElement { ContextMenu: { } menu }) return;

        var count = _viewModel.SelectionCount;

        // 對照模式右鍵在某一節上，選單就寫出那一節的節號；自由對照那一欄沒有單一節號，維持「這一節」。
        // 用 sender（掛選單的那個 Border）取節號：ContextMenuOpening 發生的當下 menu.PlacementTarget 還是 null，
        // 拿它會永遠得到「這一節」。
        var label = (sender as FrameworkElement)?.DataContext switch
        {
            VerseCell cell => cell.Label,
            VerseLine line => line.Label,
            _ => null,
        };

        // 分類名稱可能改過，每次打開都依目前的 20 類重建子選單。
        PopulateMarkMenu(menu, "verseMarkMenu", VerseMarkMenu);
        PopulateMarkMenu(menu, "chapterMarkMenu", ChapterMarkMenu);

        // 只有真的選了字才顯示「文字標記」；標題順便寫出是哪幾個字，按之前就知道會標什麼。
        var target = ResolveSpanTarget(sender as FrameworkElement);
        _spanTarget = target;

        if (PopulateMarkMenu(menu, "spanMarkMenu", SpanMarkMenu) is { } spanMenu)
        {
            spanMenu.Visibility = target is null ? Visibility.Collapsed : Visibility.Visible;
            spanMenu.Header = target is { } chosen
                ? $"文字標記「{chosen.Text.Substring(chosen.Start, chosen.Length)}」…"
                : "文字標記…";
        }

        // 「用瀏覽器搜尋」：有選字就搜選取的字，沒選字就搜這一節（卷 章:節）；空白格才收起來。
        if (menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.Uid == "searchSelectionMenu") is { } searchItem)
        {
            var selected = SelectedText(target);
            var reference = sender is FrameworkElement owner && VerseAt(owner) is { } at
                ? _viewModel.VerseReferenceOf(at.Column, at.Label)
                : string.Empty;
            _searchQuery = selected.Length > 0 ? selected : reference;

            searchItem.Visibility = _searchQuery.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_searchQuery.Length > 0) searchItem.Header = $"用瀏覽器搜尋「{Shorten(_searchQuery, 24)}」";
        }

        // 沒選字時：這一節（這個譯本）有文字標記就給「取消文字標記」，按一下清掉整節；
        // 有選字時取消只放在「文字標記」子選單裡，上層不重複。
        _clearSpanVerse = target is null && sender is FrameworkElement element ? VerseAt(element) : null;

        if (menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.Uid == "clearSpanMenu") is { } clearSpan)
        {
            clearSpan.Visibility = _clearSpanVerse is { } at && _viewModel.HasAnyMarkSpan(at.Column, at.Label)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            switch (item.CommandParameter as string)
            {
                case "selection":
                    item.Header = count > 0 ? $"複製選取的 {count} 節（含章節）" : "複製選取的段落（含章節）";
                    item.IsEnabled = count > 0;
                    break;
                case "clear":
                    item.IsEnabled = count > 0;
                    break;
                case "speakOne" when label is { Length: > 0 }:
                    item.Header = $"只朗讀第 {label} 節";
                    item.IsEnabled = _viewModel.ReadAloud.IsAvailable;
                    break;
                case "speakFrom" when label is { Length: > 0 }:
                    item.Header = $"從第 {label} 節開始朗讀";
                    item.IsEnabled = _viewModel.ReadAloud.IsAvailable;
                    break;
                case "verse" when label is { Length: > 0 }:
                    item.Header = $"複製第 {label} 節（經文）";
                    break;
                case "verseRef" when label is { Length: > 0 }:
                    item.Header = $"複製第 {label} 節（含章節）";
                    break;
            }
        }
    }

    /// <summary>右鍵「用瀏覽器搜尋」：有選字搜選取的字，沒選字搜這一節的卷章節。</summary>
    private void OnSearchSelectionClick(object sender, RoutedEventArgs e) => OpenWebSearch(_searchQuery);

    /// <summary>選章畫面右鍵：搜尋「卷 章」。</summary>
    private void OnSearchChapterClick(object sender, RoutedEventArgs e) => OpenWebSearch(_chapterSearchQuery);

    /// <summary>選章畫面的右鍵選單打開時，寫出這一章的「卷 章」。</summary>
    private void OnChapterIndexMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu) return;

        var chapter = menu.PlacementTarget is FrameworkElement { DataContext: ChapterEntry entry } ? entry.Number : 0;
        _chapterSearchQuery = _viewModel.ChapterReferenceOf(chapter);

        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            item.Header = _chapterSearchQuery.Length > 0
                ? $"用瀏覽器搜尋「{Shorten(_chapterSearchQuery, 24)}」"
                : "用瀏覽器搜尋這一章";
            item.IsEnabled = _chapterSearchQuery.Length > 0;
        }
    }

    /// <summary>
    /// 閱讀區標頭的卷／章右鍵：寫出這次要查的「卷」或「卷 章」，
    /// 並更新「回到上一個跳轉」的目標與可用狀態。
    /// </summary>
    private void OnColumnPickerMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu) return;

        var query = ColumnPickerQuery(menu);
        var target = _viewModel.BackTargetText(ColumnIndex(menu.PlacementTarget));

        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            if (item.Tag as string == "back")
            {
                item.Header = target.Length > 0 ? $"回到上一個跳轉（{target}）" : "回到上一個跳轉";
                item.IsEnabled = target.Length > 0;
                continue;
            }

            item.Header = query.Length > 0 ? $"用瀏覽器搜尋「{Shorten(query, 24)}」" : "用瀏覽器搜尋";
            item.IsEnabled = query.Length > 0;
        }
    }

    /// <summary>卷／章右鍵「回到上一個跳轉」：只動右鍵的那一欄。</summary>
    private void OnColumnBackClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement item) _viewModel.GoBackColumn(ColumnIndex(item));
    }

    private void OnSearchColumnPickerClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item) OpenWebSearch(ColumnPickerQuery(item));
    }

    /// <summary>卷／章右鍵要查的字：Tag=book 是卷名，其餘是「卷 章」。</summary>
    private static string ColumnPickerQuery(FrameworkElement element) => element.DataContext switch
    {
        VerseColumn column => element.Tag as string == "book"
            ? column.BookName
            : $"{column.BookName} {column.Chapter}",
        _ => string.Empty,
    };

    /// <summary>用系統預設瀏覽器開 Google 搜尋；沒有預設瀏覽器或系統拒絕就靜默，不彈錯誤蓋住畫面。</summary>
    private static void OpenWebSearch(string query)
    {
        var url = WebSearch.UrlFor(query);
        if (url.Length == 0) return;

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // 這次就不搜尋。
        }
    }

    private void OnCopyVerseClick(object sender, RoutedEventArgs e) => CopyVerseFromMenu(sender, false);

    private void OnCopyVerseWithReferenceClick(object sender, RoutedEventArgs e) => CopyVerseFromMenu(sender, true);

    private void CopyVerseFromMenu(object sender, bool withReference)
    {
        if (sender is not MenuItem item) return;

        var text = item.Tag switch
        {
            VerseCell cell => _viewModel.CopyCell(cell, withReference),
            VerseColumn column when item.DataContext is VerseLine line =>
                _viewModel.CopyLine(column, line.Label, line.Text, withReference),
            _ => string.Empty,
        };

        CopyToClipboard(text);
    }

    private void OnCopySelectionClick(object sender, RoutedEventArgs e) =>
        CopyToClipboard(_viewModel.CopySelection(withReference: true));

    // ── 經文標記（20 類） ──

    private const string VerseMarkMenu = "verse";
    private const string ChapterMarkMenu = "chapter";
    private const string SearchMarkMenu = "search";
    private const string RowMarkMenu = "row";
    private const string SpanMarkMenu = "span";

    /// <summary>右鍵時選取的那幾個字；選單關掉前都靠它，因為子選單拿不到當時的選取範圍。</summary>
    private (int Column, string Label, string Text, int Start, int Length)? _spanTarget;

    /// <summary>「用瀏覽器搜尋」這次要查的字：有選字是選取範圍，沒選字是「卷 章:節」。</summary>
    private string _searchQuery = string.Empty;

    /// <summary>選章畫面右鍵要查的「卷 章」；選單打開時才算。</summary>
    private string _chapterSearchQuery = string.Empty;

    /// <summary>右鍵時（沒選字）那一節是哪一欄的第幾節；「取消文字標記」用它清掉整節。</summary>
    private (int Column, string Label)? _clearSpanVerse;

    /// <summary>
    /// 把「標記」子選單重建為目前的 20 類：名稱可能改過，不能寫死在 XAML。
    /// kind 決定點下去要標哪一種列（經文、整章、查詢結果、標記清單、選取的字）。
    /// </summary>
    private MenuItem? PopulateMarkMenu(ContextMenu menu, string uid, string kind)
    {
        var submenu = menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.Uid == uid);
        if (submenu is null) return null;

        submenu.Items.Clear();

        foreach (var category in _viewModel.MarkCategories)
        {
            var item = new MenuItem
            {
                Header = MarkCategoryHeader(category),
                CommandParameter = category.Number.ToString(CultureInfo.InvariantCulture),
                Tag = kind,
                Style = (Style)FindResource("VerseMenuItem"),
            };
            item.Click += OnMarkCategoryMenuClick;
            // Header 是色塊＋文字的 StackPanel，UIAutomation 讀不到名字，這裡補上（螢幕閱讀器也靠它）。
            AutomationProperties.SetName(item, category.DisplayName);
            submenu.Items.Add(item);
        }

        submenu.Items.Add(new Separator { Style = (Style)FindResource("VerseMenuSeparator") });

        var clear = new MenuItem
        {
            Header = kind switch
            {
                ChapterMarkMenu => "取消整章標記",
                SpanMarkMenu => "取消文字標記",
                _ => "取消標記",
            },
            CommandParameter = "0",
            Tag = kind,
            Style = (Style)FindResource("VerseMenuItem"),
        };
        clear.Click += OnMarkCategoryMenuClick;
        submenu.Items.Add(clear);

        return submenu;
    }

    /// <summary>
    /// 右鍵那一節裡目前選取的範圍；沒有選字就回 null（選單的「標記選取的字」整項收起來）。
    /// 對照模式是 VerseCell、自由對照是 VerseLine；文字用目前畫面上那一欄的版本。
    /// </summary>
    private (int Column, string Label, string Text, int Start, int Length)? ResolveSpanTarget(FrameworkElement? border)
    {
        if (border is null) return null;

        // 選單現在掛在 SelectableVerse 本身，sender 就是它；舊的 Border 掛法仍相容。
        var verse = border as SelectableVerse ?? Descendants(border).OfType<SelectableVerse>().FirstOrDefault();
        if (verse is null || !verse.TryGetSelectionRange(out var start, out var length)) return null;

        return border.DataContext switch
        {
            VerseCell cell => (cell.Column, cell.Label, cell.Text, start, length),
            VerseLine line => (line.Column, line.Label, line.Text, start, length),
            _ => null,
        };
    }

    /// <summary>選取範圍裡的字（去掉前後空白）；沒選字或範圍不合理就回空字串。</summary>
    private static string SelectedText((int Column, string Label, string Text, int Start, int Length)? target)
    {
        if (target is not { Length: > 0 } span) return string.Empty;
        if (span.Start < 0 || span.Start + span.Length > span.Text.Length) return string.Empty;

        return span.Text.Substring(span.Start, span.Length).Trim();
    }

    /// <summary>選單標題只放前幾個字；長選取不把選單撐成滿版，換行改成空白。</summary>
    private static string Shorten(string text, int max)
    {
        var single = text.Replace('\r', ' ').Replace('\n', ' ');
        return single.Length <= max ? single : single[..max] + "…";
    }

    /// <summary>右鍵選單的一類：12px 色塊＋分類名稱（沒命名就是「分類 N」）。</summary>
    private static object MarkCategoryHeader(MarkCategoryItem category)
    {
        var swatch = new Border
        {
            Width = 12,
            Height = 12,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(1),
            BorderBrush = Application.Current?.TryFindResource("RuleBrush") as Brush ?? Brushes.Transparent,
            Background = Application.Current?.TryFindResource($"Mark{category.Number}Brush") as Brush
                         ?? Brushes.Transparent,
        };

        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(swatch);
        panel.Children.Add(new TextBlock { Text = category.DisplayName });
        return panel;
    }

    /// <summary>四種右鍵選單共用的「標成第 N 類／取消」：0 就是取消。</summary>
    /// <summary>右鍵那一節是哪一欄的第幾節；對照看 DataContext 的 VerseCell、自由看 VerseLine。</summary>
    private static (int Column, string Label)? VerseAt(FrameworkElement element) => element.DataContext switch
    {
        VerseCell cell => (cell.Column, cell.Label),
        VerseLine line => (line.Column, line.Label),
        _ => null,
    };

    /// <summary>沒選字時清掉這一節（這個譯本）所有文字標記。</summary>
    private void OnClearSpanMenuClick(object sender, RoutedEventArgs e)
    {
        if (_clearSpanVerse is { } at) _viewModel.ClearMarkSpansAt(at.Column, at.Label);
    }

    private void OnMarkCategoryMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;
        if (!int.TryParse(item.CommandParameter as string, out var level)) return;

        switch (item.Tag as string)
        {
            case VerseMarkMenu:
                // 子選單繼承上一層的 DataContext：對照模式是 VerseCell、自由對照是 VerseLine。
                switch (item.DataContext)
                {
                    case VerseCell cell:
                        _viewModel.SetMarkAt(cell.Column, cell.Label, level);
                        break;
                    case VerseLine line:
                        _viewModel.SetMarkAt(line.Column, line.Label, level);
                        break;
                }

                break;

            case ChapterMarkMenu:
                // 章標記只認「第幾欄」，章節由那一欄目前顯示的卷章決定。
                switch (item.DataContext)
                {
                    case VerseCell cell:
                        _viewModel.SetChapterMark(cell.Column, level);
                        break;
                    case VerseLine line:
                        _viewModel.SetChapterMark(line.Column, level);
                        break;
                }

                break;

            case SearchMarkMenu:
                if (item.DataContext is SearchHitRow hitRow) _viewModel.SetMarkAt(hitRow.Hit, level);
                break;

            case RowMarkMenu:
                if (item.DataContext is MarkRow markRow) _viewModel.SetMarkLevel(markRow, level);
                break;

            case SpanMarkMenu:
                if (_spanTarget is not { } span) break;

                if (level <= 0)
                    _viewModel.ClearMarkSpan(span.Column, span.Label, span.Start, span.Length);
                else
                    _viewModel.SetMarkSpan(span.Column, span.Label, span.Start, span.Length, level);

                break;
        }
    }

    /// <summary>面板標頭的「全勾」：20 類全部勾選。</summary>
    private void OnCheckAllMarkCategoriesClick(object sender, RoutedEventArgs e) =>
        _viewModel.SetAllMarkCategoriesVisible(true);

    /// <summary>「全不勾」：20 類全部取消；依既有規則，全部不勾＝顯示全部。</summary>
    private void OnUncheckAllMarkCategoriesClick(object sender, RoutedEventArgs e) =>
        _viewModel.SetAllMarkCategoriesVisible(false);

    /// <summary>「反選」：勾的變不勾、不勾的變勾。</summary>
    private void OnInvertMarkCategoriesClick(object sender, RoutedEventArgs e) =>
        _viewModel.InvertMarkCategoriesVisible();

    /// <summary>面板標頭的分類：雙擊或右鍵改名（不開對話框，原位換成輸入框）。</summary>
    private void OnMarkCategoryRenameRequested(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: MarkCategoryItem category }) return;

        e.Handled = true;
        category.BeginRename();
    }

    /// <summary>輸入框顯示後才搶焦點（剛切 Visibility 時還不能 Focus）。</summary>
    private void OnMarkCategoryRenameBoxVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox box || !box.IsVisible) return;

        box.Dispatcher.BeginInvoke(
            () =>
            {
                box.Focus();
                box.SelectAll();
            },
            DispatcherPriority.Input);
    }

    private void OnMarkCategoryRenameKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: MarkCategoryItem category }) return;

        if (e.Key == Key.Enter)
        {
            category.CommitRename();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            category.CancelRename();
            e.Handled = true;
        }
    }

    /// <summary>點到別處就等於確定（和一般重新命名欄位的習慣一致）。</summary>
    private void OnMarkCategoryRenameLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox { DataContext: MarkCategoryItem category }) return;
        if (category.IsRenaming) category.CommitRename();
    }

    private void OnOpenMarkPanelClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsMarkPanelOpen) _viewModel.CloseMarkPanel();
        else _viewModel.OpenMarkPanel();
    }

    private void OnCloseMarkPanelClick(object sender, RoutedEventArgs e) => _viewModel.CloseMarkPanel();

    private void OnMarkRowClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: MarkRow row }) _viewModel.OpenMark(row);
    }

    /// <summary>標記清單右鍵「在新頁籤開啟」：另外開一頁停在這個標記的位置。</summary>
    private void OnMarkRowNewTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: MarkRow row }) _viewModel.OpenMarkInNewTab(row);
    }

    /// <summary>標記清單右鍵「以新欄開啟」：在目前這一頁多加一欄放這個標記，最多四欄，並自動切到自由對照。</summary>
    private void OnMarkRowNewColumnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: MarkRow row }) _viewModel.OpenMarkInNewColumn(row);
    }

    /// <summary>面板列右端的 ×：兩段式確認，第一次只變「確定？」，四秒內再按同一顆才移除。</summary>
    private void OnRemoveMarkClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement button || button.Tag is not MarkRow row) return;

        // 右鍵選單裡的「移除這個標記」本身就是刻意的兩步操作，不必再問一次。
        if (button is MenuItem)
        {
            _viewModel.RemoveMark(row);
            return;
        }

        if (ReferenceEquals(_pendingMarkDelete, button))
        {
            _markDeleteTimer?.Stop();
            _markDeleteTimer = null;
            _pendingMarkDelete = null;
            if (button is ContentControl confirmed) confirmed.Content = "×";

            _viewModel.RemoveMark(row);
            return;
        }

        // 換一顆按（或先前那顆逾時）就把上一顆的字還原。
        if (_pendingMarkDelete is ContentControl previous) previous.Content = "×";
        _markDeleteTimer?.Stop();

        _pendingMarkDelete = button;
        if (button is ContentControl pending) pending.Content = "確定？";

        _markDeleteTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _markDeleteTimer.Tick += (_, _) =>
        {
            _markDeleteTimer?.Stop();
            _markDeleteTimer = null;
            if (_pendingMarkDelete is ContentControl stale) stale.Content = "×";
            _pendingMarkDelete = null;
        };
        _markDeleteTimer.Start();
    }

    /// <summary>等第二下確認的標記刪除 ×；同一時間只會有一顆在等。</summary>
    private FrameworkElement? _pendingMarkDelete;

    private DispatcherTimer? _markDeleteTimer;

    /// <summary>「帶回指定欄」不只一欄時才有意義；自由對照與同章對照都可用，單欄時整項隱藏。</summary>
    private void OnMarkRowMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu) return;

        PopulateColumnMenu(menu);
        PopulateMarkMenu(menu, "rowMarkMenu", RowMarkMenu);
    }

    /// <summary>查詢結果右鍵：跟標記清單同一套「帶回指定欄」與分類選單。</summary>
    private void OnSearchHitMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu) return;

        PopulateColumnMenu(menu);
        PopulateMarkMenu(menu, "searchMarkMenu", SearchMarkMenu);
    }

    /// <summary>
    /// 兩個面板共用的「帶回指定欄」子選單：多於一欄就出現（自由對照與同章對照都可用）；
    /// 標題寫出各欄譯本，選了才知道會換成哪一版。四欄時順便把「以新欄開啟」收起來。
    /// </summary>
    private void PopulateColumnMenu(ContextMenu menu)
    {
        var submenu = menu.Items.OfType<MenuItem>()
            .FirstOrDefault(item => item.CommandParameter as string == "toColumn");
        if (submenu is null) return;

        var columns = _viewModel.ColumnCount;
        var visible = columns > 1 ? Visibility.Visible : Visibility.Collapsed;
        submenu.Visibility = visible;

        // 子選單收起來時，緊接在後面的分隔線也要一起收，不然會留下兩條線疊在一起。
        foreach (var separator in menu.Items.OfType<Separator>()
                     .Where(item => item.Tag as string == "columnDividerTail"))
            separator.Visibility = visible;

        // 「以新欄開啟」四欄時沒有位置，整項收起來；後面的分隔線照留，不會兩條疊在一起。
        foreach (var newColumn in menu.Items.OfType<MenuItem>().Where(item => item.Uid == "newColumnMenu"))
            newColumn.Visibility = columns < 4 ? Visibility.Visible : Visibility.Collapsed;

        var index = 0;
        foreach (var item in submenu.Items.OfType<MenuItem>())
        {
            if (index < _viewModel.Columns.Count)
                item.Header = $"第 {index + 1} 欄　{_viewModel.Columns[index].Version.Name}";

            item.Visibility = index++ < columns ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>查詢結果右鍵「帶回指定欄」：只把那一欄換到命中的章節。</summary>
    private void OnSearchHitToColumnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: SearchHitRow row } item) return;
        if (!int.TryParse(item.CommandParameter as string, out var column)) return;

        _viewModel.OpenHitIntoColumn(row.Hit, column);
    }

    /// <summary>標記清單右鍵「帶回指定欄」：選第 N 欄就只把那一欄換到這個標記的位置。</summary>
    private void OnMarkRowToColumnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: MarkRow row } item) return;
        if (!int.TryParse(item.CommandParameter as string, out var column)) return;

        _viewModel.OpenMarkIntoColumn(row, column);
    }

    /// <summary>自由對照某一欄右鍵「帶入標記到這一欄」：面板改成選標記後只換那一欄。</summary>
    private void OnPickMarkForColumnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: VerseColumn column })
            _viewModel.OpenMarkPanelForColumn(column.Index);
    }

    /// <summary>自由對照某一欄右鍵「查詢並帶入這一欄」：查完只換那一欄。</summary>
    private void OnPickQueryForColumnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: VerseColumn column }) return;

        _viewModel.OpenQueryPanelForColumn(column.Index);
        FocusReferenceBox();
    }

    /// <summary>
    /// 自由模式右鍵「用這一欄開新頁籤對照」：以這一欄的卷章開一頁對照，
    /// 整章照讀，換頁後捲到右鍵選單的那一節。
    /// </summary>
    private void OnCompareInNewTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: VerseColumn column } item) return;

        // 捲到右鍵的那一節；取不到時退回這一欄最上面那一節。
        var firstVerse = item.CommandParameter is VerseLine line && line.Verse > 0
            ? line.Verse
            : CaptureFreeAnchors() is { } anchors && anchors.TryGetValue(column.Index, out var anchorVerse)
                ? anchorVerse
                : 1;

        _viewModel.OpenCompareTabFromColumn(column.Index, firstVerse);
    }

    /// <summary>「取消這一欄」只清那一欄；「取消全部」清光（多版本並排時常只想去掉其中一版）。</summary>
    private void OnClearSelectionClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { CommandParameter: "clearColumn" } item)
        {
            var column = item.Tag switch
            {
                VerseCell cell => cell.Column,
                VerseColumn free => free.Index,
                _ => -1,
            };

            if (column >= 0) _viewModel.ClearSelection(column);
            return;
        }

        _viewModel.ClearSelection();
    }

    private void OnCopyChapterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;

        var column = item.Tag switch
        {
            VerseCell cell => cell.Column,
            VerseColumn free => free.Index,
            _ => -1,
        };

        CopyToClipboard(_viewModel.CopyChapter(column, withReference: true));
    }

    /// <summary>
    /// 剪貼簿被別的程序鎖住時（Windows 常見，尤其是同時開著聊天軟體）不要讓程式掛掉。
    /// 先重試幾次，真的拿不到就只是這次沒複製到，不要彈錯誤蓋住經文。
    /// </summary>
    private static void CopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(text, true);
                return;
            }
            catch (ExternalException)
            {
                Thread.Sleep(60);
            }
        }
    }
    /// <summary>閱讀區捲動時默默記住看到哪一節，換譯本時才有東西可以放回去。</summary>
    private void OnReadingScrollChanged(object sender, ScrollChangedEventArgs e) =>
        RememberCurrentScrollSoon();

    private bool _rememberPending;

    /// <summary>捲動事件很密，合併成一次（Background 優先權）再量位置。</summary>
    private void RememberCurrentScrollSoon()
    {
        if (_rememberPending) return;

        _rememberPending = true;
        Dispatcher.BeginInvoke(
            () =>
            {
                _rememberPending = false;

                if (_viewModel.IsFreeCompare) _freeAnchors = CaptureFreeAnchors();
                else _scrollAnchor = CaptureScrollAnchor();
            },
            DispatcherPriority.Background);
    }

    /// <summary>
    /// 視窗尺寸或最大化狀態改變後重排經文。WPF 在「最大化 → 還原」這條路徑上不會主動
    /// 讓虛擬化清單重新量測，多欄時行寬會停在最大化那時候的值；這裡明確把清單與每一欄
    /// 都無效化，等版面跑完再收工。
    /// </summary>
    private void RefreshReadingLayout() =>
        Dispatcher.BeginInvoke(
            () =>
            {
                VerseList.InvalidateMeasure();
                FreeColumns.InvalidateMeasure();

                for (var index = 0; index < FreeColumns.Items.Count; index++)
                {
                    if (FreeColumns.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement column)
                        column.InvalidateMeasure();
                }

                UpdateLayout();
            },
            DispatcherPriority.Background);

    /// <summary>
    /// 內容換了以後處理捲軸：換卷／換章才回到第一節；
    /// 換譯本、改字級、換欄數、換讀法（章節沒變）都把剛才看到的那一節放回同一個高度。
    /// 自由對照是每欄自己的捲軸，逐欄處理。
    /// 對照模式在同一輪 UI 操作裡就排好版、捲到定位，畫面只會呈現捲好的那一版；
    /// 以前是先把整個經文區透明化、等背景再捲，換章時反而整個畫面白一格。
    /// </summary>
    private void OnContentReset(object? sender, bool keepPosition)
    {
        // 截圖用：LIKEJ_BIBLES_COMPARE_FROM_COLUMN=2（1 起算）在自由模式載好之後，
        // 以第 2 欄的卷章開一個對照頁籤；LIKEJ_BIBLES_COMPARE_FROM_VERSE 可指定捲到第幾節。
        // （掛在 OnContentReset 有時機問題：內容還沒真的重置就不會觸發，改由建構子的截圖區塊排程。）

        var pending = _pendingVerse;
        _pendingVerse = 0;

        // 切頁籤：把那一頁記住的各欄節號優先套回去（換頁籤本來就會重讀整頁）。
        var tabVerses = _viewModel.PendingScrollVerses;
        _viewModel.PendingScrollVerses = null;

        if (_viewModel.IsFreeCompare)
        {
            var free = _freeAnchors;
            _freeAnchors = null;
            _scrollAnchor = null;

            // 換章時只有異動的那一欄會重建（Reload 會跳過其他欄），
            // 其他欄連捲軸都不必碰；異動欄由 StepColumnChapter 的 ColumnVerseLocate 帶到第 1 節。
            if (!keepPosition && pending == 0 && tabVerses is null) return;

            // 自由對照的捲軸是「每一欄自己的事」：只要記得到各欄的位置就逐欄還原，
            // 不要因為其中一欄換章就把四欄一起拉回第一節。
            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    UpdateLayout();   // 先排版，量到的位置才是新的

                    if (tabVerses is { Count: > 0 })
                    {
                        for (var column = 0; column < _viewModel.Columns.Count && column < tabVerses.Count; column++)
                            ScrollColumnToVerse(column, tabVerses[column]);
                    }
                    else if (pending > 0)
                    {
                        // 剛從對照切過來：各欄顯示的章可能不同，只有真的到那一節的欄會捲。
                        for (var column = 0; column < _viewModel.Columns.Count; column++)
                            ScrollColumnToVerse(column, pending);
                    }
                    else if (free is not null && keepPosition)
                        RestoreFreeAnchors(free);
                }),
                DispatcherPriority.Background);

            return;
        }

        var anchor = _scrollAnchor;
        _scrollAnchor = null;
        _freeAnchors = null;

        // 同步捲：清單已換成新物件，先排版量位置、在這一輪就捲好，畫面不會先畫出第 1 節再跳。
        UpdateLayout();

        if (tabVerses is { Count: > 0 } && tabVerses[0] > 0) ScrollToVerse(tabVerses[0]);
        else if (pending > 0) ScrollToVerse(pending);
        else if (keepPosition && anchor is { } kept) RestoreScrollAnchor(kept);
        else
        {
            ReadingScroller.ScrollToTop();
            ReadingScroller.ScrollToLeftEnd();
        }

    }

    /// <summary>換讀法時要對齊的那一節；由 SwitchMode 設定，OnContentReset 用完就清掉。</summary>
    private int _pendingVerse;

    private void OnPreviousRightChapterClick(object sender, RoutedEventArgs e) => _viewModel.StepColumnChapter(1, -1);

    private void OnNextRightChapterClick(object sender, RoutedEventArgs e) => _viewModel.StepColumnChapter(1, 1);

    // ── 頁籤 ─────────────────────────────────────────────────

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        // 剛拖完放開滑鼠時，Button 仍可能送來一個 Click；不要讓「搬位置」變成「切頁籤」。
        if (_suppressTabClick) return;
        if (sender is not FrameworkElement { Tag: ReadingTab tab }) return;

        // 先把目前這一頁看到哪一節記下來，切回來才會回到同一個位置。
        if (!ReferenceEquals(tab, _viewModel.ActiveTab) && _viewModel.ActiveTab is { } current)
            current.Verses = CaptureTabVerses();

        _viewModel.ActivateTab(tab);
    }

    /// <summary>把各欄最上面那一節收成清單（對照模式各欄同一段，只記一個）。</summary>
    private IReadOnlyList<int> CaptureTabVerses()
    {
        if (_viewModel.IsFreeCompare)
        {
            var verses = new int[Math.Max(1, _viewModel.Columns.Count)];
            if (CaptureFreeAnchors() is { } anchors)
                foreach (var (column, verse) in anchors)
                    if (column >= 0 && column < verses.Length) verses[column] = verse;

            return verses;
        }

        return [CaptureScrollAnchor()?.Verse ?? 0];
    }

    /// <summary>開程式時把目前這頁記住的節號捲回來；平常切頁籤由 OnContentReset 處理。</summary>
    private void RestorePendingScroll()
    {
        if (_viewModel.PendingScrollVerses is not { Count: > 0 } verses) return;
        _viewModel.PendingScrollVerses = null;

        if (_viewModel.IsFreeCompare)
        {
            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    UpdateLayout();
                    for (var column = 0; column < _viewModel.Columns.Count && column < verses.Count; column++)
                        ScrollColumnToVerse(column, verses[column]);
                }),
                DispatcherPriority.Background);
            return;
        }

        UpdateLayout();
        if (verses[0] > 0) ScrollToVerse(verses[0]);
    }

    // ── 頁籤拖曳換位 ─────────────────────────────────────────

    private Point _tabDragStart;
    private ReadingTab? _tabDragCandidate;
    private bool _tabDragArmed;
    private bool _suppressTabClick;

    /// <summary>在頁籤上按下：先記住起點，等移動超過門檻才真的開始拖，避免點擊被吃掉。</summary>
    private void OnTabDragStart(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (IsTabCloseButton(e.OriginalSource as DependencyObject)) return;

        _tabDragCandidate = (sender as FrameworkElement)?.DataContext as ReadingTab;
        _tabDragStart = e.GetPosition(this);
        _tabDragArmed = _tabDragCandidate is not null;
    }

    private void OnTabDragMove(object sender, MouseEventArgs e)
    {
        if (!_tabDragArmed) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _tabDragArmed = false;
            _tabDragCandidate = null;
            return;
        }

        var point = e.GetPosition(this);
        if (Math.Abs(point.X - _tabDragStart.X) < 6 && Math.Abs(point.Y - _tabDragStart.Y) < 6) return;

        _tabDragArmed = false;
        var tab = _tabDragCandidate;
        _tabDragCandidate = null;
        if (tab is null) return;

        _suppressTabClick = true;
        tab.IsDragging = true;
        try
        {
            DragDrop.DoDragDrop(
                (DependencyObject)sender,
                new DataObject(typeof(ReadingTab), tab),
                DragDropEffects.Move);
        }
        finally
        {
            tab.IsDragging = false;
            HideTabDropIndicator();

            // Click 與 DragDrop 的收尾順序不一定；留一小段時間擋掉誤觸的切換。
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                _suppressTabClick = false;
            };
            timer.Start();
        }
    }

    private void OnTabDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(ReadingTab))) return;

        e.Effects = DragDropEffects.Move;
        e.Handled = true;

        var index = GetTabInsertIndex(e.GetPosition(TabsHost));
        ShowTabDropIndicator(index);
        AutoScrollTabs(e.GetPosition(TabsScroller));
    }

    private void OnTabDragLeave(object sender, DragEventArgs e) => HideTabDropIndicator();

    private void OnTabDrop(object sender, DragEventArgs e)
    {
        HideTabDropIndicator();
        if (e.Data.GetData(typeof(ReadingTab)) is not ReadingTab tab) return;

        e.Effects = DragDropEffects.Move;
        e.Handled = true;

        var index = GetTabInsertIndex(e.GetPosition(TabsHost));
        _viewModel.MoveTab(tab, index);
    }

    /// <summary>把游標 x 換成插入位置（0…頁籤數）：落在某一頁左半邊就插在它前面。</summary>
    private int GetTabInsertIndex(Point point)
    {
        for (var index = 0; index < TabsHost.Items.Count; index++)
        {
            var bounds = TabBounds(index);
            if (bounds.IsEmpty) continue;
            if (point.X < bounds.Left + bounds.Width / 2) return index;
        }

        return TabsHost.Items.Count;
    }

    private Rect TabBounds(int index)
    {
        if (TabsHost.ItemContainerGenerator.ContainerFromIndex(index) is not FrameworkElement container) return Rect.Empty;

        try
        {
            return container.TransformToAncestor(TabsHost)
                .TransformBounds(new Rect(container.RenderSize));
        }
        catch (InvalidOperationException)
        {
            return Rect.Empty;
        }
    }

    private void ShowTabDropIndicator(int index)
    {
        var count = TabsHost.Items.Count;
        double x;

        if (count == 0)
        {
            x = 0;
        }
        else if (index >= count)
        {
            var last = TabBounds(count - 1);
            x = last.IsEmpty ? 0 : last.Right;
        }
        else
        {
            var target = TabBounds(index);
            x = target.IsEmpty ? 0 : target.Left;
        }

        TabDropIndicator.Margin = new Thickness(Math.Max(0, x - 1), 0, 0, 0);
        TabDropIndicator.Visibility = Visibility.Visible;
    }

    private void HideTabDropIndicator() => TabDropIndicator.Visibility = Visibility.Collapsed;

    /// <summary>拖到頁籤列左右邊緣時自動捲動，頁籤很多時才搬得到遠方。</summary>
    private void AutoScrollTabs(Point point)
    {
        const double edge = 28;
        const double step = 18;

        if (point.X < edge)
        {
            TabsScroller.ScrollToHorizontalOffset(Math.Max(0, TabsScroller.HorizontalOffset - step));
        }
        else if (point.X > TabsScroller.ActualWidth - edge)
        {
            TabsScroller.ScrollToHorizontalOffset(
                Math.Min(TabsScroller.ScrollableWidth, TabsScroller.HorizontalOffset + step));
        }
    }

    private static bool IsTabCloseButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Button button && AutomationProperties.GetAutomationId(button) == "TabClose") return true;
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }

        return false;
    }

    /// <summary>頁籤的 ×：兩段式確認，第一次只變「確定？」，四秒內再按同一顆才關閉。</summary>
    private void OnCloseTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement button || button.Tag is not ReadingTab tab) return;

        if (ReferenceEquals(_pendingTabClose, button))
        {
            _tabCloseTimer?.Stop();
            _tabCloseTimer = null;
            _pendingTabClose = null;
            if (button is ContentControl confirmed) confirmed.Content = "×";

            _viewModel.CloseTab(tab);
            return;
        }

        // 換一顆按（或先前那顆逾時）就把上一顆的字還原。
        if (_pendingTabClose is ContentControl previous) previous.Content = "×";
        _tabCloseTimer?.Stop();

        _pendingTabClose = button;
        if (button is ContentControl pending) pending.Content = "確定？";

        _tabCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _tabCloseTimer.Tick += (_, _) =>
        {
            _tabCloseTimer?.Stop();
            _tabCloseTimer = null;
            if (_pendingTabClose is ContentControl stale) stale.Content = "×";
            _pendingTabClose = null;
        };
        _tabCloseTimer.Start();
    }

    /// <summary>等第二下確認的頁籤關閉 ×；同一時間只會有一顆在等。</summary>
    private FrameworkElement? _pendingTabClose;

    private DispatcherTimer? _tabCloseTimer;

    private void OnAddTabClick(object sender, RoutedEventArgs e) => _viewModel.AddTab();

    // ── 顯示模式 ─────────────────────────────────────────────

    // ── 顯示模式：讀法（對照／自由）與欄數（1–4）分開 ────────

    /// <summary>
    /// 切到「對照」：各欄讀同一章，停在第 1 欄目前最上面那一節；不要四欄一起跳回第 1 節。
    /// </summary>
    private void OnCompareModeClick(object sender, RoutedEventArgs e) => SwitchMode(ReadingMode.Compare);

    private void OnFreeModeClick(object sender, RoutedEventArgs e) => SwitchMode(ReadingMode.Free);

    /// <summary>
    /// 換讀法只換排版，不動「讀到哪一節」：先記下第 1 欄最上面那一節，交給 OnContentReset 對齊；
    /// 中間不要先跳回第 1 節再捲回來，那樣會閃一下。
    /// </summary>
    private void SwitchMode(ReadingMode mode)
    {
        // 查詢或標記蓋著閱讀區時，切讀法就是「回去讀經文」：順手把面板收掉。
        CloseReadingOverlays();
        if (_viewModel.Mode == mode) return;

        _pendingVerse = TopVerseOfFirstColumn();
        _viewModel.Mode = mode;
    }

    /// <summary>切讀法／欄數前先收起查詢與標記面板，按了就回到經文。</summary>
    private void CloseReadingOverlays()
    {
        _viewModel.CloseSearch();
        _viewModel.CloseMarkPanel();
    }

    /// <summary>目前第 1 欄最上面那一節：自由模式看第 1 欄自己的捲軸，對照模式看共用的清單。</summary>
    private int TopVerseOfFirstColumn()
    {
        if (_viewModel.IsFreeCompare)
            return CaptureFreeAnchors() is { } anchors && anchors.TryGetValue(0, out var anchorVerse) ? anchorVerse : 0;

        return CaptureScrollAnchor()?.Verse ?? 0;
    }

    // 切換欄數只是換個看經文的方式，章節沒變，所以要保持閱讀位置（見 ChangeColumnCount）。
    private void OnSingleModeClick(object sender, RoutedEventArgs e) => ChangeColumnCount(1);

    private void OnTwoModeClick(object sender, RoutedEventArgs e) => ChangeColumnCount(2);

    private void OnTripleModeClick(object sender, RoutedEventArgs e) => ChangeColumnCount(3);

    private void OnQuadModeClick(object sender, RoutedEventArgs e) => ChangeColumnCount(4);

    // ── 切換欄數時保持閱讀位置 ───────────────────────────────

    /// <summary>重排前記住「畫面上緣那一節」：節號＋它在清單裡的第幾列（虛擬化後捲軸單位是列）。</summary>
    private (int Verse, int Index)? _scrollAnchor;

    /// <summary>經文清單自己的捲軸（在 ItemsControl 模板裡）；標頭在它外面，所以不會被捲走。</summary>
    private ScrollViewer? _readingScroller;

    private ScrollViewer ReadingScroller =>
        _readingScroller ??= VerseList.Template.FindName("PART_Scroller", VerseList) as ScrollViewer
            ?? throw new InvalidOperationException("閱讀區的捲軸還沒建立。");

    /// <summary>自由對照是每欄一條自己的捲軸，所以逐欄記「最上面那一節」。</summary>
    private Dictionary<int, int>? _freeAnchors;

    private void ChangeColumnCount(int count)
    {
        // 同一個理由：從查詢或標記面板按欄數，先回到經文再談排版。
        CloseReadingOverlays();
        if (_viewModel.ColumnCount == count) return;

        RememberScroll();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        _viewModel.ColumnCount = count;

        // 等版面真的排完再記時間：只量 Reload 會低估，四欄是四倍的 RichTextBox 要建、要排。
        Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Background,
            new Action(() =>
            {
                watch.Stop();
                if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_TIMING") == "1")
                {
                    var panel = Descendants(VerseList).OfType<System.Windows.Controls.VirtualizingStackPanel>().FirstOrDefault();
                    System.IO.File.AppendAllText(
                        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "likej-timing.log"),
                        $"ChangeColumnCount {_viewModel.ColumnCount} {watch.Elapsed.TotalMilliseconds:F1} ms 實體化 {panel?.Children.Count}/{VerseList.Items.Count}{Environment.NewLine}");
                }
            }));
    }

    /// <summary>重排前先記下目前看到哪一節；沒有捲軸（索引、搜尋蓋著）時就當作不用記。</summary>
    private void RememberScroll()
    {
        if (_viewModel.IsFreeCompare)
        {
            _freeAnchors = CaptureFreeAnchors();
            return;
        }

        _scrollAnchor = CaptureScrollAnchor();
    }

    /// <summary>同章對照／單欄：找出視窗上緣以下第一列（含被切掉一半的那一列）。</summary>
    private (int Verse, int Index)? CaptureScrollAnchor()
    {
        var first = (int)Math.Floor(ReadingScroller.VerticalOffset);
        if (first < 0 || first >= VerseList.Items.Count) return null;
        if (VerseList.Items[first] is not VerseRowView row) return null;

        var verse = row.Cells.Select(cell => StartOf(cell.Label)).FirstOrDefault(number => number > 0);
        return verse > 0 ? (verse, first) : null;
    }

    /// <summary>把剛才那一列放回最上面；找不到（換章了）就回到第一節。</summary>
    private void RestoreScrollAnchor((int Verse, int Index) anchor)
    {
        var index = anchor.Index;
        if (index >= 0 && index < VerseList.Items.Count &&
            VerseList.Items[index] is VerseRowView row &&
            row.Cells.Any(cell => StartsAt(cell.Label, anchor.Verse)))
        {
            ReadingScroller.ScrollToVerticalOffset(index);
            return;
        }

        for (var candidate = 0; candidate < VerseList.Items.Count; candidate++)
        {
            if (VerseList.Items[candidate] is not VerseRowView other) continue;
            if (!other.Cells.Any(cell => StartsAt(cell.Label, anchor.Verse))) continue;

            ReadingScroller.ScrollToVerticalOffset(candidate);
            return;
        }

        ReadingScroller.ScrollToTop();
        ReadingScroller.ScrollToLeftEnd();
    }

    /// <summary>自由對照目前每一欄的捲軸，依欄序排列。</summary>
    private List<ScrollViewer> FreeScrollers()
    {
        var scrollers = new List<ScrollViewer>();
        for (var index = 0; index < FreeColumns.Items.Count; index++)
        {
            if (FreeColumns.ItemContainerGenerator.ContainerFromIndex(index) is not DependencyObject container) continue;
            if (Descendants(container).OfType<ScrollViewer>().FirstOrDefault() is { } scroller) scrollers.Add(scroller);
        }

        return scrollers;
    }

    /// <summary>
    /// 自由對照每欄目前最上面那一節（含被切掉一半的那一節）。只記節號、不記像素：
    /// 換欄數時欄寬會變、文字換行跟著變，同一個像素高度已經不是同一節了。
    /// </summary>
    private Dictionary<int, int>? CaptureFreeAnchors()
    {
        var anchors = new Dictionary<int, int>();
        var scrollers = FreeScrollers();

        for (var index = 0; index < scrollers.Count; index++)
        {
            var scroller = scrollers[index];
            if (scroller.Content is not DependencyObject content) continue;

            SelectableVerse? first = null;
            var top = 0.0;
            foreach (var verse in Descendants(content).OfType<SelectableVerse>())
            {
                var y = verse.TransformToAncestor(scroller).Transform(new Point(0, 0)).Y;
                if (y + verse.ActualHeight <= 2) continue;   // 已經完全捲過去了
                if (first is not null && y >= top) continue;

                first = verse;
                top = y;
            }

            if (first?.DataContext is VerseLine line && StartOf(line.Label) is var number && number > 0)
                anchors[index] = number;
        }

        return anchors.Count > 0 ? anchors : null;
    }

    /// <summary>
    /// 逐欄還原：把剛才最上面那一節貼回上緣，不看像素——欄寬一變，文字換行就不同了，
    /// 沿用舊的偏移量會讓最上面的節偏掉。某一欄的那一節不見了（換章）就讓那一欄回到最上面。
    /// </summary>
    private void RestoreFreeAnchors(Dictionary<int, int>? anchors)
    {
        var scrollers = FreeScrollers();

        for (var index = 0; index < scrollers.Count; index++)
        {
            var scroller = scrollers[index];
            if (anchors is null || !anchors.TryGetValue(index, out var verse)) continue;

            if (scroller.Content is not ItemsControl list)
            {
                scroller.ScrollToTop();
                continue;
            }

            var placed = false;
            for (var item = 0; item < list.Items.Count; item++)
            {
                if (list.Items[item] is not VerseLine line || !StartsAt(line.Label, verse)) continue;

                if (list.ItemContainerGenerator.ContainerFromIndex(item) is FrameworkElement container)
                {
                    var top = container.TransformToAncestor(scroller).Transform(new Point(0, 0)).Y;
                    scroller.ScrollToVerticalOffset(scroller.VerticalOffset + top);
                    placed = true;
                }

                break;
            }

            if (!placed) scroller.ScrollToTop();
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;

            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    /// <summary>節號可能是「5」或「5–15」，取出前面的起始節號。</summary>
    private static int StartOf(string label)
    {
        var length = 0;
        while (length < label.Length && char.IsAsciiDigit(label[length])) length++;
        return length > 0 && int.TryParse(label[..length], out var number) ? number : 0;
    }

    // ── 字級、字型、粗體 ─────────────────────────────────────

    private void OnFontSmallerClick(object sender, RoutedEventArgs e) => _viewModel.DecreaseFont();

    private void OnFontLargerClick(object sender, RoutedEventArgs e) => _viewModel.IncreaseFont();

    private void OnBoldClick(object sender, RoutedEventArgs e) => _viewModel.IsBold = !_viewModel.IsBold;

    /// <summary>Esc 先關曆法與搜尋結果，再關索引；其他按鍵照常。</summary>
    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        // Ctrl+C：有整節選取、而且焦點不在經文（RichTextBox 自己會複製選取的字）時，複製整段。
        if (e.Key == Key.C
            && (Keyboard.Modifiers & ModifierKeys.Control) != 0
            && _viewModel.HasSelection
            && Keyboard.FocusedElement is not RichTextBox)
        {
            CopyToClipboard(_viewModel.CopySelection(withReference: true));
            e.Handled = true;
            return;
        }

        // 空白鍵：播放／暫停。焦點在輸入框、經文或按鈕上時交給控制項自己處理。
        if (e.Key == Key.Space
            && Keyboard.FocusedElement is not (TextBoxBase or RichTextBox or ComboBox or ButtonBase)
            && !_viewModel.IsSearchOpen
            && !_viewModel.IsIndexOpen
            && !_viewModel.IsCalendarOpen
            && !_viewModel.IsPersonLookupOpen
            && !_viewModel.IsMarkPanelOpen)
        {
            _viewModel.ReadAloud.TogglePlay(0, _viewModel.SpeechStartVerse(0));
            e.Handled = true;
            return;
        }

        if (e.Key != Key.Escape) return;

        // 刪除確認在最上層：Esc 先取消它，底下的表單與面板不動。
        if (_viewModel.IsDeleteConfirmOpen)
        {
            _viewModel.CancelDelete();
            e.Handled = true;
            return;
        }

        // Esc 的順序：先關自訂表單、人物卡、事件卡、節期卡，再取消整節選取，再關人物清單、曆法、搜尋、索引。
        if (_viewModel.IsPersonLifeFormOpen)
        {
            _viewModel.CancelPersonLife();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsSacredEventFormOpen)
        {
            _viewModel.CancelSacredEvent();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsWorldEventFormOpen)
        {
            _viewModel.CancelWorldEvent();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsCustomPersonEventFormOpen)
        {
            _viewModel.CancelCustomPersonEvent();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsCustomPersonFormOpen)
        {
            _viewModel.CancelCustomPerson();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsCustomEventFormOpen)
        {
            _viewModel.CancelCustomEvent();
            e.Handled = true;
            return;
        }

        if (PersonLayer.Visibility == Visibility.Visible)
        {
            HidePersonCard();
            e.Handled = true;
            return;
        }

        if (EventLayer.Visibility == Visibility.Visible)
        {
            HideEventCard();
            e.Handled = true;
            return;
        }

        if (FeastLayer.Visibility == Visibility.Visible)
        {
            HideFeastCard();
            e.Handled = true;
            return;
        }

        if (_viewModel.HasSelection)
        {
            _viewModel.ClearSelection();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsPersonChartOpen || _viewModel.IsPersonEventsOpen
            || _viewModel.IsPersonHistoryOpen || _viewModel.IsPersonCustomOpen)
        {
            _viewModel.ClosePersonChart();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsPersonLookupOpen)
        {
            ClosePersonWindow();
            _viewModel.ClosePersonLookup();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsCalendarOpen)
        {
            _viewModel.CloseCalendar();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsSearchOpen)
        {
            _viewModel.CloseSearch();
            e.Handled = true;
            return;
        }

        if (_viewModel.IsMarkPanelOpen)
        {
            _viewModel.CloseMarkPanel();
            e.Handled = true;
            return;
        }

        if (!_viewModel.IsIndexOpen) return;

        _viewModel.CloseIndex();
        e.Handled = true;
    }

    // ── 記住最後的狀態與位置 ─────────────────────────────────

    /// <summary>還原上次的視窗大小與位置；超出目前桌面（換螢幕、拔外接）就回到預設。</summary>
    private void ApplyGeometry(AppSettings saved)
    {
        var desktop = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        if (saved.Width is { } width && saved.Height is { } height && width >= MinWidth && height >= MinHeight)
        {
            Width = Math.Min(width, desktop.Width);
            Height = Math.Min(height, desktop.Height);
        }

        if (saved.Left is not { } left || saved.Top is not { } top) return;

        // 只看左上角一小塊是否還在桌面上，避免視窗跑到不存在的螢幕。
        if (!desktop.Contains(left + 80, top + 20)) return;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = left;
        Top = top;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isScreenshot) SaveSettings();
        _viewModel.ReadAloud.Dispose();
        base.OnClosing(e);
    }

    private void SaveSettings()
    {
        // 關程式前也要把目前這頁看到哪一節收進設定，下次開起來才回到同一個位置。
        if (_viewModel.ActiveTab is { } active) active.Verses = CaptureTabVerses();

        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, ActualWidth, ActualHeight)
            : RestoreBounds;

        SettingsFile.Save(_viewModel.ToSettings() with
        {
            Width = double.IsNaN(bounds.Width) ? null : bounds.Width,
            Height = double.IsNaN(bounds.Height) ? null : bounds.Height,
            Left = double.IsNaN(bounds.Left) ? null : bounds.Left,
            Top = double.IsNaN(bounds.Top) ? null : bounds.Top,
            Maximized = WindowState == WindowState.Maximized,
            PersonWindowWidth = _personWindowWidth,
            PersonWindowHeight = _personWindowHeight,
            PersonWindowLeft = _personWindowLeft,
            PersonWindowTop = _personWindowTop,
        }, Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SETTINGS"));
    }
}
