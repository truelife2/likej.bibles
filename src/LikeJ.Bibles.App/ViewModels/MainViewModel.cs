using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using LikeJ.Bibles.Core;
using LikeJ.Bibles.App.Speech;

namespace LikeJ.Bibles.App.ViewModels;

/// <summary>書卷索引的書名項目；IsCurrent 讓目前讀的那卷在清單裡被標出。</summary>
public sealed record BookEntry(BibleBook Book, bool IsCurrent)
{
    public string Name => Book.Name;
}

/// <summary>書卷索引的章號項目；MarkLevel 是這一章的章標記層級（0 表示沒有）。</summary>
public sealed record ChapterEntry(int Number, bool IsCurrent, int MarkLevel = 0)
{
    public string Label => Number.ToString();
}

/// <summary>自由對照時單一欄的一節；左右兩欄共用同一種列，模板只要一個。</summary>
/// <summary>
/// 自由對照某一欄的一節：節號＋經文。選取狀態直接掛在這裡，
/// 因為這一欄的每一行都是獨立物件，不像對照模式共用同一個列。
/// </summary>
public sealed class VerseLine : INotifyPropertyChanged
{
    private bool _isSelected;
    private bool _isReadAloud;
    private int _markLevel;
    private IReadOnlyList<VerseSpan> _highlights = [];

    public VerseLine(int column, string label, string text)
    {
        Column = column;
        Label = label;
        Text = text;

        var digits = 0;
        while (digits < label.Length && char.IsDigit(label[digits])) digits++;
        Verse = digits > 0 && int.TryParse(label[..digits], out var number) ? number : 0;
    }

    public int Column { get; }

    public string Label { get; }

    public string Text { get; }

    /// <summary>節號（範圍節取前面那個數字），用來判斷選取與捲動位置。</summary>
    public int Verse { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;

            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    /// <summary>朗讀目前念到的這一節（只標第一欄），畫面上是淡暖底。</summary>
    public bool IsReadAloud
    {
        get => _isReadAloud;
        set
        {
            if (_isReadAloud == value) return;

            _isReadAloud = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsReadAloud)));
        }
    }

    /// <summary>標記分類 1–20；0 表示沒有標記。</summary>
    public int MarkLevel
    {
        get => _markLevel;
        set
        {
            if (_markLevel == value) return;

            _markLevel = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MarkLevel)));
        }
    }

    /// <summary>這一節裡的字詞標記；空清單表示沒有，改變時畫面重建那一段文字。</summary>
    public IReadOnlyList<VerseSpan> Highlights
    {
        get => _highlights;
        set
        {
            if (ReferenceEquals(_highlights, value)) return;

            _highlights = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Highlights)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// 同章對照時一列裡的一格。三、四欄並排時每一格自己帶節號，
/// ShowDivider 讓第二欄之後在左緣畫一條分欄線（第一欄不畫）。
/// IsSelected 是「整節選取」的狀態（點節號、Shift 點節號選一段），
/// 和 RichTextBox 內的字元選取是兩件事，畫面上用淡米色底標示。
/// </summary>
public sealed class VerseCell : INotifyPropertyChanged
{
    private bool _isSelected;
    private bool _isReadAloud;
    private int _markLevel;
    private IReadOnlyList<VerseSpan> _highlights = [];

    public VerseCell(int column, int verse, string label, string text, bool showDivider)
    {
        Column = column;
        Verse = verse;
        Label = label;
        Text = text;
        ShowDivider = showDivider;
    }

    /// <summary>第幾欄（0 起算），複製時用來找那一欄的譯本與卷章。</summary>
    public int Column { get; }

    /// <summary>這一格的起始節號；空白格（那一欄沒有這節）是 0。</summary>
    public int Verse { get; }

    public string Label { get; }

    public string Text { get; }

    public bool ShowDivider { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    /// <summary>朗讀目前念到的這一節（只標第一欄），畫面上是淡暖底。</summary>
    public bool IsReadAloud
    {
        get => _isReadAloud;
        set
        {
            if (_isReadAloud == value) return;
            _isReadAloud = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsReadAloud)));
        }
    }

    /// <summary>標記分類 1–20；0 表示沒有標記。畫面上是不同色系的淡底色。</summary>
    public int MarkLevel
    {
        get => _markLevel;
        set
        {
            if (_markLevel == value) return;
            _markLevel = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MarkLevel)));
        }
    }

    /// <summary>這一節裡的字詞標記；空清單表示沒有，改變時畫面重建那一段文字。</summary>
    public IReadOnlyList<VerseSpan> Highlights
    {
        get => _highlights;
        set
        {
            if (ReferenceEquals(_highlights, value)) return;

            _highlights = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Highlights)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>同章對照／單欄的一列：欄數等於目前選的 2–4 欄（單欄是 1）。</summary>
public sealed record VerseRowView(IReadOnlyList<VerseCell> Cells);

/// <summary>
/// 一類標記（1–20）：名稱可改、可勾選是否列在面板。名稱空白時顯示「分類 N」。
/// 改名與勾選都會通知 ViewModel 重算清單（見 MainViewModel 的訂閱）。
/// </summary>
public sealed class MarkCategoryItem : INotifyPropertyChanged
{
    private string _name;
    private bool _isVisible;
    private bool _isRenaming;
    private string _editName;

    public MarkCategoryItem(int number, string? name = null)
    {
        Number = number;
        _name = (name ?? string.Empty).Trim();
        _editName = _name;
    }

    /// <summary>分類編號 1–20；畫面上的色塊與存檔的 Level 都用這個。</summary>
    public int Number { get; }

    /// <summary>自訂名稱；存檔時原樣寫回，空白表示沒命名。</summary>
    public string Name
    {
        get => _name;
        set
        {
            var text = (value ?? string.Empty).Trim();
            if (_name == text) return;

            _name = text;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayName)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Caption)));
        }
    }

    /// <summary>面板與右鍵選單顯示的文字：沒命名就退回「分類 N」。</summary>
    public string DisplayName => _name.Length == 0 ? $"分類 {Number}" : _name;

    private int _count;

    /// <summary>這一類目前有幾筆標記（整章＋整節＋文字標記）。</summary>
    public int Count => _count;

    /// <summary>面板上的名稱＋筆數；沒有標記就只寫名稱，免得整排都是「（0）」。</summary>
    public string Caption => _count <= 0 ? DisplayName : $"{DisplayName}（{_count}）";

    /// <summary>由 ViewModel 在重算標記清單時更新；數字沒變就不發通知。</summary>
    internal void SetCount(int count)
    {
        if (_count == count) return;

        _count = count;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Caption)));
    }

    /// <summary>清單是否列出這一類；全部不勾＝全部顯示（沿用舊五層級的規則）。</summary>
    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible == value) return;

            _isVisible = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
        }
    }

    /// <summary>面板上的名稱正在編輯（顯示 TextBox 取代勾選框）。</summary>
    public bool IsRenaming
    {
        get => _isRenaming;
        set
        {
            if (_isRenaming == value) return;

            _isRenaming = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRenaming)));
        }
    }

    /// <summary>編輯中的暫存名稱；按 Esc 取消時不會動到 <see cref="Name"/>。</summary>
    public string EditName
    {
        get => _editName;
        set
        {
            if (_editName == value) return;

            _editName = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EditName)));
        }
    }

    public void BeginRename()
    {
        EditName = _name;
        IsRenaming = true;
    }

    public void CommitRename()
    {
        Name = EditName;
        IsRenaming = false;
    }

    public void CancelRename()
    {
        EditName = _name;
        IsRenaming = false;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// 標記面板裡的一列：參照（節是「書名 章:節」、整章是「書名 章」）、分類 1–20、經文。
/// 字詞標記另外帶 <see cref="Id"/>、<see cref="Span"/> 與 <see cref="Version"/>；
/// 三者在整節／整章標記時都是空字串，<see cref="IsSpan"/> 就是「這一列是字詞」。
/// </summary>
public sealed record MarkRow(string Reference, int Level, string Text, string Category = "")
{
    /// <summary>字詞標記的內部識別碼（譯本｜參照｜起始位置）；整節標記是空字串。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>標記的那幾個字；整節／整章標記是空字串。</summary>
    public string Span { get; init; } = string.Empty;

    /// <summary>字詞標記所屬的譯本代號（字詞分譯本，不跨版本對應）。</summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>存檔時的起始位置；只是提示，經文改過就靠 <see cref="Span"/> 重新找。</summary>
    public int SpanStart { get; init; }

    /// <summary>文字標記所屬譯本的顯示名稱；整節／整章標記沒有譯本，回空字串。</summary>
    public string VersionLabel => !IsSpan
        ? string.Empty
        : BibleRepository.FindVersion(Version)?.Name ?? Version;

    public bool IsSpan => Id.Length > 0;

    /// <summary>整章的標記不帶節號，參考字串裡不會有冒號。</summary>
    public bool IsChapter => !IsSpan && !Reference.Contains(':');

    /// <summary>面板上顯示的參照；整章多寫「整章」。
    /// 字詞標記不必在這裡重寫那幾個字——右邊的整節經文已經把他們上色了。</summary>
    public string Caption => IsChapter ? $"{Reference} 整章" : Reference;

    /// <summary>面板上的分類名稱；舊資料沒帶名稱時退回「分類 N」。</summary>
    public string CategoryLabel => string.IsNullOrWhiteSpace(Category) ? $"分類 {Level}" : Category;

    /// <summary>舊檔的節標記可能沒存到經文，面板才需要「（沒有存到經文）」的淡色提示；
    /// 章標記本來就沒有經文，不要冒出那句話。</summary>
    public bool ShowsMissingTextHint => !IsChapter && !IsSpan && string.IsNullOrEmpty(Text);
}

/// <summary>
/// 查詢結果清單的一列：命中本身＋那一節目前的標記層級（0＝沒有標記）。
/// 包一層是為了讓結果清單也能像閱讀區一樣，依層級在經文下面畫一條顏色底線。
/// </summary>
public sealed record SearchHitRow(SearchHit Hit, int MarkLevel)
{
    public string Reference => Hit.Reference;

    public string Text => Hit.Text;
}

/// <summary>
/// 並排的其中一欄：自己的譯本、自己的卷章、自己的經文。
/// 對照時各欄共用同一個卷章（只有譯本不同，卷章列只畫第一欄）；
/// 自由對照時每一欄各自讀自己的卷章，所以書名、章號、上下章都放在這裡。
/// </summary>
public sealed class VerseColumn : INotifyPropertyChanged
{
    private BibleVersion _version;
    private IReadOnlyList<BibleVersion> _availableVersions = BibleRepository.Versions;
    private bool _showsChapter;
    private bool _showsVerseRange;
    private BibleBook? _book;
    private int _chapter;
    private IReadOnlyList<VerseLine> _lines = [];
    private IReadOnlyList<BibleVerse> _verses = [];

    public VerseColumn(int index, BibleVersion version, bool showsChapter)
    {
        Index = index;
        _version = version;
        _showsChapter = showsChapter;
    }

    public int Index { get; }

    /// <summary>這一欄的譯本；換了由 ViewModel 重讀同一段經文。</summary>
    public BibleVersion Version
    {
        get => _version;
        set
        {
            if (value is null || value == _version) return;
            _version = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Version)));
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 這一欄目前這卷書可選的版本：正典是九個譯本，次經只有該作品的中文／英文版。
    /// 由 ViewModel 在換卷後同步；下拉只列出這裡的版本，才不會選到讀出來是空白的譯本。
    /// </summary>
    public IReadOnlyList<BibleVersion> AvailableVersions => _availableVersions;

    /// <summary>這一欄要不要畫卷章列：對照只有第一欄，自由對照每一欄都要。</summary>
    public bool ShowsChapter
    {
        get => _showsChapter;
        set
        {
            if (_showsChapter == value) return;
            _showsChapter = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowsChapter)));
        }
    }

    /// <summary>節範圍只畫在第一欄，而且只在對照、兩欄以內。</summary>
    public bool ShowsVerseRange
    {
        get => _showsVerseRange;
        set
        {
            if (_showsVerseRange == value) return;
            _showsVerseRange = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowsVerseRange)));
        }
    }

    /// <summary>這一欄目前讀的卷；自由對照時各欄不同。</summary>
    public BibleBook? Book => _book;

    public int Chapter => _chapter;

    public string BookName => _book?.Name ?? string.Empty;

    public string ChapterText => _book is null ? string.Empty : $"第 {_chapter} 章";

    /// <summary>自由對照時這一欄自己的上一章／下一章（跨卷接續正典順序）。</summary>
    public bool CanPreviousChapter =>
        _book is not null && BibleBooks.Previous(_book, _chapter) is not null;

    public bool CanNextChapter =>
        _book is not null && BibleBooks.Next(_book, _chapter) is not null;

    /// <summary>自由對照時這一欄的經文（不逐節對齊，各排各的）。</summary>
    public IReadOnlyList<VerseLine> Lines => _lines;

    /// <summary>對照時這一欄的經文，交給 VerseAligner 逐節對齊。</summary>
    public IReadOnlyList<BibleVerse> Verses => _verses;

    /// <summary>第二欄之後在左緣畫一條分欄線，第一欄不畫。</summary>
    public bool ShowDivider => Index > 0;

    /// <summary>自動化測試用：第一欄沿用舊名稱，其餘接數字。</summary>
    public string PickerAutomationId => Index switch
    {
        0 => "LeftVersionPicker",
        1 => "RightVersionPicker",
        2 => "ThirdVersionPicker",
        _ => "FourthVersionPicker",
    };

    public string BookAutomationId => Index switch
    {
        0 => "OpenBooksButton",
        1 => "RightBookButton",
        2 => "ThirdBookButton",
        _ => "FourthBookButton",
    };

    public string ChapterAutomationId => Index switch
    {
        0 => "OpenChaptersButton",
        1 => "RightChapterButton",
        2 => "ThirdChapterButton",
        _ => "FourthChapterButton",
    };

    public string PreviousAutomationId => Index switch
    {
        0 => "PreviousChapterButton",
        1 => "RightPreviousButton",
        2 => "ThirdPreviousButton",
        _ => "FourthPreviousButton",
    };

    public string NextAutomationId => Index switch
    {
        0 => "NextChapterButton",
        1 => "RightNextButton",
        2 => "ThirdNextButton",
        _ => "FourthNextButton",
    };

    /// <summary>移除這一欄的按鈕（多欄時才出現）。</summary>
    public string RemoveAutomationId => Index switch
    {
        0 => "RemoveColumnButton",
        1 => "RightRemoveColumnButton",
        2 => "ThirdRemoveColumnButton",
        _ => "FourthRemoveColumnButton",
    };

    /// <summary>無障礙名稱：對照時只說「譯本」，自由對照要說第幾欄。</summary>
    public string ColumnLabel => $"第 {Index + 1} 欄";

    /// <summary>由 ViewModel 同步用：只換值、不發通知也不觸發重讀。</summary>
    internal void SetVersionQuiet(BibleVersion version)
    {
        if (version is null || version == _version) return;
        _version = version;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Version)));
    }

    /// <summary>換卷後更新下拉清單；目前版本不在清單時由 ViewModel 先換掉。</summary>
    internal void SetAvailableVersions(IReadOnlyList<BibleVersion> versions)
    {
        if (versions.Count == 0) return;
        if (versions.Count == _availableVersions.Count &&
            versions.Select(version => version.Code)
                .SequenceEqual(_availableVersions.Select(version => version.Code)))
        {
            return;
        }

        _availableVersions = versions;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AvailableVersions)));
    }

    /// <summary>由 ViewModel 在重讀後設定這一欄讀到哪裡（書名、章號、上下章）。</summary>
    internal void SetPosition(BibleBook? book, int chapter)
    {
        if (_book == book && _chapter == chapter) return;
        _book = book;
        _chapter = chapter;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BookName)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ChapterText)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanPreviousChapter)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanNextChapter)));
    }

    /// <summary>由 ViewModel 在重讀後設定這一欄的經文。</summary>
    internal void SetContents(IReadOnlyList<BibleVerse> verses, IReadOnlyList<VerseLine> lines, string contentKey)
    {
        ContentKey = contentKey;
        _verses = verses;
        _lines = lines;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Verses)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Lines)));
    }

    /// <summary>
    /// 這一欄目前內容的代號（譯本＋卷章＋節範圍）。自由對照換某一欄的章時，
    /// 其他欄的代號不變，就不必重建——重建會讓整個清單換一批物件、閃一下。
    /// </summary>
    internal string ContentKey { get; private set; } = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>譯本換了：畫面已更新，請 ViewModel 重讀經文。</summary>
    public event EventHandler? Changed;
}

