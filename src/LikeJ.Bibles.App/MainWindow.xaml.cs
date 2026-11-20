using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LikeJ.Bibles.App.Controls;
using LikeJ.Bibles.App.ViewModels;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    /// <summary>截圖模式只負責拍圖，不覆寫使用者真正的設定檔。</summary>
    private readonly bool _isScreenshot;

    public MainWindow()
    {
        InitializeComponent();

        _isScreenshot = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SCREENSHOT"));

        // 上次關閉時的視窗大小與位置；截圖、驗收仍可用環境變數覆寫。
        var saved = SettingsFile.Load(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SETTINGS"));
        ApplyGeometry(saved);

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

        // 自由對照每一欄都有自己的捲軸；任何一欄在捲動都順手記住位置。
        FreeColumns.AddHandler(
            ScrollViewer.ScrollChangedEvent,
            new ScrollChangedEventHandler((_, _) => RememberCurrentScrollSoon()));

        // 經文清單的捲軸在 ItemsControl 模板裡（虛擬化需要它直接包著 VirtualizingStackPanel），
        // 所以等版面建立好再掛 ScrollChanged：管「▼ 還有下文」與記住位置。
        // 視窗大小或最大化狀態改變時，經文（尤其是多欄）要重新依新寬度排版；
        // 只靠 WPF 自己的無效化在「最大化 → 還原」這條路徑上會漏掉，行寬會停在舊值。
        SizeChanged += (_, _) => RefreshReadingLayout();
        StateChanged += (_, _) => RefreshReadingLayout();

        Loaded += (_, _) => ReadingScroller.ScrollChanged += OnReadingScrollChanged;

        if (saved.Maximized == true) WindowState = WindowState.Maximized;

        // 設計審核截圖用：LIKEJ_BIBLES_INDEX=books|chapters 讓視窗一開就停在索引頁。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_INDEX") is { Length: > 0 } indexMode)
            _viewModel.OpenIndex(string.Equals(indexMode, "chapters", StringComparison.OrdinalIgnoreCase));

        // 設計審核截圖用：LIKEJ_BIBLES_MARK_PANEL=1 開標記面板；
        // LIKEJ_BIBLES_HIDE_LEVELS=3,5 只顯示其餘層級（預設全不勾＝全顯示，所以要把餘的勾起來）。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_MARK_PANEL") == "1")
            _viewModel.OpenMarkPanel();

        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_HIDE_LEVELS") is { Length: > 0 } hiddenLevels)
        {
            var hidden = hiddenLevels
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(part => int.TryParse(part, out var value) ? value : 0)
                .ToHashSet();

            for (var level = 1; level <= 5; level++)
                _viewModel.SetMarkLevelVisible(level - 1, !hidden.Contains(level));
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

    /// <summary>結果列右鍵「標記」：直接把那一節標成 1–5 級（0＝取消），不必先跳過去。</summary>
    private void OnSearchHitMarkLevelClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;
        if (!int.TryParse(item.CommandParameter as string, out var level)) return;
        if (item.DataContext is SearchHitRow row) _viewModel.SetMarkAt(row.Hit, level);
    }

    /// <summary>捲到剛跳過去的那一節；版面排完才量得到位置，所以延後一個 dispatcher 週期。</summary>
    private void OnVerseLocate(object? sender, int verse) =>
        Dispatcher.BeginInvoke(() => ScrollToVerse(verse), DispatcherPriority.Background);

    /// <summary>自由對照帶入某一欄後只看那一欄：捲到那一節，其他欄留在原位。</summary>
    private void OnColumnVerseLocate(object? sender, (int Column, int Verse) target) =>
        Dispatcher.BeginInvoke(() => ScrollColumnToVerse(target.Column, target.Verse), DispatcherPriority.Background);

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
        var label = (sender as FrameworkElement)?.Tag is VerseCell cell ? cell.Label : null;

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
                case "verse" when label is { Length: > 0 }:
                    item.Header = $"複製第 {label} 節（經文）";
                    break;
                case "verseRef" when label is { Length: > 0 }:
                    item.Header = $"複製第 {label} 節（含章節）";
                    break;
            }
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

    // ── 經文標記（五層級） ──

    /// <summary>右鍵「標記 → 層級 N／取消標記」：層級 0 就是取消。</summary>
    private void OnMarkLevelClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;
        if (!int.TryParse(item.CommandParameter as string, out var level)) return;

        // 子選單的項目繼承上一層的 DataContext：對照模式是 VerseCell、自由對照是 VerseLine，
        // 兩者都帶 Column，所以不必再從 Tag 找那一欄。
        switch (item.DataContext)
        {
            case VerseCell cell:
                _viewModel.SetMarkAt(cell.Column, cell.Label, level);
                break;
            case VerseLine line:
                _viewModel.SetMarkAt(line.Column, line.Label, level);
                break;
        }
    }

    private void OnChapterMarkLevelClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;
        if (!int.TryParse(item.CommandParameter as string, out var level)) return;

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

    /// <summary>標記清單的右鍵「層級 N」：直接改層級，不必先跳過去再從經文重標。</summary>
    private void OnMarkRowLevelClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;
        if (!int.TryParse(item.CommandParameter as string, out var level)) return;
        if (item.Tag is not MarkRow row) return;

        _viewModel.SetMarkLevel(row, level);
    }

    /// <summary>「帶回指定欄」只在自由對照、而且不只一欄時才有意義；其餘情況整項隱藏。</summary>
    private void OnMarkRowMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu menu) PopulateColumnMenu(menu);
    }

    /// <summary>查詢結果右鍵：跟標記清單同一套「帶回指定欄」。</summary>
    private void OnSearchHitMenuOpened(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu menu) PopulateColumnMenu(menu);
    }

    /// <summary>
    /// 兩個面板共用的「帶回指定欄」子選單：只在自由對照、多於一欄時出現；
    /// 標題寫出各欄譯本，選了才知道會換成哪一版。
    /// </summary>
    private void PopulateColumnMenu(ContextMenu menu)
    {
        var submenu = menu.Items.OfType<MenuItem>()
            .FirstOrDefault(item => item.CommandParameter as string == "toColumn");
        if (submenu is null) return;

        var columns = _viewModel.ColumnCount;
        var visible = _viewModel.IsFreeCompare && columns > 1 ? Visibility.Visible : Visibility.Collapsed;
        submenu.Visibility = visible;

        // 子選單收起來時，緊接在後面的分隔線也要一起收，不然會留下兩條線疊在一起。
        foreach (var separator in menu.Items.OfType<Separator>()
                     .Where(item => item.Tag as string == "columnDividerTail"))
            separator.Visibility = visible;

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
    /// <summary>閱讀區下面還有內容時，狀態列右端提示可以往下捲；到底就收起來。</summary>
    private void OnReadingScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        var more = e.ExtentHeight > e.ViewportHeight + 0.5
                   && e.VerticalOffset + e.ViewportHeight < e.ExtentHeight - 0.5;
        ScrollHint.Visibility = more ? Visibility.Visible : Visibility.Collapsed;

        // 平常就默默記住看到哪一節，換譯本時才有東西可以放回去。
        RememberCurrentScrollSoon();
    }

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
    /// </summary>
    private void OnContentReset(object? sender, bool keepPosition)
    {
        // 清單是全新的、一開始停在最上面；先遮住經文區，等下面捲到正確位置再放出來。
        // 不然「切到對照」會先畫出第 1 節、再跳到第 7 節——那一格閃動就是這樣來的。
        ReadingScroller.Opacity = 0;
        FreeColumns.Opacity = 0;

        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                try
                {
                    UpdateLayout();   // 先排版，量到的位置才是新的

                    // 切讀法時兩種捲軸的記憶不能互換（一邊是共用清單、一邊是每欄各一個），
                    // 由 _pendingVerse 指定要對齊那一節，才不會先跳回第 1 節再捲回來。
                    var pending = _pendingVerse;
                    _pendingVerse = 0;

                    if (_viewModel.IsFreeCompare)
                    {
                        var free = _freeAnchors;
                        _freeAnchors = null;
                        _scrollAnchor = null;

                        // 自由對照的捲軸是「每一欄自己的事」：只要記得到各欄的位置就逐欄還原，
                        // 不要因為其中一欄換章就把四欄一起拉回第一節。
                        if (free is not null) RestoreFreeAnchors(free);
                        else if (pending > 0)
                        {
                            // 剛從對照切過來：各欄顯示的章可能不同，只有真的到那一節的欄會捲。
                            for (var column = 0; column < _viewModel.Columns.Count; column++)
                                ScrollColumnToVerse(column, pending);
                        }
                        else
                            foreach (var scroller in FreeScrollers())
                                scroller.ScrollToTop();

                        ScrollHint.Visibility = Visibility.Collapsed;   // 每欄都有捲軸，不需要提示
                        return;
                    }

                    var anchor = _scrollAnchor;
                    _scrollAnchor = null;
                    _freeAnchors = null;

                    if (pending > 0) ScrollToVerse(pending);
                    else if (keepPosition && anchor is { } kept) RestoreScrollAnchor(kept);
                    else
                    {
                        ReadingScroller.ScrollToTop();
                        ReadingScroller.ScrollToLeftEnd();
                    }
                }
                finally
                {
                    // 同一次 dispatcher 呼叫裡恢復，畫面只會畫出捲好的那一版。
                    ReadingScroller.Opacity = 1;
                    FreeColumns.Opacity = 1;
                }
            }),
            DispatcherPriority.Background);
    }

    /// <summary>換讀法時要對齊的那一節；由 SwitchMode 設定，OnContentReset 用完就清掉。</summary>
    private int _pendingVerse;

    private void OnPreviousRightChapterClick(object sender, RoutedEventArgs e) => _viewModel.StepColumnChapter(1, -1);

    private void OnNextRightChapterClick(object sender, RoutedEventArgs e) => _viewModel.StepColumnChapter(1, 1);

    // ── 頁籤 ─────────────────────────────────────────────────

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ReadingTab tab }) _viewModel.ActivateTab(tab);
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
        if (_viewModel.Mode == mode) return;

        _pendingVerse = TopVerseOfFirstColumn();
        _viewModel.Mode = mode;
    }

    /// <summary>目前第 1 欄最上面那一節：自由模式看第 1 欄自己的捲軸，對照模式看共用的清單。</summary>
    private int TopVerseOfFirstColumn()
    {
        if (_viewModel.IsFreeCompare)
            return CaptureFreeAnchors() is { } anchors && anchors.TryGetValue(0, out var anchor) ? anchor.Verse : 0;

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

    /// <summary>自由對照是每欄一條自己的捲軸，所以逐欄記位置。</summary>
    private Dictionary<int, (int Verse, double Offset)>? _freeAnchors;

    private void ChangeColumnCount(int count)
    {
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

    private Dictionary<int, (int Verse, double Offset)>? CaptureFreeAnchors()
    {
        var anchors = new Dictionary<int, (int Verse, double Offset)>();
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
                anchors[index] = (number, top);
        }

        return anchors.Count > 0 ? anchors : null;
    }

    /// <summary>逐欄還原；某一欄的那一節不見了（換章）就讓那一欄回到最上面，其他欄不動。</summary>
    private void RestoreFreeAnchors(Dictionary<int, (int Verse, double Offset)>? anchors)
    {
        var scrollers = FreeScrollers();

        for (var index = 0; index < scrollers.Count; index++)
        {
            var scroller = scrollers[index];
            if (anchors is null || !anchors.TryGetValue(index, out var anchor)) continue;

            if (scroller.Content is not ItemsControl list)
            {
                scroller.ScrollToTop();
                continue;
            }

            var placed = false;
            for (var item = 0; item < list.Items.Count; item++)
            {
                if (list.Items[item] is not VerseLine line || !StartsAt(line.Label, anchor.Verse)) continue;

                if (list.ItemContainerGenerator.ContainerFromIndex(item) is FrameworkElement container)
                {
                    var top = container.TransformToAncestor(scroller).Transform(new Point(0, 0)).Y;
                    scroller.ScrollToVerticalOffset(scroller.VerticalOffset + top - anchor.Offset);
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

    /// <summary>Esc 先關搜尋結果，再關索引；其他按鍵照常。</summary>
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

        if (e.Key != Key.Escape) return;

        // Esc 的順序：先取消整節選取，再關搜尋、再關索引。
        if (_viewModel.HasSelection)
        {
            _viewModel.ClearSelection();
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
        base.OnClosing(e);
    }

    private void SaveSettings()
    {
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
        }, Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SETTINGS"));
    }
}