/// <summary>兩種讀法：對照（並排幾欄由 ColumnCount 決定）、自由對照（每欄各自一章）。</summary>
public enum ReadingMode
{
    Compare,
    Free,
}

/// <summary>經文正文可以選的主字型；罕字保底字型由 <see cref="BibleFonts.Chain"/> 接在後面。</summary>
public sealed record FontChoice(string Code, string Name, string Primary)
{
    public override string ToString() => Name;
}

/// <summary>
/// 一個閱讀頁籤。位置、各欄譯本、讀法各存一份，切回頁籤就回到離開時的樣子；
/// 字級／字型／粗體是全域偏好，不跟著頁籤跑。
/// </summary>
public sealed class ReadingTab : INotifyPropertyChanged
{
    private string _title = string.Empty;
    private bool _isActive;
    private bool _canClose;
    private bool _isDragging;

    public string? Reference { get; set; }

    public string? LeftVersion { get; set; }

    public string? RightVersion { get; set; }

    public string? Mode { get; set; }

    public string? RightReference { get; set; }

    /// <summary>並排幾欄（1–4）。</summary>
    public int? ColumnCount { get; set; }

    /// <summary>每一欄讀到哪裡（自由對照各欄不同）；第 0 筆是主參照。</summary>
    public IReadOnlyList<string>? References { get; set; }

    /// <summary>每一欄的譯本代碼。</summary>
    public IReadOnlyList<string>? Versions { get; set; }

    /// <summary>
    /// 每一欄最上面那一節（0＝沒記錄）。由畫面量、切頁籤前寫回；
    /// 切回來時沿用同一節，比像素位置耐得住字級與視窗大小改變。
    /// </summary>
    public IReadOnlyList<int>? Verses { get; set; }

    /// <summary>頁籤上的字，例如「創世記 1:1–5」。太長由畫面截斷。</summary>
    public string Title
    {
        get => _title;
        set => Set(ref _title, value);
    }

    public bool IsActive
    {
        get => _isActive;
        set => Set(ref _isActive, value);
    }

    /// <summary>只剩一個頁籤時不顯示關閉鈕：總要留一頁可以讀。</summary>
    public bool CanClose
    {
        get => _canClose;
        set => Set(ref _canClose, value);
    }

    /// <summary>正在被拖曳：畫面把這一頁壓淡，提示它是被搬動的那一個。</summary>
    public bool IsDragging
    {
        get => _isDragging;
        set => Set(ref _isDragging, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>
/// 讀經主畫面的狀態：兩個可切換的譯本、目前卷章、滑鼠導覽用的書卷索引。
/// 所有「下一步讀哪裡」的規則都走 BibleBooks.Next/Previous，畫面只負責按。
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged, ISpeechContext
{
    private const string DefaultReference = "創1:1-5";

    private readonly BibleRepository? _repository;
    private readonly string? _dataRoot;

    /// <summary>朗讀自動換章時先改好位置再 Reload，避免被當成使用者導覽而停掉朗讀。</summary>
    private bool _speechNavigating;

    private string _lookupText;
    private BibleVersion _leftVersion = DefaultVersion("ttvhl2021");
    private BibleVersion _rightVersion = DefaultVersion("rcuv");
    private BibleVersion _thirdVersion = DefaultVersion("rcuv1");
    private BibleVersion _fourthVersion = DefaultVersion("tcv2019");
    private readonly System.Collections.ObjectModel.ObservableCollection<VerseColumn> _columns = [];
    private int _columnCount = 2;

    private BibleBook? _book;
    private int _chapter;
    private int? _fromVerse;
    private int? _toVerse;

    private string _statusText = string.Empty;
    private bool _hasError;
    private bool _isEmpty;
    private string _emptyTitle = "查無此經文";
    private string _emptyHint = "請把聖經資料放到程式旁邊，或重新安裝。";
    private IReadOnlyList<VerseRowView> _rows = [];

    private bool _isIndexOpen;
    private bool _isChoosingChapter;

    private bool _isSearchOpen;
    private string _searchQuery = string.Empty;
    private string _searchSummary = string.Empty;
    private IReadOnlyList<SearchHitRow> _searchHits = [];

    /// <summary>自由對照：查詢面板是「帶入某一欄」開的，結果只換那一欄；null 表示平常的跳轉。</summary>
    private int? _queryPickColumn;

    /// <summary>最近查詢：最新在前、不重複、最多 100 筆；跟標記一樣存進 settings.json。</summary>
    private readonly List<string> _recentQueries = [];

    private const int MaxRecentQueries = 100;

    /// <summary>查完之後按「最近查詢」把清單叫回來，不必重新開面板才挑得到下一筆。</summary>
    private bool _isRecentListOpen;
    private BibleBook _indexBook = BibleBooks.All[0];
    private IReadOnlyList<BookEntry> _oldTestament = [];
    private IReadOnlyList<BookEntry> _newTestament = [];
    private IReadOnlyList<BookEntry> _deuterocanon = [];
    private IReadOnlyList<ChapterEntry> _indexChapters = [];

    private string _currentReferenceText = string.Empty;
    private ReadingMode _mode = ReadingMode.Compare;

    /// <summary>自由對照時第 2–4 欄各自讀到哪裡；第 1 欄直接用 _book／_chapter。</summary>
    private readonly BibleBook?[] _freeBooks = new BibleBook?[4];
    private readonly int[] _freeChapters = new int[4];

    /// <summary>書卷索引這次要改第幾欄（0 起）。</summary>
    private int _indexColumn;
    private int _activeTabIndex;

    /// <summary>全文搜尋查哪一個譯本；跟閱讀欄的譯本分開，換了不必動畫面。</summary>
    private SearchScope _searchVersion = BibleRepository.FindSearchScope("ttvhl2021") ?? BibleRepository.SearchScopes[0];

    private FontChoice _fontChoice = FontChoices[0];
    private double _readingFontSize = BaseFontSize;
    private bool _isBold;

    /// <summary>正文可選的主字型；保底字型固定接在後面，不讓使用者關掉。</summary>
    public static readonly IReadOnlyList<FontChoice> FontChoices =
    [
        new("serif", "襯線", BibleFonts.Serif),
        new("han", "聖經漢字", BibleFonts.Han),
        new("kai", "楷體", BibleFonts.Kai),
        new("ming", "明體", BibleFonts.Ming),
        new("hei", "黑體", BibleFonts.Hei),
    ];

    private const double BaseFontSize = 17;
    private const double MinFontSize = 15;
    private const double MaxFontSize = 34;
    private const double FontStep = 2;

    public MainViewModel(BibleRepository? repository, string? dataRoot, AppSettings? saved = null)
    {
        _repository = repository;
        _dataRoot = dataRoot;

        var settings = saved ?? new AppSettings();

        _fontChoice = FontChoices.FirstOrDefault(choice => choice.Code == settings.FontFamily) ?? FontChoices[0];
        _readingFontSize = ClampFontSize(settings.FontSize ?? BaseFontSize);
        _isBold = settings.Bold ?? false;

        // 經文標記：只有 1–20 類才算有效資料，壞值直接略過。
        foreach (var mark in settings.Marks ?? [])
        {
            if (mark.Level is < 1 or > MarkCategoryCount || string.IsNullOrWhiteSpace(mark.Reference)) continue;
            _marks[mark.Reference] = (mark.Level, mark.Text ?? string.Empty);
        }

        // 字詞標記：分譯本，同一節可以有好多筆；缺譯本、缺字的舊資料就不收。
        foreach (var span in settings.MarkSpans ?? [])
        {
            if (span.Level is < 1 or > MarkCategoryCount) continue;
            if (string.IsNullOrWhiteSpace(span.Reference) || string.IsNullOrWhiteSpace(span.Version)) continue;
            if (string.IsNullOrEmpty(span.Text)) continue;
            _spans[SpanKey(span)] = span with { Start = Math.Max(0, span.Start) };
        }

        // 20 類標記的名稱與篩選狀態：舊檔沒有就用「分類 N」、預設全部勾選（＝全部顯示）。
        for (var index = 0; index < MarkCategoryCount; index++)
        {
            var name = settings.MarkCategoryNames is { } names && index < names.Count ? names[index] : null;
            var visible = settings.MarkCategoryVisible is { } flags && index < flags.Count ? flags[index] : false;
            var category = new MarkCategoryItem(index + 1, name) { IsVisible = visible };
            category.PropertyChanged += OnMarkCategoryChanged;
            _markCategories.Add(category);
        }

        // 標記清單的三種型態開關；舊檔沒有這個欄位就全部顯示。
        _showChapterMarks = settings.MarkShowChapters ?? false;
        _showVerseMarks = settings.MarkShowVerses ?? false;
        _showSpanMarks = settings.MarkShowSpans ?? false;

        // 最近查詢：空白略過、重複的只留最前面一筆（舊檔可能有重複），最多 20 筆。
        foreach (var query in settings.RecentQueries ?? [])
        {
            var text = query?.Trim();
            if (string.IsNullOrEmpty(text)) continue;
            if (_recentQueries.Any(existing => string.Equals(existing, text, StringComparison.OrdinalIgnoreCase))) continue;
            _recentQueries.Add(text);
            if (_recentQueries.Count == MaxRecentQueries) break;
        }

        // 頁籤：存過就整組還原；舊檔只有單一位置，合成一個頁籤就好。
        foreach (var savedTab in settings.Tabs ?? []) Tabs.Add(FromSavedTab(savedTab));
        if (Tabs.Count == 0)
        {
            Tabs.Add(FromSavedTab(new TabSettings(
                settings.Reference,
                settings.LeftVersion,
                settings.RightVersion,
                settings.Mode ?? (settings.IsComparing == false ? "single" : "compare"),
                settings.RightReference)));
        }

        _activeTabIndex = Math.Clamp(settings.ActiveTab ?? 0, 0, Tabs.Count - 1);
        for (var i = 0; i < Tabs.Count; i++)
        {
            Tabs[i].IsActive = i == _activeTabIndex;
            // 只有目前這頁會被重讀；其他頁先照記住的參照命名，免得空白標籤。
            Tabs[i].Title = Tabs[i].Reference is { Length: > 0 } reference ? reference : "新頁籤";
        }

        UpdateCloseFlags();

        ApplyTabFields(Tabs[_activeTabIndex]);

        // 驗收用：LIKEJ_BIBLES_LEFT／RIGHT 直接指定譯本代碼（例：tghg）。
        _leftVersion = FindVersion(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_LEFT")) ?? _leftVersion;
        _rightVersion = FindVersion(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_RIGHT")) ?? _rightVersion;
        // 截圖／驗收用：LIKEJ_BIBLES_MODE=free|compare 直接開在那個讀法（single 是舊名字＝單欄）。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_MODE") is { Length: > 0 } mode)
        {
            _mode = string.Equals(mode, "free", StringComparison.OrdinalIgnoreCase)
                ? ReadingMode.Free
                : ReadingMode.Compare;
            if (string.Equals(mode, "single", StringComparison.OrdinalIgnoreCase)) _columnCount = 1;
        }

        // 截圖／驗收用的環境變數優先於上次的閱讀位置。
        var rawReference = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_REFERENCE");
        var startReference = string.IsNullOrWhiteSpace(rawReference)
            ? settings.Reference ?? DefaultReference
            : rawReference;

        // 設定檔壞了或譯本改版對不上時，回到預設經文，不要一開就停在錯誤畫面。
        if (BibleReference.TryParse(startReference) is null) startReference = DefaultReference;
        // 查詢框只放使用者自己打的字，不自動填書卷名；沒輸入就空白（第二十二輪）。
        _lookupText = string.Empty;

        // 自由對照第 2 欄的位置也可以由環境變數指定，方便截圖驗收。
        if (BibleReference.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_RIGHT_REFERENCE")) is { } rightOverride)
        {
            _freeBooks[1] = rightOverride.Book;
            _freeChapters[1] = rightOverride.Chapter;
        }

        // 驗收用：LIKEJ_BIBLES_THIRD／FOURTH 指定第三、第四欄譯本，LIKEJ_BIBLES_COLUMNS=1|2|3|4 決定欄數。
        _thirdVersion = FindVersion(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_THIRD")) ?? _thirdVersion;
        _fourthVersion = FindVersion(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_FOURTH")) ?? _fourthVersion;
        if (int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_COLUMNS"), out var columns))
            _columnCount = Math.Clamp(columns, 1, 4);

        // 搜尋版本：先看上次查詢記住的範圍，沒有才跟著第一欄走；之後在下拉換掉不影響閱讀欄。
        // 放在環境變數覆寫之後，否則 LIKEJ_BIBLES_LEFT=kjv 時搜尋會停在舊譯本。
        _searchVersion = BibleRepository.FindSearchScope(settings.SearchVersion)
            ?? BibleRepository.FindSearchScope(_leftVersion.Code)
            ?? BibleRepository.SearchScopes[0];

        // 標頭欄位先建好，LoadReference 之後才有經文可排。
        RebuildColumns();

        // 朗讀：引擎、中英文語音、語速、音量與三個選項都跟其他設定一起存在 settings.json。
        // LIKEJ_BIBLES_SPEECH_* 可覆寫，方便在別台機器或截圖時指定。
        var speechEngine = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SPEECH_ENGINE");
        if (string.IsNullOrWhiteSpace(speechEngine)) speechEngine = settings.SpeechEngine;

        var speechChinese = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SPEECH_VOICE");
        if (string.IsNullOrWhiteSpace(speechChinese)) speechChinese = settings.SpeechLocalChineseVoice;

        var speechRate = int.TryParse(Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SPEECH_RATE"), out var rateOverride)
            ? rateOverride
            : settings.SpeechRate ?? 0;

        var speechRetry = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SPEECH_RETRY");
        if (string.IsNullOrWhiteSpace(speechRetry)) speechRetry = settings.SpeechEdgeRetry;

        ReadAloud = new SpeechViewModel(this, new SpeechPreferences
        {
            // 舊版只有 SpeechVoice，把它當成本機中文語音，設定不用重選。
            Engine = string.Equals(speechEngine, "edge", StringComparison.OrdinalIgnoreCase)
                ? SpeechEngine.Edge
                : SpeechEngine.Local,
            LocalChineseVoice = speechChinese ?? settings.SpeechVoice,
            LocalEnglishVoice = settings.SpeechLocalEnglishVoice,
            EdgeChineseVoice = settings.SpeechEdgeChineseVoice ?? "zh-TW-HsiaoChenNeural",
            EdgeEnglishVoice = settings.SpeechEdgeEnglishVoice ?? "en-US-AriaNeural",
            EdgeRetry = SpeechPreferences.ParseEdgeRetry(speechRetry),
            Rate = speechRate,
            Volume = settings.SpeechVolume ?? 100,
            AutoAdvance = settings.SpeechAutoAdvance ?? true,
            ReadVerseNumbers = settings.SpeechReadVerseNumbers ?? true,
            ReadChapterHeading = settings.SpeechReadChapterHeading ?? true,
        });

        LoadReference(startReference);

        // 驗收用：LIKEJ_BIBLES_SEARCH=關鍵字，開場直接顯示搜尋結果。
        var search = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_SEARCH");
        if (!string.IsNullOrWhiteSpace(search)) SubmitQuery(search);

        // 驗收用：LIKEJ_BIBLES_CLOSE_SEARCH=1 搜完立刻收面板，用來截「上次搜尋」那一顆 chip。
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_CLOSE_SEARCH") == "1") CloseSearch();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>朗讀（TTS）：佇列、目前節與語音設定都在這裡，UI 直接綁它。</summary>
    public SpeechViewModel ReadAloud { get; }

    // ── 查詢框 ───────────────────────────────────────────────

    public string LookupText
    {
        get => _lookupText;
        set
        {
            if (_lookupText == value) return;
            _lookupText = value;
            OnPropertyChanged();
        }
    }

    // ── 譯本 ─────────────────────────────────────────────────

    /// <summary>
    /// 搜尋版本下拉：正典九個譯本，加上「次經（中文）」「次經（英文）」兩個群組。
    /// 每一欄的譯本下拉改綁 <see cref="VerseColumn.AvailableVersions"/>，這裡只給搜尋版本下拉用。
    /// </summary>
    public IReadOnlyList<SearchScope> SearchScopes => BibleRepository.SearchScopes;

    /// <summary>左欄譯本；換了就地重讀同一段經文。</summary>
    public BibleVersion LeftVersion
    {
        get => _leftVersion;
        set
        {
            if (value is null || value == _leftVersion) return;
            if (_columns.Count > 0) { _columns[0].Version = value; return; }
            _leftVersion = value;
            OnPropertyChanged();
            Reload();
        }
    }

    /// <summary>右欄譯本；換了就地重讀同一段經文。</summary>
    public BibleVersion RightVersion
    {
        get => _rightVersion;
        set
        {
            if (value is null || value == _rightVersion) return;
            if (_columns.Count > 1) { _columns[1].Version = value; return; }
            _rightVersion = value;
            OnPropertyChanged();
            Reload();
        }
    }

    // ── 顯示模式 ─────────────────────────────────────────────

    /// <summary>並排幾欄（1–4）。單欄就是 1 欄，對照與自由都適用。</summary>
    public int ColumnCount
    {
        get => _columnCount;
        set => SetColumnCount(value);
    }

    /// <summary>標頭與自由對照用的欄位清單：每欄一個譯本選單、自己的卷章與經文。</summary>
    public IReadOnlyList<VerseColumn> Columns => _columns;

    /// <summary>第三、第四欄的譯本；三欄、四欄時才用到。</summary>
    public BibleVersion ThirdVersion => _thirdVersion;

    public BibleVersion FourthVersion => _fourthVersion;

    public bool IsTwoColumns => _columnCount == 2;

    public bool IsTripleColumns => _columnCount == 3;

    public bool IsQuadColumns => _columnCount == 4;

    /// <summary>兩欄以上：每一欄才需要「移除這一欄」的 ×。</summary>
    public bool IsMultiColumn => _columnCount > 1;

    /// <summary>節範圍只在對照且兩欄以內顯示：三、四欄的欄寬不夠放，硬塞會切字。</summary>
    public bool ShowVerseRange => _mode == ReadingMode.Compare && _columnCount <= 2;

    private void RebuildColumns()
    {
        var wanted = new[] { _leftVersion, _rightVersion, _thirdVersion, _fourthVersion };
        while (_columns.Count > _columnCount) _columns.RemoveAt(_columns.Count - 1);
        while (_columns.Count < _columnCount)
        {
            var index = _columns.Count;
            var column = new VerseColumn(index, wanted[index], index == 0);
            column.Changed += (sender, _) =>
            {
                if (sender is VerseColumn changed) SetColumnVersion(changed, changed.Version);
            };
            _columns.Add(column);
        }

        for (var index = 0; index < _columns.Count; index++)
        {
            // 對照時各欄共用同一組卷章，只有第一欄畫；自由對照每欄都有自己的，全部要畫。
            _columns[index].ShowsChapter = index == 0 || _mode == ReadingMode.Free;
            _columns[index].ShowsVerseRange = index == 0 && ShowVerseRange;
            _columns[index].SetVersionQuiet(wanted[index]);
        }
    }

    private void SetColumnCount(int count)
    {
        count = Math.Clamp(count, 1, 4);
        if (_columnCount == count) return;

        _columnCount = count;
        OnPropertyChanged(nameof(ColumnCount));
        OnPropertyChanged(nameof(IsSingleColumn));
        OnPropertyChanged(nameof(IsTwoColumns));
        OnPropertyChanged(nameof(IsTripleColumns));
        OnPropertyChanged(nameof(IsQuadColumns));
        OnPropertyChanged(nameof(IsMultiColumn));
        OnPropertyChanged(nameof(ShowVerseRange));

        RebuildColumns();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        Reload();
        watch.Stop();
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_TIMING") == "1")
        {
            File.AppendAllText(
                Path.Combine(Path.GetTempPath(), "likej-timing.log"),
                $"SetColumnCount {_columnCount} {watch.Elapsed.TotalMilliseconds:F1} ms{Environment.NewLine}");
        }
    }

    /// <summary>
    /// 移除某一欄：欄數降一，後面各欄（譯本與自由對照的位置）整個左移，不留空洞。
    /// 移除第一欄時，第二欄升為第一欄，主參照跟著搬過去（節範圍清空，因為它原本讀整章）。
    /// </summary>
    public void RemoveColumn(int index)
    {
        if (index < 0 || index >= _columns.Count || _columnCount <= 1) return;

        var versions = new List<BibleVersion> { _leftVersion, _rightVersion, _thirdVersion, _fourthVersion };
        var books = new List<BibleBook?> { _book, _freeBooks[1], _freeBooks[2], _freeBooks[3] };
        var chapters = new List<int> { _chapter, _freeChapters[1], _freeChapters[2], _freeChapters[3] };

        versions.RemoveAt(index);
        books.RemoveAt(index);
        chapters.RemoveAt(index);

        // 補回第 4 個位置（之後把欄數加回來才有東西可用）：譯本挑一個還沒在用的，
        // 位置就沿用現在最後一欄。
        versions.Add(BibleRepository.Versions.FirstOrDefault(version => !versions.Contains(version))
                     ?? BibleRepository.Versions[0]);
        books.Add(books[^1]);
        chapters.Add(chapters[^1]);

        _leftVersion = versions[0];
        _rightVersion = versions[1];
        _thirdVersion = versions[2];
        _fourthVersion = versions[3];
        _book = books[0];
        _chapter = chapters[0];
        for (var slot = 1; slot < 4; slot++)
        {
            _freeBooks[slot] = books[slot];
            _freeChapters[slot] = chapters[slot];
        }

        if (index == 0)
        {
            _fromVerse = null;
            _toVerse = null;
        }

        // 索引指著被移除的那一欄之後時，退回第一欄。
        if (_indexColumn >= _columnCount - 1) _indexColumn = 0;

        SetColumnCount(_columnCount - 1);
    }

    /// <summary>把某一欄換成指定譯本（下拉選單的入口）。</summary>
    private void SetColumnVersion(VerseColumn column, BibleVersion version)
    {
        StoreColumnVersion(column.Index, version);
        Reload();
    }

    /// <summary>記住某一欄的譯本並通知標頭；不重讀（Reload 自己決定何時讀）。</summary>
    private void StoreColumnVersion(int index, BibleVersion version)
    {
        switch (index)
        {
            case 0:
                _leftVersion = version;
                OnPropertyChanged(nameof(LeftVersion));
                break;
            case 1:
                _rightVersion = version;
                OnPropertyChanged(nameof(RightVersion));
                break;
            case 2:
                _thirdVersion = version;
                OnPropertyChanged(nameof(ThirdVersion));
                break;
            default:
                _fourthVersion = version;
                OnPropertyChanged(nameof(FourthVersion));
                break;
        }
    }

    /// <summary>對照／自由對照；欄數另外調，換讀法不動欄數。</summary>
    public ReadingMode Mode
    {
        get => _mode;
        set
        {
            if (_mode == value) return;
            _mode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsComparing));
            OnPropertyChanged(nameof(IsFreeCompare));
            OnPropertyChanged(nameof(ShowVerseRange));
            OnPropertyChanged(nameof(IndexTitleText));
            RebuildColumns();
            Reload();
        }
    }

    /// <summary>並排同一章同一節（逐節對齊）。</summary>
    public bool IsComparing => _mode == ReadingMode.Compare;

    /// <summary>只有一欄；對照與自由都一樣，收窄成 680 靠左。</summary>
    public bool IsSingleColumn => _columnCount == 1;

    /// <summary>每一欄各自讀自己的卷章，逐節對齊沒有意義，各排各的。</summary>
    public bool IsFreeCompare => _mode == ReadingMode.Free;

    // ── 字級與字型 ───────────────────────────────────────────

    public IReadOnlyList<FontChoice> Fonts => FontChoices;

    /// <summary>正文主字型；存的是選項代碼，字型鏈的尾巴永遠留著。</summary>
    public FontChoice ReadingFont
    {
        get => _fontChoice;
        set
        {
            if (value is null || value == _fontChoice) return;
            _fontChoice = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ReadingFontFamily));
        }
    }

    /// <summary>給 XAML 綁 FontFamily 的完整字型鏈（主字型＋罕字保底）。</summary>
    public FontFamily ReadingFontFamily => new(BibleFonts.Chain(_fontChoice.Primary));

    /// <summary>正文粗體開關；只影響經文，節號與介面文字不動。</summary>
    public bool IsBold
    {
        get => _isBold;
        set
        {
            if (_isBold == value) return;
            _isBold = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ReadingFontWeight));
        }
    }

    public FontWeight ReadingFontWeight => _isBold ? FontWeights.Bold : FontWeights.Normal;

    /// <summary>正文字級；只影響經文，標頭與節號不動。</summary>
    public double ReadingFontSize
    {
        get => _readingFontSize;
        set
        {
            var clamped = ClampFontSize(value);
            if (Math.Abs(_readingFontSize - clamped) < 0.01) return;
            _readingFontSize = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ReadingLineHeight));
            OnPropertyChanged(nameof(CanIncreaseFont));
            OnPropertyChanged(nameof(CanDecreaseFont));
        }
    }

    /// <summary>正文行高：與 SelectableVerse 的 1.45 倍一致，搜尋結果也吃同一個值。</summary>
    public double ReadingLineHeight => Math.Round(_readingFontSize * 1.45);

    public bool CanDecreaseFont => _readingFontSize > MinFontSize + 0.01;

    public bool CanIncreaseFont => _readingFontSize < MaxFontSize - 0.01;

    public void IncreaseFont() => ReadingFontSize = _readingFontSize + FontStep;

    public void DecreaseFont() => ReadingFontSize = _readingFontSize - FontStep;

    /// <summary>上次成功顯示的參照；關閉時存起來，下次開在同一個位置。</summary>
    public string CurrentReferenceText
    {
        get => _currentReferenceText;
        private set
        {
            if (_currentReferenceText == value) return;
            _currentReferenceText = value;
            OnPropertyChanged();
        }
    }

    /// <summary>把閱讀狀態（不含視窗幾何）整理成可存的設定。</summary>
    public AppSettings ToSettings() => new()
    {
        Reference = CurrentReferenceText,
        RightReference = _freeBooks[1] is null
            ? null
            : new BibleReference(_freeBooks[1]!, _freeChapters[1], null, null).Display,
        LeftVersion = _leftVersion.Code,
        RightVersion = _rightVersion.Code,
        IsComparing = _mode == ReadingMode.Compare,
        Mode = ModeCode(),
        FontSize = _readingFontSize,
        FontFamily = _fontChoice.Code,
        Bold = _isBold,
        Tabs = Tabs
            .Select(tab => new TabSettings(tab.Reference, tab.LeftVersion, tab.RightVersion, tab.Mode, tab.RightReference)
            {
                ColumnCount = tab.ColumnCount,
                Versions = tab.Versions,
                References = tab.References,
                Verses = tab.Verses,
            })
            .ToList(),
        ActiveTab = _activeTabIndex,
        Marks = _marks
            .Select(mark => new MarkEntry(mark.Key, mark.Value.Level, mark.Value.Text))
            .ToList(),
        MarkSpans = _spans.Values.ToList(),
        MarkCategoryNames = _markCategories.Select(category => category.Name).ToList(),
        MarkCategoryVisible = _markCategories.Select(category => category.IsVisible).ToList(),
        MarkShowChapters = _showChapterMarks,
        MarkShowVerses = _showVerseMarks,
        MarkShowSpans = _showSpanMarks,
        RecentQueries = _recentQueries.ToList(),
        SearchVersion = _searchVersion.Code,
        SpeechVoice = ReadAloud.Preferences.LocalChineseVoice,
        SpeechEngine = ReadAloud.Preferences.Engine == SpeechEngine.Edge ? "edge" : "local",
        SpeechLocalChineseVoice = ReadAloud.Preferences.LocalChineseVoice,
        SpeechLocalEnglishVoice = ReadAloud.Preferences.LocalEnglishVoice,
        SpeechEdgeChineseVoice = ReadAloud.Preferences.EdgeChineseVoice,
        SpeechEdgeEnglishVoice = ReadAloud.Preferences.EdgeEnglishVoice,
        SpeechEdgeRetry = SpeechPreferences.ToSettingValue(ReadAloud.Preferences.EdgeRetry),
        SpeechRate = ReadAloud.Preferences.Rate,
        SpeechVolume = ReadAloud.Preferences.Volume,
        SpeechAutoAdvance = ReadAloud.Preferences.AutoAdvance,
        SpeechReadVerseNumbers = ReadAloud.Preferences.ReadVerseNumbers,
        SpeechReadChapterHeading = ReadAloud.Preferences.ReadChapterHeading,
    };

    // ── 經文標記（20 類） ────────────────────────────────────

    /// <summary>標記分類總數；舊資料的 1–5 直接對應前五類，不必搬家。</summary>
    public const int MarkCategoryCount = 20;

    private readonly Dictionary<string, (int Level, string Text)> _marks = [];

    /// <summary>
    /// 字詞標記：鑰匙是「譯本｜參照｜起始位置」。字詞是跟著該譯本那一段文字跑的，
    /// 換譯本就不會硬套到別的譯文上（使用者原話：「標在那就那裡的就好」）。
    /// </summary>
    private readonly Dictionary<string, MarkSpanEntry> _spans = [];

    private static string SpanKey(MarkSpanEntry span) => $"{span.Version}|{span.Reference}|{span.Start}";

    private readonly List<MarkCategoryItem> _markCategories = [];

    /// <summary>面板標頭的 20 類：名稱可改、勾選狀態會存檔。</summary>
    public IReadOnlyList<MarkCategoryItem> MarkCategories => _markCategories;

    private bool _isMarkPanelOpen;

    /// <summary>自由對照：面板是「帶入某一欄」開的，選標記只換那一欄；null 表示平常的跳轉。</summary>
    private int? _markPickColumn;

    /// <summary>
    /// 勾選或取消某一類的顯示（index 為 0–19，對應分類 1–20）。
    /// 全部不勾＝全部顯示；只影響清單，經文上的標記顏色不受影響。
    /// </summary>
    public void SetMarkLevelVisible(int index, bool visible)
    {
        if (index < 0 || index >= _markCategories.Count) return;
        _markCategories[index].IsVisible = visible;
    }

    /// <summary>名稱或勾選狀態變了：清單要跟著重算（名稱也會出現在面板列上）。</summary>
    private void OnMarkCategoryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MarkCategoryItem.IsVisible) or nameof(MarkCategoryItem.Name))
            RebuildMarkRows();
    }

    private bool IsMarkLevelVisible(int level)
    {
        if (level < 1 || level > MarkCategoryCount) return false;

        // 全不勾＝全部顯示：不必先勾滿 20 個才看得到東西。
        if (_markCategories.All(category => !category.IsVisible)) return true;
        return _markCategories[level - 1].IsVisible;
    }

    /// <summary>某一類目前的名稱；右鍵選單顯示用。</summary>
    public string MarkCategoryName(int level) =>
        level is >= 1 and <= MarkCategoryCount ? _markCategories[level - 1].DisplayName : string.Empty;

    /// <summary>標記清單，面板依正典順序列出；畫面只讀。</summary>
    public IReadOnlyList<MarkRow> MarkRows { get; private set; } = [];

    public int MarkCount => _marks.Count + _spans.Count;

    public bool HasMarks => MarkCount > 0;

    /// <summary>頂列按鈕的文字：沒有標記時只寫「標記」，有就帶數量（括號讓數字不會被讀成標記的一部分）。</summary>
    public string MarkCountText => MarkCount == 0 ? "標記" : $"標記（{MarkCount}）";

    public bool IsMarkPanelOpen
    {
        get => _isMarkPanelOpen;
        private set
        {
            if (_isMarkPanelOpen == value) return;
            _isMarkPanelOpen = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MarkButtonText));
            OnPropertyChanged(nameof(MarkButtonTip));
        }
    }

    /// <summary>頂列的標記按鈕：面板開著就是「關閉標記」；平時顯示標記數。</summary>
    public string MarkButtonText => IsMarkPanelOpen ? "關閉標記" : MarkCountText;

    public string MarkButtonTip => IsMarkPanelOpen ? "收起標記面板" : "查看已標記的經文";

    public void OpenMarkPanel()
    {
        CloseIndex();
        CloseSearch();

        // 從頂列按鈕開面板＝平常的跳轉；只有某欄右鍵進來才帶欄號（見 OpenMarkPanelForColumn）。
        if (_markPickColumn is not null)
        {
            _markPickColumn = null;
            OnPropertyChanged(nameof(IsMarkPicking));
            OnPropertyChanged(nameof(MarkPanelTitle));
        }

        RebuildMarkRows();
        IsMarkPanelOpen = true;
    }

    public void CloseMarkPanel()
    {
        IsMarkPanelOpen = false;

        if (_markPickColumn is null) return;
        _markPickColumn = null;
        OnPropertyChanged(nameof(IsMarkPicking));
        OnPropertyChanged(nameof(MarkPanelTitle));
    }

    /// <summary>面板標題：平常是「經文標記」，自由對照帶入某一欄時改寫那一欄。</summary>
    public string MarkPanelTitle => _markPickColumn is { } column ? $"帶入標記到第 {column + 1} 欄" : "經文標記";

    private bool _showChapterMarks;
    private bool _showVerseMarks;
    private bool _showSpanMarks;

    /// <summary>標記清單要不要列出「整章」的標記（三種是各自獨立的開關）。</summary>
    public bool ShowChapterMarks
    {
        get => _showChapterMarks;
        set
        {
            if (_showChapterMarks == value) return;
            _showChapterMarks = value;
            OnPropertyChanged();
            RebuildMarkRows();
        }
    }

    /// <summary>標記清單要不要列出整節的標記。</summary>
    public bool ShowVerseMarks
    {
        get => _showVerseMarks;
        set
        {
            if (_showVerseMarks == value) return;
            _showVerseMarks = value;
            OnPropertyChanged();
            RebuildMarkRows();
        }
    }

    /// <summary>標記清單要不要列出文字標記（一節裡的幾個字）。</summary>
    public bool ShowSpanMarks
    {
        get => _showSpanMarks;
        set
        {
            if (_showSpanMarks == value) return;
            _showSpanMarks = value;
            OnPropertyChanged();
            RebuildMarkRows();
        }
    }

    /// <summary>整章標記的筆數；面板標頭寫「卷章（N）」，不必展開才知道有幾筆。</summary>
    public int ChapterMarkCount => _marks.Keys.Count(key => !key.Contains(':'));

    /// <summary>整節標記的筆數。</summary>
    public int VerseMarkCount => _marks.Keys.Count(key => key.Contains(':'));

    /// <summary>文字標記的筆數。</summary>
    public int SpanMarkCount => _spans.Count;

    public bool IsMarkPicking => _markPickColumn is not null;

    /// <summary>自由對照專用：右鍵「帶入標記到這一欄」開面板，選一個標記只換那一欄。</summary>
    public void OpenMarkPanelForColumn(int columnIndex)
    {
        if (!IsFreeCompare) return;

        OpenMarkPanel();
        _markPickColumn = Math.Clamp(columnIndex, 0, _columns.Count - 1);
        OnPropertyChanged(nameof(IsMarkPicking));
        OnPropertyChanged(nameof(MarkPanelTitle));
    }

    /// <summary>面板上按右鍵改分類；0 等於移除這個標記。</summary>
    public void SetMarkLevel(MarkRow? row, int level)
    {
        if (row is null) return;
        if (level <= 0)
        {
            RemoveMark(row);
            return;
        }

        level = Math.Clamp(level, 1, MarkCategoryCount);

        if (row.IsSpan)
        {
            if (!_spans.TryGetValue(row.Id, out var span)) return;
            _spans[row.Id] = span with { Level = level };
        }
        else
        {
            var text = _marks.TryGetValue(row.Reference, out var mark) ? mark.Text : row.Text;
            _marks[row.Reference] = (level, text);
        }

        ApplyMarks();
        RebuildMarkRows();
    }

    /// <summary>從面板跳回那一節：像搜尋結果一樣帶出整章，再把捲軸移到那一節。</summary>
    public void OpenMark(MarkRow? row)
    {
        if (row is null) return;

        var reference = BibleReference.TryParse(row.Reference);
        if (reference is null) return;

        // 自由對照：面板是「帶入某一欄」開的，只動那一欄，其他欄留在原位。
        if (_markPickColumn is { } column)
        {
            CloseMarkPanel();
            LoadIntoColumn(column, reference, MarkTextVersion(row.Reference));
            return;
        }

        // 自由對照、不是指定欄：哪一欄已經在那一章就只捲那一欄；都沒有才換第 1 欄。
        // （原本走 VerseLocate，但自由模式沒有共用的捲軸，所以永遠不會捲動。）
        if (IsFreeCompare)
        {
            CloseMarkPanel();

            var shown = ColumnShowing(reference);
            if (shown >= 0) ColumnVerseLocate?.Invoke(this, (shown, reference.FromVerse ?? 0));
            else LoadIntoColumn(0, reference, MarkTextVersion(row.Reference));

            return;
        }

        _book = reference.Book;
        _chapter = reference.Chapter;
        _fromVerse = null;
        _toVerse = null;
        IsMarkPanelOpen = false;
        Reload();
        VerseLocate?.Invoke(this, reference.FromVerse ?? 0);
    }

    /// <summary>從標記清單直接指定帶回第幾欄（自由對照用）：只換那一欄，其他欄留在原位。</summary>
    public void OpenMarkIntoColumn(MarkRow? row, int columnIndex)
    {
        if (row is null) return;
        if (BibleReference.TryParse(row.Reference) is not { } reference) return;

        CloseMarkPanel();
        LoadIntoColumn(Math.Clamp(columnIndex, 0, _columns.Count - 1), reference, MarkTextVersion(row.Reference));
    }

    /// <summary>哪一欄已經停在這個卷章？沒有就回 -1（自由對照點標記時盡量不動別人的欄）。</summary>
    private int ColumnShowing(BibleReference reference)
    {
        for (var index = 0; index < _columns.Count; index++)
        {
            if (ColumnBook(index) == reference.Book && ColumnChapter(index) == reference.Chapter)
                return index;
        }

        return -1;
    }

    /// <summary>把某一欄換到那個標記的位置（第 1 欄用主參照，其餘欄用自己的卷章）。</summary>
    private void LoadIntoColumn(int columnIndex, BibleReference reference, BibleVersion? preferred = null)
    {
        columnIndex = Math.Clamp(columnIndex, 0, Math.Max(0, _columns.Count - 1));
        PreferEdition(columnIndex, reference.Book, preferred);

        if (columnIndex <= 0)
        {
            _book = reference.Book;
            _chapter = reference.Chapter;
            _fromVerse = null;
            _toVerse = null;
        }
        else
        {
            _freeBooks[columnIndex] = reference.Book;
            _freeChapters[columnIndex] = reference.Chapter;
        }

        Reload();
        ColumnVerseLocate?.Invoke(this, (columnIndex, reference.FromVerse ?? 0));
    }

    /// <summary>
    /// 跳轉時沿用來源的版本（例如搜尋用英文以諾，跳過去仍看英文），
    /// 但只在這個版本真的有這卷書時才換，避免把欄位設成讀起來空白的譯本。
    /// </summary>
    private void PreferEdition(int columnIndex, BibleBook book, BibleVersion? preferred)
    {
        if (preferred is null) return;
        if (!BibleRepository.VersionsFor(book).Any(version => version.Code == preferred.Code)) return;
        if (columnIndex < 0 || columnIndex >= _columns.Count) return;

        _columns[columnIndex].SetVersionQuiet(preferred);
        StoreColumnVersion(columnIndex, preferred);
    }

    /// <summary>把一個標記從清單與存檔裡移除（面板列右端的 ×）。</summary>
    public void RemoveMark(MarkRow? row)
    {
        if (row is null) return;

        if (row.IsSpan)
        {
            if (!_spans.Remove(row.Id)) return;
        }
        else if (!_marks.Remove(row.Reference)) return;

        ApplyMarks();
        RebuildMarkRows();
    }

    /// <summary>把某一欄的某一節標成分類 1–20；level 0 表示取消那一節的標記。</summary>
    public void SetMarkAt(int columnIndex, string label, int level)
    {
        var column = ColumnAt(columnIndex);
        if (column is null || string.IsNullOrEmpty(label)) return;

        var key = MarkKey(column, label);
        if (level <= 0)
        {
            if (!_marks.Remove(key)) return;
        }
        else
        {
            _marks[key] = (Math.Clamp(level, 1, MarkCategoryCount), MarkTextOf(columnIndex, label));
        }

        ApplyMarks();
        RebuildMarkRows();
    }

    /// <summary>
    /// 把某一欄某一節裡選取的那幾個字標成分類 1–20（方案 A：同色系加深＋底線）。
    /// 字詞分譯本，只套在這一欄目前的譯文上；同一段重疊的舊標記由新標記取代。
    /// start／length 是相對這一節的全文（<see cref="SelectableVerse.TryGetSelectionRange"/> 的結果）。
    /// </summary>
    public bool SetMarkSpan(int columnIndex, string label, int start, int length, int level)
    {
        var column = ColumnAt(columnIndex);
        if (column is null || string.IsNullOrEmpty(label) || level <= 0) return false;

        var text = MarkTextOf(columnIndex, label);
        if (text.Length == 0) return false;

        start = Math.Clamp(start, 0, text.Length);
        length = Math.Clamp(length, 0, text.Length - start);
        if (length <= 0) return false;

        var reference = MarkKey(column, label);
        var version = column.Version.Code;

        // 同一節、同一譯本、跟新範圍重疊的舊標記先移除：一段文字只留一個分類。
        foreach (var old in _spans.Values.ToList())
        {
            if (old.Version != version || old.Reference != reference) continue;
            if (MarkSpanLocator.Locate(text, old.Text, old.Start) is not { } at) continue;
            if (!MarkSpanLocator.Overlaps(start, length, at.Start, at.Length)) continue;

            _spans.Remove(SpanKey(old));
        }

        var span = new MarkSpanEntry(
            reference,
            version,
            text.Substring(start, length),
            Math.Clamp(level, 1, MarkCategoryCount),
            start);

        _spans[SpanKey(span)] = span;
        ApplyMarks();
        RebuildMarkRows();
        return true;
    }

    /// <summary>這一節目前有哪些字詞標記；找不到文字（標記過但經文換了）就略過，不亂畫。</summary>
    private IReadOnlyList<VerseSpan> SpansFor(int columnIndex, string label, string text)
    {
        if (_spans.Count == 0) return [];

        var column = ColumnAt(columnIndex);
        if (column is null) return [];

        var reference = MarkKey(column, label);
        var version = column.Version.Code;
        List<VerseSpan>? spans = null;

        foreach (var span in _spans.Values)
        {
            if (span.Version != version || span.Reference != reference) continue;
            if (MarkSpanLocator.Locate(text, span.Text, span.Start) is not { } at) continue;

            (spans ??= []).Add(new VerseSpan(at.Start, at.Length, span.Level));
        }

        return spans ?? (IReadOnlyList<VerseSpan>)[];
    }

    /// <summary>這一節（這個譯本）有沒有任何文字標記；右鍵沒選取時要決定「取消文字標記」能不能按。</summary>
    public bool HasAnyMarkSpan(int columnIndex, string label)
    {
        var column = ColumnAt(columnIndex);
        if (column is null || _spans.Count == 0) return false;

        var reference = MarkKey(column, label);
        var version = column.Version.Code;
        return _spans.Values.Any(span => span.Version == version && span.Reference == reference);
    }

    /// <summary>清掉這一節（這個譯本）的所有文字標記。</summary>
    public bool ClearMarkSpansAt(int columnIndex, string label)
    {
        var column = ColumnAt(columnIndex);
        if (column is null || _spans.Count == 0) return false;

        var reference = MarkKey(column, label);
        var version = column.Version.Code;
        var removed = false;

        foreach (var span in _spans.Values
                     .Where(span => span.Version == version && span.Reference == reference)
                     .ToList())
        {
            removed |= _spans.Remove(SpanKey(span));
        }

        if (!removed) return false;

        ApplyMarks();
        RebuildMarkRows();
        return true;
    }

    /// <summary>這段選取裡有沒有已存的文字標記；右鍵要決定「取消文字標記」能不能按。</summary>
    public bool HasMarkSpanAt(int columnIndex, string label, int start, int length)
    {
        var column = ColumnAt(columnIndex);
        if (column is null || _spans.Count == 0) return false;

        var text = MarkTextOf(columnIndex, label);
        if (text.Length == 0) return false;

        var reference = MarkKey(column, label);
        var version = column.Version.Code;

        foreach (var span in _spans.Values)
        {
            if (span.Version != version || span.Reference != reference) continue;
            if (MarkSpanLocator.Locate(text, span.Text, span.Start) is not { } at) continue;
            if (MarkSpanLocator.Overlaps(start, length, at.Start, at.Length)) return true;
        }

        return false;
    }

    /// <summary>取消與這段選取重疊的字詞標記（右鍵「取消文字標記」用）。</summary>
    public bool ClearMarkSpan(int columnIndex, string label, int start, int length)
    {
        var column = ColumnAt(columnIndex);
        if (column is null) return false;

        var text = MarkTextOf(columnIndex, label);
        if (text.Length == 0) return false;

        var reference = MarkKey(column, label);
        var version = column.Version.Code;
        var removed = false;

        foreach (var span in _spans.Values.ToList())
        {
            if (span.Version != version || span.Reference != reference) continue;
            if (MarkSpanLocator.Locate(text, span.Text, span.Start) is not { } at) continue;
            if (!MarkSpanLocator.Overlaps(start, length, at.Start, at.Length)) continue;

            removed |= _spans.Remove(SpanKey(span));
        }

        if (!removed) return false;

        ApplyMarks();
        RebuildMarkRows();
        return true;
    }

    /// <summary>從查詢結果直接標記那一節；文字就用查詢結果帶的，不必回頭讀經文。</summary>
    public void SetMarkAt(SearchHit hit, int level)
    {
        var key = $"{hit.Book.Name} {hit.Chapter}:{hit.Label}";
        if (level <= 0)
        {
            if (!_marks.Remove(key)) return;
        }
        else
        {
            _marks[key] = (Math.Clamp(level, 1, MarkCategoryCount), hit.Text);
        }

        ApplyMarks();
        RebuildMarkRows();
    }

    /// <summary>那一節目前的標記層級；0 表示沒有。</summary>
    public int MarkLevelAt(int columnIndex, string label)
    {
        var column = ColumnAt(columnIndex);
        if (column is null) return 0;
        return _marks.TryGetValue(MarkKey(column, label), out var mark) ? mark.Level : 0;
    }

    /// <summary>某個參照字串（「書名 章:節」）目前的標記層級；查詢結果列用。</summary>
    private int MarkLevelOf(string reference) =>
        _marks.TryGetValue(reference, out var mark) ? mark.Level : 0;

    /// <summary>把某一欄目前這一章標成分類 1–20；level 0 表示取消整章標記。</summary>
    public void SetChapterMark(int columnIndex, int level)
    {
        var column = ColumnAt(columnIndex);
        if (column is null) return;

        var key = ChapterMarkKey(column.BookName, column.Chapter);
        if (level <= 0)
        {
            if (!_marks.Remove(key)) return;
        }
        else
        {
            _marks[key] = (Math.Clamp(level, 1, MarkCategoryCount), string.Empty);
        }

        // 章標記不上經文，所以只重生清單與章號表。
        RebuildMarkRows();
    }

    /// <summary>某一卷某一章的章標記層級；0 表示沒有。</summary>
    public int ChapterMarkLevelAt(BibleBook book, int chapter)
    {
        if (chapter <= 0) return 0;
        return _marks.TryGetValue(ChapterMarkKey(book.Name, chapter), out var mark) ? mark.Level : 0;
    }

    private static string MarkKey(VerseColumn column, string label) =>
        $"{column.BookName} {column.Chapter}:{label}";

    private static string ChapterMarkKey(string bookName, int chapter) => $"{bookName} {chapter}";

    private string MarkTextOf(int columnIndex, string label)
    {
        var column = ColumnAt(columnIndex);
        if (column is null) return string.Empty;
        if (_mode == ReadingMode.Free)
            return column.Lines.FirstOrDefault(line => line.Label == label)?.Text ?? string.Empty;

        // BibleVerse 是值型別，FirstOrDefault 不會回 null，不能接 ?.
        foreach (var verse in column.Verses)
            if (verse.Label == label) return verse.Text;

        return string.Empty;
    }

    /// <summary>把層級貼到目前顯示的每一格／每一行（換頁、換譯本、換模式都要重貼）。</summary>
    private void ApplyMarks()
    {
        foreach (var row in Rows)
            foreach (var cell in row.Cells)
            {
                cell.MarkLevel = MarkLevelAt(cell.Column, cell.Label);
                cell.Highlights = SpansFor(cell.Column, cell.Label, cell.Text);
            }

        foreach (var column in _columns)
            foreach (var line in column.Lines)
            {
                line.MarkLevel = MarkLevelAt(column.Index, line.Label);
                line.Highlights = SpansFor(column.Index, line.Label, line.Text);
            }
    }

    private void RebuildMarkRows()
    {
        // 三種型態全不勾＝全部顯示：跟 20 顆分類一樣，預設不必先勾滿才有東西看。
        var showAllTypes = !ShowChapterMarks && !ShowVerseMarks && !ShowSpanMarks;

        MarkRows = _marks
            .Where(mark => IsMarkLevelVisible(mark.Value.Level))
            .Where(mark => showAllTypes || (mark.Key.Contains(':') ? ShowVerseMarks : ShowChapterMarks))
            .Select(mark => new MarkRow(
                mark.Key,
                mark.Value.Level,
                ResolveMarkText(mark.Key, mark.Value.Text),
                MarkCategoryName(mark.Value.Level)))
            .Concat(_spans.Values
                .Where(span => (showAllTypes || ShowSpanMarks) && IsMarkLevelVisible(span.Level))
                .Select(span => new MarkRow(
                    span.Reference,
                    span.Level,
                    ResolveMarkText(span.Reference, string.Empty, span.Version),
                    MarkCategoryName(span.Level))
                {
                    Id = SpanKey(span),
                    Span = span.Text,
                    Version = span.Version,
                    SpanStart = span.Start,
                }))
            .OrderBy(row => MarkOrder(row.Reference))
            .ToList();

        OnPropertyChanged(nameof(MarkRows));
        OnPropertyChanged(nameof(MarkCount));
        OnPropertyChanged(nameof(MarkCountLabel));
        OnPropertyChanged(nameof(HasMarks));
        OnPropertyChanged(nameof(MarkCountText));
        OnPropertyChanged(nameof(MarkButtonText));
        OnPropertyChanged(nameof(ChapterMarkCount));
        OnPropertyChanged(nameof(VerseMarkCount));
        OnPropertyChanged(nameof(SpanMarkCount));

        // 分類名稱後面的筆數：面板一開就知道哪一類有東西，不必先點進去看。
        for (var level = 1; level <= MarkCategoryCount; level++)
        {
            var total = _marks.Values.Count(mark => mark.Level == level) +
                        _spans.Values.Count(span => span.Level == level);
            _markCategories[level - 1].SetCount(total);
        }

        // 章標記會畫在「選章」的章號表上，清單一變就讓章號表跟著重算。
        IndexChapters = BuildChapters(IndexBook);

        // 查詢結果列也帶著標記層級（底色），標記一改就重算一次，
        // 不然面板裡標好的那一節，回到結果清單還看不到記號。
        if (_searchHits.Count > 0)
            SearchHits = _searchHits.Select(row => row with { MarkLevel = MarkLevelOf(row.Reference) }).ToList();

        // 舊標記沒存經文的，補字丟到背景；面板先開起來，不要卡在讀檔。
        ResolveMarkTextInBackground(MarkRows);
    }

    /// <summary>面板標頭的總筆數；不隨過濾變動，後面開關才不會被字數擠移。</summary>
    public string MarkCountLabel => $"（{_marks.Count + _spans.Count} 筆）";

    /// <summary>
    /// 面板要顯示的經文：標記時已存下就直接用；舊設定檔沒有存字的，先看看有沒有補過，
    /// 真的沒有才留空，交給背景補（見 ResolveMarkTextInBackground）。
    /// 整章標記不讀經文，面板上的經文欄留空。
    /// </summary>
    private string ResolveMarkText(string reference, string saved, string? versionCode = null)
    {
        if (!string.IsNullOrWhiteSpace(saved)) return saved;

        // 章標記沒有單一節的經文，面板上留空（不寫「整章」，參照本身已看得出來）。
        if (!reference.Contains(':')) return string.Empty;

        // 之前補過就別再讀一次檔；每筆依自己的書卷挑可用版本（次經不能用正典譯本讀）。
        // 文字標記分譯本，要照它自己的版本補字，不然「神」會拿到上帝版的句子而對不上。
        if (versionCode is { Length: > 0 } code) return CachedMarkText(code, reference);

        var version = MarkTextVersion(reference);
        return _markTextCache.TryGetValue(MarkTextCacheKey(version.Code, reference), out var cached)
            ? cached
            : string.Empty;
    }

    private string CachedMarkText(string versionCode, string reference) =>
        _markTextCache.TryGetValue(MarkTextCacheKey(versionCode, reference), out var cached)
            ? cached
            : string.Empty;

    /// <summary>標記的書卷要用哪個版本補經文：目前左欄可用就沿用，否則該書卷的第一個版本。</summary>
    private BibleVersion MarkTextVersion(string reference)
    {
        if (BibleReference.TryParse(reference) is not { } parsed) return _leftVersion;

        var available = BibleRepository.VersionsFor(parsed.Book);
        if (available.Count == 0) return _leftVersion;

        return available.FirstOrDefault(version => version.Code == _leftVersion.Code) ?? available[0];
    }

    /// <summary>補過字的快取；鑰匙是「譯本｜書名 章:節」。</summary>
    private readonly Dictionary<string, string> _markTextCache = [];

    private static string MarkTextCacheKey(string versionCode, string reference) => $"{versionCode}|{reference}";

    /// <summary>
    /// 舊設定檔的標記沒有存經文：面板先用空白開起來，再到背景把文字補上。
    /// 以前是在 UI 執行緒直接讀檔（解析一整卷要幾百毫秒），所以第一次開某一欄、
    /// 或換到另一個譯本那一欄，面板會卡住好幾秒；第二次因為卷快取還在才變快。
    /// 現在只有第一次真的讀檔，補完也快取起來，之後開哪一欄都一樣快。
    /// </summary>
    private void ResolveMarkTextInBackground(IReadOnlyList<MarkRow> rows)
    {
        if (_repository is null) return;

        var missing = rows
            .Where(row => !row.IsChapter && string.IsNullOrEmpty(row.Text))
            .Select(row => (
                row.Reference,
                // 文字標記分譯本：用它自己的版本補字；整節標記沿用目前左欄的版本。
                Version: row.IsSpan
                    ? BibleRepository.FindVersion(row.Version)
                    : MarkTextVersion(row.Reference)))
            .Where(job => job.Version is not null)
            .Select(job => (job.Reference, Version: job.Version!))
            .Distinct()
            .Where(job => !_markTextCache.ContainsKey(MarkTextCacheKey(job.Version.Code, job.Reference)))
            .ToList();

        if (missing.Count == 0) return;

        var repository = _repository;

        _ = Task.Run(() =>
        {
            var resolved = new Dictionary<string, string>();

            foreach (var job in missing)
            {
                if (BibleReference.TryParse(job.Reference) is not { } parsed) continue;

                var verses = repository.Read(job.Version.Code, parsed);
                if (verses.Count == 0) continue;

                var key = MarkTextCacheKey(job.Version.Code, job.Reference);
                resolved[key] = string.Join(" ", verses.Select(verse => verse.Text));
            }

            if (resolved.Count == 0) return;

            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var pair in resolved) _markTextCache[pair.Key] = pair.Value;

                // 只有「這個譯本的這一節」才吃到這個字，兩個譯本的同節文字才不會互相蓋掉。
                MarkRows = MarkRows
                    .Select(row =>
                    {
                        var version = row.IsSpan
                            ? BibleRepository.FindVersion(row.Version)
                            : MarkTextVersion(row.Reference);
                        if (version is null) return row;

                        return resolved.TryGetValue(MarkTextCacheKey(version.Code, row.Reference), out var text)
                            ? row with { Text = text }
                            : row;
                    })
                    .ToList();

                OnPropertyChanged(nameof(MarkRows));
            }));
        });
    }

    /// <summary>正典順序：先卷、再章、再節（面板照這個排）。</summary>
    private static int MarkOrder(string reference)
    {
        var parsed = BibleReference.TryParse(reference);
        if (parsed is null) return int.MaxValue;
        var book = BibleBooks.IndexOf(parsed.Book);
        return (book < 0 ? BibleBooks.Everything.Count : book) * 100_000 + parsed.Chapter * 1_000 + (parsed.FromVerse ?? 0);
    }

    // ── 頁籤 ─────────────────────────────────────────────────

    /// <summary>開著的閱讀頁籤；畫面只讀標題與選取狀態。</summary>
    public ObservableCollection<ReadingTab> Tabs { get; } = [];

    /// <summary>目前讀的那一頁；畫面在切頁籤前把各欄看到哪一節寫回這裡。</summary>
    public ReadingTab? ActiveTab =>
        _activeTabIndex >= 0 && _activeTabIndex < Tabs.Count ? Tabs[_activeTabIndex] : null;

    /// <summary>
    /// 下一次載入要對齊的節（頁籤記住的各欄位置）；由 <see cref="RestoreTab"/> 設定，
    /// 畫面在 <c>OnContentReset</c> 用完就清掉。切頁籤時第一輪就捲到定位，不會先畫頂端再跳。
    /// </summary>
    public IReadOnlyList<int>? PendingScrollVerses { get; set; }

    /// <summary>切到另一個頁籤：先把目前這頁的位置收好，再換過去。</summary>
    public void ActivateTab(ReadingTab tab)
    {
        // 點頁籤就是要看那一頁：查詢／標記蓋版先收起來（連點目前這一頁也一樣）。
        CloseSearch();
        CloseMarkPanel();

        var index = Tabs.IndexOf(tab);
        if (index < 0 || index == _activeTabIndex) return;

        SyncActiveTab();
        Tabs[_activeTabIndex].IsActive = false;
        _activeTabIndex = index;
        tab.IsActive = true;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        RestoreTab(tab);
        watch.Stop();
        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_TIMING") == "1")
        {
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(System.IO.Path.GetTempPath(), "likej-timing.log"),
                $"ActivateTab {watch.Elapsed.TotalMilliseconds:F1} ms\n");
        }
    }

    /// <summary>開一個新頁籤，從目前這一頁的位置開始查。</summary>
    public void AddTab()
    {
        var tab = new ReadingTab();
        CaptureInto(tab);

        Tabs.Insert(_activeTabIndex + 1, tab);
        Tabs[_activeTabIndex].IsActive = false;
        _activeTabIndex++;
        tab.IsActive = true;
        UpdateCloseFlags();
    }

    /// <summary>
    /// 拖曳調整頁籤順序。<paramref name="insertIndex"/> 是「插到第幾個位置」（0…Count），
    /// 不是移動後的索引；往右搬時要自己扣掉被搬走的那一格。目前讀的那一頁用物件認，
    /// 搬完仍停在同一頁，內容不重載。
    /// </summary>
    public void MoveTab(ReadingTab tab, int insertIndex)
    {
        var from = Tabs.IndexOf(tab);
        if (from < 0) return;

        insertIndex = Math.Clamp(insertIndex, 0, Tabs.Count);
        var to = insertIndex > from ? insertIndex - 1 : insertIndex;
        if (to == from) return;

        var active = _activeTabIndex >= 0 && _activeTabIndex < Tabs.Count ? Tabs[_activeTabIndex] : null;
        Tabs.Move(from, to);
        if (active is not null) _activeTabIndex = Tabs.IndexOf(active);
    }

    /// <summary>關掉一個頁籤；關的是目前這頁就改讀右邊那一頁，沒有就讀左邊。</summary>
    public void CloseTab(ReadingTab tab)
    {
        if (Tabs.Count <= 1) return;

        var index = Tabs.IndexOf(tab);
        if (index < 0) return;

        var wasActive = index == _activeTabIndex;
        Tabs.RemoveAt(index);

        if (wasActive)
        {
            _activeTabIndex = Math.Min(index, Tabs.Count - 1);
            Tabs[_activeTabIndex].IsActive = true;
            RestoreTab(Tabs[_activeTabIndex]);
        }
        else if (index < _activeTabIndex)
        {
            _activeTabIndex--;
        }

        UpdateCloseFlags();
    }

    /// <summary>把目前的位置寫回正在讀的那個頁籤。</summary>
    private void SyncActiveTab()
    {
        if (_activeTabIndex >= 0 && _activeTabIndex < Tabs.Count) CaptureInto(Tabs[_activeTabIndex]);
    }

    private void CaptureInto(ReadingTab tab)
    {
        tab.Reference = CurrentReferenceText;
        tab.LeftVersion = _leftVersion.Code;
        tab.RightVersion = _rightVersion.Code;
        tab.Mode = ModeCode();
        tab.ColumnCount = _columnCount;
        tab.Versions = _columns.Select(column => column.Version.Code).ToList();
        tab.References = _columns
            .Select(column => column.Book is null
                ? string.Empty
                : new BibleReference(column.Book, column.Chapter, null, null).Display)
            .ToList();
        // 舊欄位留著，舊版程式與舊檔才讀得懂。
        tab.RightReference = tab.References.Count > 1 ? tab.References[1] : null;
        tab.Title = BuildTabTitle();
    }

    /// <summary>頁籤上只放讀得到的位置；自由對照時每一欄都寫，方便分辨。</summary>
    private string BuildTabTitle()
    {
        if (string.IsNullOrEmpty(CurrentReferenceText)) return "新頁籤";
        if (!IsFreeCompare) return CurrentReferenceText;

        var parts = _columns
            .Where(column => column.Book is not null)
            .Select(column => $"{column.BookName} {column.Chapter}")
            .GroupBy(text => text, StringComparer.Ordinal)
            .Select(group => group.Count() > 1 ? $"{group.Key} ×{group.Count()}" : group.Key)
            .ToList();
        return parts.Count > 0 ? string.Join(" ╱ ", parts) : CurrentReferenceText;
    }

    private static ReadingTab FromSavedTab(TabSettings settings) => new()
    {
        Reference = settings.Reference,
        LeftVersion = settings.LeftVersion,
        RightVersion = settings.RightVersion,
        Mode = settings.Mode,
        RightReference = settings.RightReference,
        ColumnCount = settings.ColumnCount,
        Versions = settings.Versions,
        References = settings.References,
    };

    private void UpdateCloseFlags()
    {
        var canClose = Tabs.Count > 1;
        foreach (var tab in Tabs) tab.CanClose = canClose;
    }

    /// <summary>把頁籤存的位置搬進現在這份狀態（不重新載入）。</summary>
    private void ApplyTabFields(ReadingTab tab)
    {
        var versions = tab.Versions ?? [];
        _leftVersion = FindVersion(versions.Count > 0 ? versions[0] : tab.LeftVersion) ?? DefaultVersion("ttvhl2021");
        _rightVersion = FindVersion(versions.Count > 1 ? versions[1] : tab.RightVersion) ?? DefaultVersion("rcuv");
        _thirdVersion = FindVersion(versions.Count > 2 ? versions[2] : null) ?? DefaultVersion("rcuv1");
        _fourthVersion = FindVersion(versions.Count > 3 ? versions[3] : null) ?? DefaultVersion("tcv2019");

        ApplyModeCode(tab.Mode);
        if (tab.ColumnCount is { } savedCount) _columnCount = Math.Clamp(savedCount, 1, 4);

        var references = tab.References ?? [];
        var main = BibleReference.TryParse(references.Count > 0 ? references[0] : tab.Reference)
                   ?? BibleReference.TryParse(DefaultReference)!;

        _book = main.Book;
        _chapter = main.Chapter;
        _fromVerse = main.FromVerse;
        _toVerse = main.ToVerse;

        // 自由對照每一欄各自的位置；舊檔只有右欄那一個。
        for (var index = 1; index < 4; index++)
        {
            var reference = BibleReference.TryParse(index < references.Count ? references[index] : null)
                            ?? (index == 1 ? BibleReference.TryParse(tab.RightReference) : null);
            _freeBooks[index] = reference?.Book ?? main.Book;
            _freeChapters[index] = reference?.Chapter ?? main.Chapter;
        }

        RebuildColumns();
    }

    /// <summary>切換頁籤用：搬入位置、通知所有相依屬性，再重讀經文。</summary>
    private void RestoreTab(ReadingTab tab)
    {
        ApplyTabFields(tab);
        PendingScrollVerses = tab.Verses;

        OnPropertyChanged(nameof(LeftVersion));
        OnPropertyChanged(nameof(RightVersion));
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(IsComparing));
        OnPropertyChanged(nameof(IsSingleColumn));
        OnPropertyChanged(nameof(IsTwoColumns));
        OnPropertyChanged(nameof(IsFreeCompare));
        OnPropertyChanged(nameof(IsTripleColumns));
        OnPropertyChanged(nameof(IsQuadColumns));
        OnPropertyChanged(nameof(ShowVerseRange));
        OnPropertyChanged(nameof(IndexTitleText));

        CloseIndex();
        Reload();
    }

    /// <summary>頁籤存讀法；欄數另外存，不受讀法影響。</summary>
    private string ModeCode() => _mode == ReadingMode.Free ? "free" : "compare";

    private void ApplyModeCode(string? mode)
    {
        switch (mode)
        {
            case "free":
                _mode = ReadingMode.Free;
                _columnCount = 2;
                break;
            // 舊檔：單欄、三欄、四欄對照寫在讀法裡，讀進來換成「讀法＋欄數」。
            case "single":
                _mode = ReadingMode.Compare;
                _columnCount = 1;
                break;
            case "compare3":
                _mode = ReadingMode.Compare;
                _columnCount = 3;
                break;
            case "compare4":
                _mode = ReadingMode.Compare;
                _columnCount = 4;
                break;
            default:
                _mode = ReadingMode.Compare;
                _columnCount = 2;
                break;
        }
    }

    // ── 目前卷章 ─────────────────────────────────────────────

    public string BookName => _book?.Name ?? "聖經";

    public string ChapterText => _book is null ? string.Empty : $"第 {_chapter} 章";

    /// <summary>只顯示節範圍；整章閱讀時留白，不重複「第 N 章」。</summary>
    public string VerseRangeText => (_fromVerse, _toVerse) switch
    {
        (null, _) => string.Empty,
        (var from, null) => $"第 {from} 節",
        (var from, var to) when from == to => $"第 {from} 節",
        (var from, var to) => $"{from}–{to} 節",
    };

    /// <summary>是否已成功載入過一段參照；false 時標頭只留品牌與導覽。</summary>
    public bool ShowReference => _book is not null;

    public bool CanPreviousChapter => _book is not null && BibleBooks.Previous(_book, _chapter) is not null;

    public bool CanNextChapter => _book is not null && BibleBooks.Next(_book, _chapter) is not null;

    // ── 各欄自己的位置（自由對照） ────────────────────────────

    /// <summary>第 index 欄讀的卷；第 0 欄就是主參照。對照模式各欄共用卷章。</summary>
    private BibleBook? ColumnBook(int index) =>
        index <= 0 || _mode != ReadingMode.Free ? _book : _freeBooks[index];

    /// <summary>第 index 欄讀的章；對照模式各欄共用卷章。</summary>
    private int ColumnChapter(int index) =>
        index <= 0 || _mode != ReadingMode.Free ? _chapter : _freeChapters[index];

    /// <summary>某一欄翻章；對照時只有第 1 欄有卷章列（各欄共用位置），自由對照每欄各自翻。</summary>
    public void StepColumnChapter(int index, int delta)
    {
        if (index is < 0 or > 3) return;
        if (index > 0 && _mode != ReadingMode.Free) return;

        var book = ColumnBook(index);
        if (book is null) return;

        var target = delta < 0
            ? BibleBooks.Previous(book, ColumnChapter(index))
            : BibleBooks.Next(book, ColumnChapter(index));

        if (target is null) return;

        if (index == 0)
        {
            _book = target.Value.Book;
            _chapter = target.Value.Chapter;
            _fromVerse = null;
            _toVerse = null;
        }
        else
        {
            _freeBooks[index] = target.Value.Book;
            _freeChapters[index] = target.Value.Chapter;
        }

        Reload();

        // 自由對照：只有「換章的那一欄」回到第一節，其他欄留在原位。
        // 一般換章是整段換掉，Reload 會要求全部回第一節；這裡再補一次，只捲動這一欄。
        if (_mode == ReadingMode.Free)
            ColumnVerseLocate?.Invoke(this, (index, 1));
    }

    // ── 狀態與內容 ───────────────────────────────────────────

    public string StatusText
    {
        get => _statusText;
        private set { if (_statusText == value) return; _statusText = value; OnPropertyChanged(); }
    }

    public bool HasError
    {
        get => _hasError;
        private set { if (_hasError == value) return; _hasError = value; OnPropertyChanged(); }
    }

    public bool IsEmpty
    {
        get => _isEmpty;
        private set { if (_isEmpty == value) return; _isEmpty = value; OnPropertyChanged(); }
    }

    /// <summary>空狀態的一句話，依失敗原因不同：輸入錯、資料缺、或這段沒有內容。</summary>
    public string EmptyHint
    {
        get => _emptyHint;
        private set { if (_emptyHint == value) return; _emptyHint = value; OnPropertyChanged(); }
    }

    public string EmptyTitle
    {
        get => _emptyTitle;
        private set { if (_emptyTitle == value) return; _emptyTitle = value; OnPropertyChanged(); }
    }

    /// <summary>逐節對照列；各欄由同一個 ItemsControl 呈現，節號才會同高。</summary>
    public IReadOnlyList<VerseRowView> Rows
    {
        get => _rows;
        private set { _rows = value; OnPropertyChanged(); }
    }

    // ── 整節選取與複製 ───────────────────────────────────────
    // 每一欄各有一份選取：切換某一欄的譯本、或自由對照各看不同章時，
    // 別的欄已經選好的節不會被清掉（使用者：「不要點選不同版本時就自動取消其它版本的選取」）。

    private readonly Dictionary<int, SortedSet<int>> _selectedVerses = [];
    private readonly Dictionary<int, int> _selectionAnchors = [];

    /// <summary>有沒有「整節」選取（和 RichTextBox 內的字元選取無關）。</summary>
    public bool HasSelection => _selectedVerses.Count > 0;

    /// <summary>狀態列用：「已選 3 節」；跨兩欄以上時補上欄數。</summary>
    public string SelectionSummary
    {
        get
        {
            if (!HasSelection) return string.Empty;

            var total = _selectedVerses.Values.Sum(set => set.Count);
            return _selectedVerses.Count > 1
                ? $"已選 {total} 節（{_selectedVerses.Count} 欄）"
                : $"已選 {total} 節";
        }
    }

    /// <summary>
    /// 點節號就把那一節加進「那一欄」的選取，再點同一節就取消（toggle）——所以可以只挑 1、4、5 節。
    /// Shift 點同一欄另一節，會把「起點到那一節」整段加進來（原本已選的不會被清掉）。
    /// 點別的欄是在那一欄另開一份選取，原本那一欄的選取留著。
    /// </summary>
    public void SelectVerse(int column, int verse, bool extend)
    {
        if (verse <= 0 || column < 0) return;

        if (!_selectedVerses.TryGetValue(column, out var selected))
        {
            selected = [];
            _selectedVerses[column] = selected;
        }

        var anchor = _selectionAnchors.TryGetValue(column, out var value) ? value : 0;

        if (extend && anchor > 0)
        {
            for (var number = Math.Min(anchor, verse); number <= Math.Max(anchor, verse); number++)
                selected.Add(number);

            _selectionAnchors[column] = verse;
        }
        else if (!selected.Remove(verse))
        {
            selected.Add(verse);
            _selectionAnchors[column] = verse;
        }
        else if (selected.Count == 0)
        {
            _selectedVerses.Remove(column);
            _selectionAnchors.Remove(column);
        }

        ApplySelection();
    }

    public void ClearSelection()
    {
        if (!HasSelection) return;

        _selectedVerses.Clear();
        _selectionAnchors.Clear();
        ApplySelection();
    }

    /// <summary>只取消那一欄的選取，其他欄不動（多版本並排時常要留下某一版本）。</summary>
    public void ClearSelection(int columnIndex)
    {
        if (!_selectedVerses.Remove(columnIndex)) return;

        _selectionAnchors.Remove(columnIndex);
        ApplySelection();
    }

    /// <summary>選取的那些節（先依欄、再依節號排序）；多欄一起選時會全部回傳。</summary>
    public IReadOnlyList<VerseCell> SelectedCells() =>
        Rows
            .SelectMany(row => row.Cells)
            .Where(cell => _selectedVerses.TryGetValue(cell.Column, out var set) && set.Contains(cell.Verse))
            .OrderBy(cell => cell.Column)
            .ThenBy(cell => cell.Verse)
            .ToList();

    /// <summary>選了幾節（含自由對照那種沒有 <see cref="VerseCell"/> 的欄）。</summary>
    public int SelectionCount => _selectedVerses.Values.Sum(set => set.Count);

    private void ApplySelection()
    {
        var cells = new HashSet<VerseCell>(SelectedCells());

        foreach (var cell in Rows.SelectMany(row => row.Cells)) cell.IsSelected = cells.Contains(cell);

        // 自由對照的每一欄是獨立的行物件，選取狀態直接寫在行上。
        foreach (var column in _columns)
        {
            var selected = _selectedVerses.TryGetValue(column.Index, out var set) ? set : null;
            foreach (var line in column.Lines) line.IsSelected = selected?.Contains(line.Verse) ?? false;
        }

        // 選取範圍改了、但節點物件沒重畫（例如 Shift 點到別列）時，靠這兩個通知更新狀態列。
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionSummary));
    }

    /// <summary>這一節的文字；withReference 會在前面加「書名 章:節」。</summary>
    public string CopyCell(VerseCell cell, bool withReference)
    {
        var column = ColumnAt(cell.Column);
        return BibleCopy.Verse(
            column?.BookName ?? BookName,
            column?.Chapter ?? _chapter,
            cell.Label,
            cell.Text,
            withReference,
            column?.Version.Name);
    }

    /// <summary>選取的整段（一節一行）；跨欄時每一欄自成一段，中間空一行。</summary>
    public string CopySelection(bool withReference)
    {
        if (!HasSelection) return string.Empty;

        var blocks = new List<string>();
        // 一次複製多節、或多欄時，每一段都要標上譯本：同卷同章的譯文差異只有文字，
        // 貼出去沒有版本名就分不出來是哪一版（只複製單節時不加，避免噪音）。
        var multi = _selectedVerses.Values.Sum(set => set.Count) > 1;

        foreach (var pair in _selectedVerses.OrderBy(pair => pair.Key))
        {
            var column = ColumnAt(pair.Key);
            if (column is null) continue;

            var verses = SelectedVersesIn(pair.Key, pair.Value);
            if (verses.Count == 0) continue;

            blocks.Add(BibleCopy.Verses(column.BookName, column.Chapter, verses, withReference,
                multi ? column.Version.Name : null));
        }

        return string.Join(Environment.NewLine + Environment.NewLine, blocks);
    }

    /// <summary>
    /// 那一欄被選取的節，依節號排序：對照模式從對齊後的列取，
    /// 自由對照那一欄沒有 <see cref="VerseCell"/>，從它自己的行取。
    /// </summary>
    private IReadOnlyList<(string Label, string Text)> SelectedVersesIn(int columnIndex, SortedSet<int> selected)
    {
        if (_mode == ReadingMode.Free)
        {
            var column = ColumnAt(columnIndex);
            if (column is null) return [];

            return column.Lines
                .Where(line => selected.Contains(line.Verse))
                .OrderBy(line => line.Verse)
                .Select(line => (line.Label, line.Text))
                .ToList();
        }

        return Rows
            .SelectMany(row => row.Cells)
            .Where(cell => cell.Column == columnIndex && selected.Contains(cell.Verse))
            .OrderBy(cell => cell.Verse)
            .Select(cell => (cell.Label, cell.Text))
            .ToList();
    }

    /// <summary>整章（目前譯本、目前的節範圍）。</summary>
    public string CopyChapter(int column, bool withReference)
    {
        var target = ColumnAt(column);
        if (target is null) return string.Empty;

        return BibleCopy.Verses(
            target.BookName,
            target.Chapter,
            target.Verses.Select(verse => (verse.Label, verse.Text)),
            withReference);
    }

    /// <summary>自由對照的單節：那一欄有自己的卷章。</summary>
    public string CopyLine(VerseColumn column, string label, string text, bool withReference) =>
        BibleCopy.Verse(column.BookName, column.Chapter, label, text, withReference, column.Version.Name);

    private VerseColumn? ColumnAt(int index) =>
        index >= 0 && index < _columns.Count ? _columns[index] : null;

    // ── 書卷索引 ─────────────────────────────────────────────

    public bool IsIndexOpen
    {
        get => _isIndexOpen;
        private set { if (_isIndexOpen == value) return; _isIndexOpen = value; OnPropertyChanged(); }
    }

    /// <summary>索引的第二步：選章；第一步是選卷。</summary>
    public bool IsChoosingChapter
    {
        get => _isChoosingChapter;
        private set
        {
            if (_isChoosingChapter == value) return;
            _isChoosingChapter = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IndexTitleText));
        }
    }

    public BibleBook IndexBook
    {
        get => _indexBook;
        set
        {
            if (value is null || value == _indexBook) return;
            _indexBook = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IndexBookChaptersText));
            IndexChapters = BuildChapters(value);
        }
    }

    /// <summary>索引第二步的副標，例如「共 50 章」。</summary>
    public string IndexBookChaptersText => $"共 {_indexBook.Chapters} 章";

    public IReadOnlyList<BookEntry> OldTestament
    {
        get => _oldTestament;
        private set { _oldTestament = value; OnPropertyChanged(); }
    }

    public IReadOnlyList<BookEntry> NewTestament
    {
        get => _newTestament;
        private set { _newTestament = value; OnPropertyChanged(); }
    }

    /// <summary>次經只有兩部作品，索引仍獨立一組，不要混進舊約。</summary>
    public IReadOnlyList<BookEntry> Deuterocanon
    {
        get => _deuterocanon;
        private set { _deuterocanon = value; OnPropertyChanged(); }
    }

    public IReadOnlyList<ChapterEntry> IndexChapters
    {
        get => _indexChapters;
        private set { _indexChapters = value; OnPropertyChanged(); }
    }

    // ── 搜尋 ─────────────────────────────────────────────────

    /// <summary>搜尋結果蓋在閱讀區上；查的是上方「搜尋版本」下拉選的譯本。</summary>
    public bool IsSearchOpen
    {
        get => _isSearchOpen;
        private set
        {
            if (_isSearchOpen == value) return;
            _isSearchOpen = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(QueryButtonText));
            OnPropertyChanged(nameof(QueryButtonTip));
        }
    }

    /// <summary>頂列的查詢按鈕：面板已經開著就變成「關閉」，再按一下收起來。</summary>
    public string QueryButtonText => IsSearchOpen ? "關閉查詢" : "查詢";

    public string QueryButtonTip => IsSearchOpen ? "收起查詢面板" : "輸入經文參照或字詞查詢";

    /// <summary>搜尋用的範圍（一個譯本或一整組次經）；跟閱讀欄的譯本分開，換了立刻用同一個字重查。</summary>
    public SearchScope SearchVersion
    {
        get => _searchVersion;
        set
        {
            if (value is null || value == _searchVersion) return;
            _searchVersion = value;
            OnPropertyChanged();
            if (_searchQuery.Length > 0) Search(_searchQuery);
        }
    }

    /// <summary>這次搜尋的字詞，結果列表用它標色。</summary>
    public string SearchQuery
    {
        get => _searchQuery;
        private set { if (_searchQuery == value) return; _searchQuery = value; OnPropertyChanged(); }
    }

    /// <summary>結果標題，例如「現代台語漢文（2021） · 12 筆」。</summary>
    public string SearchSummary
    {
        get => _searchSummary;
        private set { if (_searchSummary == value) return; _searchSummary = value; OnPropertyChanged(); }
    }

    public IReadOnlyList<SearchHitRow> SearchHits
    {
        get => _searchHits;
        private set { _searchHits = value; OnPropertyChanged(); }
    }

    /// <summary>關掉結果後上一批還留著：頂列的按鈕可以原樣開回來，不必重查。</summary>
    public bool HasSearchResults => _searchQuery.Length > 0;

    /// <summary>
    /// 最近查詢：面板還沒查之前列出來；最新的在最前面，畫面只讀。
    /// 每次讀都回一份新的清單——WPF 的 ItemsSource 看到同一個參考就不重建，
    /// 直接回 _recentQueries 會讓「新增／刪除／重排」都看不到。
    /// </summary>
    public IReadOnlyList<string> RecentQueries => _recentQueries.ToList();

    public bool HasRecentQueries => _recentQueries.Count > 0;

    /// <summary>「最近查詢」按鈕把清單叫回來；查完之後不至於回不去再挑一筆。</summary>
    public bool ShowSearchHits => HasSearchResults && !_isRecentListOpen;

    public bool ShowRecentList => HasRecentQueries && (!HasSearchResults || _isRecentListOpen);

    public void ToggleRecentList() => SetRecentListOpen(!_isRecentListOpen);

    /// <summary>面板標頭的「最近查詢」：永遠是「打開清單」，連點兩次也不會反而關掉。</summary>
    public void OpenRecentList()
    {
        if (!HasRecentQueries) return;
        SetRecentListOpen(true);
    }

    /// <summary>清單開著、又想回去看結果時用。</summary>
    public void ShowSearchResults() => SetRecentListOpen(false);

    private void SetRecentListOpen(bool open)
    {
        // 不可以因為狀態沒變就不通知：ShowSearchHits／ShowRecentList 是給 XAML 用的計算屬性，
        // 新查詢進來時 _isRecentListOpen 可能本來就是 false，少了通知畫面會一直停在「最近查詢」。
        _isRecentListOpen = open;
        OnPropertyChanged(nameof(ShowSearchHits));
        OnPropertyChanged(nameof(ShowRecentList));
    }

    /// <summary>清除最近查詢（只清這份清單，不動目前的結果）。</summary>
    public void ClearRecentQueries()
    {
        if (_recentQueries.Count == 0) return;

        _recentQueries.Clear();
        SetRecentListOpen(false);
        OnPropertyChanged(nameof(RecentQueries));
        OnPropertyChanged(nameof(HasRecentQueries));
    }

    /// <summary>刪掉清單裡的某一筆（誤按或不想留的），其他筆與目前的結果都不動。</summary>
    public void RemoveRecentQuery(string? query)
    {
        var text = (query ?? string.Empty).Trim();
        if (text.Length == 0) return;

        if (_recentQueries.RemoveAll(existing => string.Equals(existing, text, StringComparison.OrdinalIgnoreCase)) == 0)
            return;

        // 最後一筆被刪掉就沒有清單可看，狀態順便收回「沒有清單」。
        var empty = _recentQueries.Count == 0;
        if (empty) SetRecentListOpen(false);

        OnPropertyChanged(nameof(RecentQueries));
        OnPropertyChanged(nameof(HasRecentQueries));
        OnPropertyChanged(nameof(ShowRecentList));
        if (empty) OnPropertyChanged(nameof(ShowSearchHits));
    }

    /// <summary>
    /// 記一筆查詢：同一個字詞（忽略大小寫與前後空白）只留一筆，重查就搬到最前面；
    /// 超過 20 筆就丟掉最舊的。連參照也算查詢值，因為使用者就是從這裡回去找。
    /// </summary>
    private void RememberQuery(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0) return;

        _recentQueries.RemoveAll(existing => string.Equals(existing, trimmed, StringComparison.OrdinalIgnoreCase));
        _recentQueries.Insert(0, trimmed);

        if (_recentQueries.Count > MaxRecentQueries)
            _recentQueries.RemoveRange(MaxRecentQueries, _recentQueries.Count - MaxRecentQueries);

        OnPropertyChanged(nameof(RecentQueries));
        OnPropertyChanged(nameof(HasRecentQueries));
    }

    // ── 動作 ─────────────────────────────────────────────────

    /// <summary>查詢框按 Enter：看得懂就當參照跳過去，看不懂就當字詞搜尋內文。</summary>
    public void SubmitQuery(string? input)
    {
        var text = (input ?? string.Empty).Trim();
        if (text.Length == 0) return;

        // 不管最後是跳參照還是搜內文，都算一次查詢，記進最近 20 筆。
        RememberQuery(text);

        if (BibleReference.TryParse(text) is { } reference)
        {
            // 自由對照：面板是「帶入這一欄」開的，只換那一欄，右邊其他譯本留在原位。
            if (_queryPickColumn is { } column)
            {
                CloseSearch();
                LoadIntoColumn(column, reference);
                return;
            }

            // 參照查詢不留在面板：收起面板，直接看到閱讀區跳到那一章，
            // 也避免清單因為 RememberQuery 重排而看起來「跳回來」。
            CloseSearch();
            LoadReference(text);
            return;
        }

        Search(text);
    }

    /// <summary>頂列的「查詢」按鈕：開面板，游標放進輸入框；有沒有上一次的結果都開得起來。</summary>
    public void OpenQueryPanel()
    {
        CloseIndex();
        CloseMarkPanel();
        IsSearchOpen = true;
    }

    /// <summary>自由對照專用：某一欄右鍵「查詢並帶入這一欄」，選結果只換那一欄。</summary>
    public void OpenQueryPanelForColumn(int columnIndex)
    {
        if (!IsFreeCompare) return;

        CloseMarkPanel();
        _queryPickColumn = Math.Clamp(columnIndex, 0, _columns.Count - 1);
        OnPropertyChanged(nameof(IsQueryPicking));
        OnPropertyChanged(nameof(QueryPanelTitle));
        OpenQueryPanel();
    }

    /// <summary>查詢面板的標題：平常是「查詢」，自由對照帶入某一欄時改寫那一欄。</summary>
    public string QueryPanelTitle => _queryPickColumn is { } column ? $"查詢並帶入第 {column + 1} 欄" : "查詢";

    public bool IsQueryPicking => _queryPickColumn is not null;

    /// <summary>在搜尋版本裡找含這段字的節；結果蓋在閱讀區上。</summary>
    public void Search(string? query)
    {
        var text = (query ?? string.Empty).Trim();
        if (text.Length == 0) return;

        if (_repository is null)
        {
            HasError = true;
            StatusText = "找不到聖經資料，無法搜尋內文。";
            return;
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var hits = BibleSearch.Search(_repository, _searchVersion, text);
        watch.Stop();

        if (Environment.GetEnvironmentVariable("LIKEJ_BIBLES_TIMING") == "1")
        {
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(System.IO.Path.GetTempPath(), "likej-timing.log"),
                $"Search「{text}」{hits.Count} 筆 {watch.Elapsed.TotalMilliseconds:F1} ms\n");
        }

        SearchQuery = text;
        // 每一列帶著那一節目前的標記層級，清單才能畫出跟閱讀區一樣的底線。
        SearchHits = hits.Select(hit => new SearchHitRow(hit, MarkLevelOf(hit.Reference))).ToList();
        // 譯本名已經在下拉裡，這裡只報筆數，不要再寫一次。
        SearchSummary = hits.Count == 0 ? "查無此字詞" : $"{hits.Count} 筆";
        OnPropertyChanged(nameof(HasSearchResults));
        // 新的結果優先：先收起「最近查詢」，要回頭再挑一筆時按標題列那顆按鈕。
        SetRecentListOpen(false);
        HasError = false;
        IsEmpty = false;
        // 查詢框留著剛剛查的字，改一個字再按 Enter 就能重查（不必重新打一遍）。
        LookupText = text;
        // 結果面板自己會說筆數，頁底狀態列在搜尋期間留白（close 時再還原）。
        StatusText = string.Empty;
        CloseIndex();
        IsSearchOpen = true;
        // 新的一批結果一律從第一筆看起；捲軸留在上一次的位置會讓人以為沒查到。
        SearchCompleted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>收起結果（字詞與結果都留著），回到目前讀的那段。</summary>
    public void CloseSearch()
    {
        if (!IsSearchOpen) return;

        if (_queryPickColumn is not null)
        {
            _queryPickColumn = null;
            OnPropertyChanged(nameof(IsQueryPicking));
            OnPropertyChanged(nameof(QueryPanelTitle));
        }

        IsSearchOpen = false;
        if (ShowReference) RefreshStatusCount();
        else IsEmpty = true;
    }

    /// <summary>
    /// 點結果：帶出整章（不只是一節）、捲軸移到那一節，然後收起結果。
    /// 查詢字詞與結果都留著，頂列按鈕可以立刻開回來接著看下一筆。
    /// </summary>
    public void OpenHit(SearchHit? hit)
    {
        if (hit is null) return;

        // 自由對照：只把那一欄換到命中的章節，其他欄不動。
        if (_queryPickColumn is { } column)
        {
            var reference = new BibleReference(hit.Book, hit.Chapter, hit.Start, null);
            CloseSearch();
            LoadIntoColumn(column, reference, EditionOf(hit));
            return;
        }

        // 自由對照沒有單一捲軸，`VerseLocate` 會刻意不捲；跟標記一樣找「已顯示那一章」的欄。
        if (IsFreeCompare)
        {
            var freeReference = new BibleReference(hit.Book, hit.Chapter, hit.Start, null);
            CloseSearch();

            var shown = ColumnShowing(freeReference);
            if (shown >= 0) ColumnVerseLocate?.Invoke(this, (shown, hit.Start));
            else LoadIntoColumn(0, freeReference, EditionOf(hit));
            return;
        }

        _book = hit.Book;
        _chapter = hit.Chapter;
        _fromVerse = null;
        _toVerse = null;
        PreferEdition(0, hit.Book, EditionOf(hit));
        IsSearchOpen = false;
        Reload();
        VerseLocate?.Invoke(this, hit.Start);
    }

    /// <summary>查詢結果右鍵「帶回指定欄」：只把那一欄換到命中的章節，其他欄不動。</summary>
    public void OpenHitIntoColumn(SearchHit? hit, int columnIndex)
    {
        if (hit is null) return;

        var reference = new BibleReference(hit.Book, hit.Chapter, hit.Start, null);
        CloseSearch();
        LoadIntoColumn(Math.Clamp(columnIndex, 0, _columns.Count - 1), reference, EditionOf(hit));
    }

    /// <summary>
    /// 這一筆結果出自哪個版本；舊結果沒有版本代號時，用目前搜尋範圍裡讀得到這一卷的版本。
    /// 「次經（中文）」這種群組要靠它才知道該開哪一本。
    /// </summary>
    private BibleVersion EditionOf(SearchHit hit) =>
        FindVersion(hit.Version) ?? _searchVersion.EditionFor(hit.Book) ?? _leftVersion;

    /// <summary>剛跳到的節：畫面把捲軸帶到那一列。</summary>
    public event EventHandler<int>? VerseLocate;

    /// <summary>一批搜尋結果剛換好：畫面把結果清單捲回第一筆。</summary>
    public event EventHandler? SearchCompleted;

    /// <summary>自由對照：把某一欄捲到某一節（帶入標記後用，不動其他欄）。</summary>
    public event EventHandler<(int Column, int Verse)>? ColumnVerseLocate;

    // ── 朗讀（TTS） ───────────────────────────────────────────

    /// <summary>第 column 欄按「播放」時的起點：有整節選取就從選取的第一節開始，否則從這一欄顯示的第一節。</summary>
    public int SpeechStartVerse(int column) =>
        _selectedVerses.TryGetValue(column, out var selected) && selected.Count > 0 ? selected.Min : 0;

    /// <summary>從某一欄目前顯示的節開始朗讀（欄位標頭的「朗讀」）。</summary>
    public void SpeakColumnChapter(int column) => ReadAloud.Start(column);

    /// <summary>
    /// 右鍵某一節的朗讀。singleVerse＝只念這一節；否則從這一節一路念到章末。
    /// label 可能是「5」或範圍節「5–15」，都從起始節開始。
    /// </summary>
    public void SpeakVerse(int column, string label, bool singleVerse)
    {
        var verse = StartVerseOf(label);
        if (verse <= 0) return;

        ReadAloud.StartAt(column, verse, singleVerse);
    }

    private BibleVersion ColumnVersion(int column) =>
        column >= 0 && column < _columns.Count ? _columns[column].Version : _leftVersion;

    BibleRepository? ISpeechContext.Repository => _repository;

    BibleBook? ISpeechContext.ColumnBook(int column) => ColumnBook(Math.Clamp(column, 0, 3));

    int ISpeechContext.ColumnChapter(int column) => ColumnChapter(Math.Clamp(column, 0, 3));

    string ISpeechContext.VersionCodeFor(int column) => ColumnVersion(column).Code;

    string ISpeechContext.VersionNameFor(int column) => ColumnVersion(column).Name;

    int ISpeechContext.PreferredStartVerse(int column) => SpeechStartVerse(column);

    int ISpeechContext.ColumnFirstVisibleVerse(int column) => VisibleVerseRange(column).First;

    int ISpeechContext.ColumnLastVisibleVerse(int column) => VisibleVerseRange(column).Last;

    /// <summary>這一欄畫面上實際看得到的節範圍；朗讀只念這裡面的節。</summary>
    private (int First, int Last) VisibleVerseRange(int column)
    {
        column = Math.Clamp(column, 0, Math.Max(0, _columns.Count - 1));
        if (column >= _columns.Count) return (0, 0);

        var verses = _columns[column].Verses;
        return verses.Count == 0 ? (0, 0) : (verses.Min(verse => verse.Start), verses.Max(verse => verse.End));
    }

    void ISpeechContext.ShowFromSpeech(int column, BibleBook book, int chapter, int verse)
    {
        column = Math.Clamp(column, 0, Math.Max(0, _columns.Count - 1));

        // 同一欄同一章只捲動，不重讀；換章才真的換位置（自動接續時先改位置再 Reload，避免被誤停）。
        if (ColumnBook(column) == book && ColumnChapter(column) == chapter)
        {
            LocateInColumn(column, verse);
            return;
        }

        _speechNavigating = true;
        try
        {
            if (_mode == ReadingMode.Free)
            {
                if (column <= 0)
                {
                    _book = book;
                    _chapter = chapter;
                    _fromVerse = null;
                    _toVerse = null;
                }
                else
                {
                    _freeBooks[column] = book;
                    _freeChapters[column] = chapter;
                }
            }
            else
            {
                // 對照模式各欄共用卷章：朗讀中的那一欄換章，所有欄一起過去。
                _book = book;
                _chapter = chapter;
                _fromVerse = null;
                _toVerse = null;
            }

            Reload();
        }
        finally
        {
            _speechNavigating = false;
        }

        LocateInColumn(column, verse);
    }

    void ISpeechContext.HighlightSpokenVerse(int column, int verse) =>
        ApplySpeechHighlight(column, verse);

    private void LocateInColumn(int column, int verse)
    {
        if (_mode == ReadingMode.Free) ColumnVerseLocate?.Invoke(this, (column, verse));
        else VerseLocate?.Invoke(this, verse);
    }

    /// <summary>
    /// 把朗讀中的那一節標起來：只標正在念的那一欄，範圍節（例如 5–15）整段都算。
    /// 換章重建列之後要重貼一次，所以每次先把所有列清掉再標。
    /// </summary>
    private void ApplySpeechHighlight(int column, int verse)
    {
        foreach (var cell in Rows.SelectMany(row => row.Cells))
            cell.IsReadAloud = verse > 0 && cell.Column == column && CoversVerse(cell.Label, verse);

        foreach (var line in _columns.SelectMany(item => item.Lines))
            line.IsReadAloud = verse > 0 && line.Column == column && CoversVerse(line.Label, verse);
    }

    /// <summary>節號字串（「3」或「5–15」）的起始節；看不懂就回 0。</summary>
    private static int StartVerseOf(string label)
    {
        if (string.IsNullOrEmpty(label)) return 0;

        var digits = 0;
        while (digits < label.Length && char.IsDigit(label[digits])) digits++;
        return digits > 0 && int.TryParse(label[..digits], out var start) ? start : 0;
    }

    /// <summary>節號字串（「3」或「5–15」）是否含這一節。</summary>
    private static bool CoversVerse(string label, int verse)
    {
        if (string.IsNullOrEmpty(label) || verse <= 0) return false;

        var digits = 0;
        while (digits < label.Length && char.IsDigit(label[digits])) digits++;
        if (digits == 0 || !int.TryParse(label[..digits], out var start)) return false;

        var end = start;
        var rest = label[digits..];
        var second = 0;
        while (second < rest.Length && !char.IsDigit(rest[second])) second++;
        if (second < rest.Length)
        {
            var finish = second;
            while (finish < rest.Length && char.IsDigit(rest[finish])) finish++;
            if (int.TryParse(rest[second..finish], out var parsed)) end = parsed;
        }

        return verse >= start && verse <= end;
    }

    /// <summary>解析使用者輸入並重新載入；失敗時保留目前畫面，只換錯誤訊息。</summary>
    public void LoadReference(string? input)
    {
        var text = (input ?? string.Empty).Trim();
        var reference = BibleReference.TryParse(text);

        if (reference is null)
        {
            HasError = true;
            if (!ShowReference)
            {
                IsEmpty = true;
                EmptyTitle = "看不懂這段參照";
                EmptyHint = "請輸入卷名＋章節，例如 約3:16。";
            }
            StatusText = text.Length == 0
                ? "請輸入參照或字詞，例如 約3:16 或 盼望。"
                : $"看不懂「{text}」：請輸入卷名＋章節，例如 約3:16，或直接查字詞。";
            return;
        }

        if (_repository is null)
        {
            HasError = true;
            IsEmpty = true;
            _book = reference.Book;
            _chapter = reference.Chapter;
            OnPropertyChanged(nameof(ShowReference));
            OnPropertyChanged(nameof(BookName));
            OnPropertyChanged(nameof(ChapterText));
            EmptyTitle = "找不到聖經資料";
            EmptyHint = "請把聖經資料放到程式旁邊，或重新安裝。";
            StatusText = _dataRoot is null
                ? "找不到資料：請把 data\\聖經 放在執行檔旁，或設定 LIKEJ_BIBLES_DATA。"
                : "找不到資料：資料夾存在，但讀不到經文。";
            return;
        }

        _book = reference.Book;
        _chapter = reference.Chapter;
        _fromVerse = reference.FromVerse;
        _toVerse = reference.ToVerse;
        Reload();
        CloseIndex();
    }

    /// <summary>上一章／下一章；跨卷接續正典順序。</summary>
    public void StepChapter(int delta)
    {
        if (_book is null) return;

        var target = delta < 0
            ? BibleBooks.Previous(_book, _chapter)
            : BibleBooks.Next(_book, _chapter);

        if (target is null) return;

        _book = target.Value.Book;
        _chapter = target.Value.Chapter;
        _fromVerse = null;
        _toVerse = null;
        Reload();
    }

    /// <summary>索引面板上緣的標籤；自由對照時要說清楚在改哪一欄。</summary>
    public string IndexTitleText
    {
        get
        {
            if (_mode != ReadingMode.Free || _indexColumn <= 0)
                return IsChoosingChapter ? "選章" : "經卷索引";

            var column = ColumnNumberText(_indexColumn);
            return IsChoosingChapter ? $"{column}欄選章" : $"{column}欄經卷索引";
        }
    }

    private static string ColumnNumberText(int index) => index switch
    {
        1 => "第二",
        2 => "第三",
        _ => "第四",
    };

    /// <summary>索引選了一卷：單章書直接開讀，其他卷進第二步選章。</summary>
    public void ChooseBook(BibleBook book)
    {
        IndexBook = book;

        if (book.Chapters == 1)
        {
            GoToBook(book, 1);
            return;
        }

        IsChoosingChapter = true;
    }

    /// <summary>直接切到某一卷某一章（索引第二步按下章號時用）；自由對照時改那一欄。</summary>
    public void GoToBook(BibleBook book, int chapter)
    {
        if (_mode == ReadingMode.Free && _indexColumn > 0)
        {
            _freeBooks[_indexColumn] = book;
            _freeChapters[_indexColumn] = chapter;
        }
        else
        {
            _book = book;
            _chapter = chapter;
            _fromVerse = null;
            _toVerse = null;
        }

        Reload();
        CloseIndex();
    }

    /// <summary>開書卷索引；chooseChapter=true 時直接跳到那一欄目前這卷的章號。</summary>
    public void OpenIndex(bool chooseChapter = false, int column = 0)
    {
        // 目錄與搜尋結果都佔滿紙面，兩個同時開會疊在一起。
        CloseSearch();
        _indexColumn = Math.Clamp(column, 0, 3);

        IndexBook = ColumnBook(_indexColumn) ?? BibleBooks.All[0];
        OldTestament = BuildBooks(BibleSection.OldTestament);
        NewTestament = BuildBooks(BibleSection.NewTestament);
        Deuterocanon = BuildBooks(BibleSection.Deuterocanon);
        IndexChapters = BuildChapters(IndexBook);
        IsChoosingChapter = chooseChapter && IndexBook.Chapters > 1;
        OnPropertyChanged(nameof(IndexTitleText));
        IsIndexOpen = true;
    }

    public void ShowBookList() => IsChoosingChapter = false;

    public void CloseIndex()
    {
        IsIndexOpen = false;
        IsChoosingChapter = false;
        _indexColumn = 0;
    }

    // ── 內部 ─────────────────────────────────────────────────

    private void RefreshStatusCount()
    {
        if (_book is null) return;

        if (IsEmpty)
        {
            StatusText = "查無此經文：資料檔存在，但這一段沒有內容。";
            return;
        }

        // 自由對照各欄不是同一段，節數沒有意義，改成報每一欄讀到哪裡；
        // 四欄常常同一章（只是譯本不同），重複的就摺成「×N」。
        if (_mode == ReadingMode.Free)
        {
            var groups = _columns
                .Select(column => $"{column.BookName} {column.ChapterText}".Trim())
                .GroupBy(text => text, StringComparer.Ordinal)
                .Select(group => group.Count() > 1 ? $"{group.Key} ×{group.Count()}" : group.Key)
                .ToList();
            StatusText = string.Join(" · ", groups);
            return;
        }

        var count = _columns.Count == 0 ? 0 : _columns.Max(column => column.Verses.Count);
        var editions = string.Join("／", _columns.Select(column => column.Version.Name));
        if (_book.IsDeuterocanon && _columns.Count > 2)
            editions += "（次經只有兩個版本，第 3、4 欄重複）";
        StatusText = $"{editions} · {count} 節";
    }

    /// <summary>依目前讀法重排：對照逐節對齊、自由對照各欄各自成一欄。</summary>
    private void BuildRows(bool keepPosition = false)
    {
        // 換章／換讀法：舊的整節選取就不存在了（免得狀態列留著上一段的節數）。
        // 只是換譯本或改字級（keepPosition）時同一批節還在，選取留著，方便一節一節對照。
        if (!keepPosition && HasSelection)
        {
            _selectedVerses.Clear();
            _selectionAnchors.Clear();
            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(SelectionSummary));
        }

        if (_mode == ReadingMode.Free)
        {
            Rows = [];
            IsEmpty = _columns.Count == 0 || _columns.All(column => column.Lines.Count == 0);
        }
        else
        {
            Rows = BuildCells(_columns.Select(column => column.Verses).ToList());
            IsEmpty = Rows.Count == 0;
        }

        RefreshStatusCount();

        // 列與行都是新物件，把選取狀態重新貼回去（換譯本時選取才會留在同一批節上）。
        if (HasSelection) ApplySelection();

        // 標記是持久的，換頁、換譯本、換模式都要重新貼回新物件。
        ApplyMarks();

        // 朗讀中的那一節也要重新貼到新列上（自動換章時位置已先更新）。
        ApplySpeechHighlight(ReadAloud.ActiveColumn, ReadAloud.CurrentVerse);

        ContentReset?.Invoke(this, keepPosition);
    }

    /// <summary>把逐節對齊的結果攤成每一列的各欄文字；第 2 欄之後在左緣畫分欄線。</summary>
    private static IReadOnlyList<VerseRowView> BuildCells(IReadOnlyList<IReadOnlyList<BibleVerse>> columns) =>
        VerseAligner.Align(columns)
            .Select(row => new VerseRowView(
                columns
                    .Select((_, index) => new VerseCell(
                        index,
                        row[index]?.Start ?? 0,
                        row[index]?.Label ?? string.Empty,
                        row[index]?.Text ?? string.Empty,
                        showDivider: index > 0))
                    .ToList()))
            .ToList();

    /// <summary>
    /// 經文換了。bool 是「要不要停在原來那一節」：只有換卷／換章才傳 false（回到第一節），
    /// 換譯本、改字級、換欄數都停在原處，才方便同一節左右對照。
    /// </summary>
    public event EventHandler<bool>? ContentReset;

    private static double ClampFontSize(double size) => Math.Clamp(size, MinFontSize, MaxFontSize);

    private static BibleVersion? FindVersion(string? code) =>
        code is null ? null : BibleRepository.AllVersions.FirstOrDefault(version => version.Code == code);

    /// <summary>預設欄位用的譯本；清單順序會依語言調整，所以用代號找、不要寫死索引。</summary>
    private static BibleVersion DefaultVersion(string code) => FindVersion(code) ?? BibleRepository.Versions[0];

    /// <summary>
    /// 目前「讀哪一段」：每一欄的卷章（＋使用者輸入的節範圍）。
    /// 讀法、譯本、字級、欄數都不放在裡面——換那些東西不應該把捲軸拉回第一節；
    /// 尤其是「對照 ↔ 自由」：兩邊讀的是同一章，切過去只換排版，位置要留在原處。
    /// </summary>
    private string ContentKey()
    {
        var parts = new List<string>();

        if (_mode == ReadingMode.Free)
        {
            for (var index = 0; index < _columns.Count; index++)
                parts.Add($"{ColumnBook(index)?.Short}:{ColumnChapter(index)}");
        }
        else
        {
            parts.Add($"{_book?.Short}:{_chapter}");
        }

        parts.Add($"{_fromVerse}-{_toVerse}");
        return string.Join('|', parts);
    }

    /// <summary>上一段經文的「位置」；用來分辨「換譯本」與「換章」。</summary>
    private string? _contentKey;

    /// <summary>
    /// 換卷後把每一欄的版本換成這卷書真正有的：正典九個譯本都行，
    /// 次經只有該作品的中文／英文版。使用者原本選的版本若仍可用就保留，
    /// 不可用時依欄序挑（次經第 1 欄中文、第 2 欄英文，三、四欄重複）。
    /// 不這樣做，從創世記跳到以諾一書會停在正典譯本，整頁空白。
    /// </summary>
    private void EnsureColumnEditions()
    {
        for (var index = 0; index < _columns.Count; index++)
        {
            var book = _mode == ReadingMode.Free ? ColumnBook(index) : _book;
            if (book is null) continue;

            var available = BibleRepository.VersionsFor(book);
            if (available.Count == 0) continue;

            var column = _columns[index];
            column.SetAvailableVersions(available);
            if (available.Any(version => version.Code == column.Version.Code)) continue;

            // 正典照欄序給不同譯本。
            var resolved = available[index < available.Count ? index : index % available.Count];

            // 次經預設中文；只有「別的欄已經在讀同一部作品的中文版」時才換成英文，
            // 這樣兩欄並排才看得到中英對照。依欄序決定會讓自由對照的右欄一換到次經就是英文。
            if (book.IsDeuterocanon)
            {
                var chinese = available[0];
                var alreadyShown = Enumerable.Range(0, _columns.Count).Any(other =>
                    other != index
                    && _columns[other].Version.Code == chinese.Code
                    && (_mode == ReadingMode.Free ? ColumnBook(other) : _book) == book);
                resolved = alreadyShown && available.Count > 1 ? available[1] : chinese;
            }

            column.SetVersionQuiet(resolved);
            StoreColumnVersion(index, resolved);
        }
    }

    /// <summary>
    /// 搜尋範圍跟著目前讀的書卷：讀次經時切到涵蓋該作品的群組（次經中文／次經英文），
    /// 回正典時切回左欄譯本。讓使用者不必每次手動換搜尋版本，也不會拿以諾的版本去搜整本聖經。
    /// </summary>
    private void EnsureSearchVersion()
    {
        if (_book is null) return;

        var available = BibleRepository.VersionsFor(_book);
        if (available.Count == 0) return;

        // 目前的範圍已經涵蓋這卷（例如讀以諾一書時停在「次經（中文）」）就不動。
        if (_searchVersion.Editions.Any(available.Contains)) return;

        _searchVersion = _book.IsDeuterocanon
            ? BibleRepository.SearchScopes.FirstOrDefault(scope => scope.Editions.Any(available.Contains)) ?? _searchVersion
            : BibleRepository.FindSearchScope(_leftVersion.Code) ?? BibleRepository.SearchScopes[0];
        OnPropertyChanged(nameof(SearchVersion));
    }

    private void Reload()
    {
        // 使用者自己換卷／換章時朗讀跟著停；自動接續下一章由控制器先改位置再進來，不會誤停。
        if (ReadAloud is { IsActive: true } && !_speechNavigating) ReadAloud.Stop();

        if (_book is null) return;

        if (_repository is null)
        {
            Rows = [];
            IsEmpty = true;
            return;
        }

        var reference = new BibleReference(_book, _chapter, _fromVerse, _toVerse);

        // 只有「讀哪一段」變了才回第一節；換譯本、改字級都在原地，才方便同一節左右對照。
        var contentKey = ContentKey();
        var keepPosition = contentKey == _contentKey;
        _contentKey = contentKey;

        // 換卷／換章就不是同一個位置了：頁籤記住的節號要作廢，不然切回來會捲到不存在的節。
        if (!keepPosition && ActiveTab is { } activeTab) activeTab.Verses = null;

        EnsureColumnEditions();
        EnsureSearchVersion();

        // 每一欄各自讀：對照時同一段、只換譯本；自由對照時各欄讀自己的卷章。
        var timing = Environment.GetEnvironmentVariable("LIKEJ_BIBLES_TIMING") == "1";
        var readsWatch = System.Diagnostics.Stopwatch.StartNew();
        for (var index = 0; index < _columns.Count; index++)
        {
            var column = _columns[index];
            if (_mode == ReadingMode.Free)
            {
                var book = ColumnBook(index);
                var chapter = ColumnChapter(index);
                if (book is null) continue;

                column.SetPosition(book, chapter);

                // 第 1 欄照使用者輸入的節範圍讀；其餘各欄整章。
                var from = index == 0 ? _fromVerse : null;
                var to = index == 0 ? _toVerse : null;
                // 讀法也要算進代號：對照模式只把 Verses 填滿、Lines 留空，
                // 切回自由對照時若代號相同就會被跳過，第一欄會停在空白。
                var columnKey = $"free|{column.Version.Code}|{book.Name}|{chapter}|{from}-{to}";

                // 自由對照只換一欄的章時，其他欄的代號沒變：不要重讀、不要換新物件，
                // 那一欄的捲軸與選取才不會跟著跳（換章會讓整個畫面閃就是這樣來的）。
                if (column.ContentKey == columnKey) continue;

                var verses = index == 0
                    ? _repository.Read(column.Version.Code, reference)
                    : _repository.Read(column.Version.Code, new BibleReference(book, chapter, null, null));
                column.SetContents(verses, verses.Select(verse => new VerseLine(index, verse.Label, verse.Text)).ToList(), columnKey);
            }
            else
            {
                column.SetPosition(_book, _chapter);
                column.SetContents(
                    _repository.Read(column.Version.Code, reference),
                    [],
                    $"compare|{column.Version.Code}|{_book.Name}|{_chapter}|{_fromVerse}-{_toVerse}");
            }
        }

        CurrentReferenceText = reference.Display;

        var readsMs = readsWatch.Elapsed.TotalMilliseconds;

        EmptyTitle = "查無此經文";
        EmptyHint = "這一段在資料裡沒有內容，換一章或換個譯本試試。";
        HasError = false;
        var buildWatch = System.Diagnostics.Stopwatch.StartNew();
        BuildRows(keepPosition);
        buildWatch.Stop();

        if (timing)
        {
            File.AppendAllText(
                Path.Combine(Path.GetTempPath(), "likej-timing.log"),
                $"Reload {_book.Name} 讀檔 {readsMs:F1} ms / 建列 {buildWatch.Elapsed.TotalMilliseconds:F1} ms{Environment.NewLine}");
        }

        OnPropertyChanged(nameof(BookName));
        OnPropertyChanged(nameof(ChapterText));
        OnPropertyChanged(nameof(VerseRangeText));
        OnPropertyChanged(nameof(ShowReference));
        OnPropertyChanged(nameof(CanPreviousChapter));
        OnPropertyChanged(nameof(CanNextChapter));

        // 索引開著時（例如換譯本）讓標示跟著更新。
        if (IsIndexOpen)
        {
            OldTestament = BuildBooks(BibleSection.OldTestament);
            NewTestament = BuildBooks(BibleSection.NewTestament);
            Deuterocanon = BuildBooks(BibleSection.Deuterocanon);
            IndexChapters = BuildChapters(IndexBook);
        }

        // 頁籤標題與它記住的位置跟著這段經文走。
        SyncActiveTab();

        // 換了內容就沒有理由繼續蓋著舊的搜尋結果（字詞與結果留著，可以再開回來）。
        CloseSearch();
    }

    /// <summary>索引正在標示的那一欄讀到哪裡。</summary>
    private BibleBook? IndexCurrentBook => ColumnBook(_indexColumn);

    private int IndexCurrentChapter => ColumnChapter(_indexColumn);

    private IReadOnlyList<BookEntry> BuildBooks(BibleSection section) =>
        BibleBooks.Everything
            .Where(book => book.Section == section)
            .Select(book => new BookEntry(book, book == IndexCurrentBook))
            .ToList();

    private IReadOnlyList<ChapterEntry> BuildChapters(BibleBook book) =>
        Enumerable.Range(1, book.Chapters)
            .Select(number => new ChapterEntry(
                number,
                book == IndexCurrentBook && number == IndexCurrentChapter,
                ChapterMarkLevelAt(book, number)))
            .ToList();

    private void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
