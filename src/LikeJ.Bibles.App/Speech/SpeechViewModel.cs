using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Threading;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.Speech;

public enum SpeechState
{
    Idle,
    Speaking,
    Paused,
}

/// <summary>
/// 朗讀的佇列與狀態機：以「欄」為單位，一次念那一欄的一章、逐節前進，章末可自動接下一章。
/// SAPI 的事件在背景執行緒，這裡一律撥回 UI 執行緒；手動跳節會遞增 generation，
/// 讓舊的「念完了」回呼失效，不會多跳一節。
/// </summary>
public sealed class SpeechViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ISpeechContext _context;
    private readonly BibleSpeaker _speaker;
    private readonly Dispatcher _dispatcher;

    private readonly List<BibleVerse> _verses = [];
    private BibleBook? _book;
    private int _chapter;
    private int _column;
    private int _index = -1;
    private int _generation;
    private bool _headingPending;
    private bool _singleVerse;
    private SpeechState _state;
    private bool _disposed;

    public SpeechViewModel(ISpeechContext context, SpeechPreferences preferences)
    {
        _context = context;
        Preferences = preferences;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _speaker = new BibleSpeaker();
        _speaker.Completed += OnSpeechCompleted;
        _speaker.Failed += OnSpeechFailed;
    }

    public SpeechPreferences Preferences { get; }

    public IReadOnlyList<SpeechVoice> Voices => _speaker.Voices;

    public bool IsAvailable => _speaker.IsAvailable;

    /// <summary>沒有語音時給設定視窗的說明。</summary>
    public string AvailabilityText => IsAvailable
        ? $"這台電腦有 {Voices.Count} 個語音。語音由 Windows 提供，換電腦時清單可能不同。"
        : "這台電腦沒有可用的語音。請到「Windows 設定 → 時間與語言 → 語音」安裝中文語音後重新開啟程式。";

    public event EventHandler<int>? VerseChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    // ── 狀態 ─────────────────────────────────────────────────

    public SpeechState State => _state;

    public bool IsActive => _state != SpeechState.Idle;

    public bool IsSpeaking => _state == SpeechState.Speaking;

    public bool IsPaused => _state == SpeechState.Paused;

    public string PlayPauseText => _state switch
    {
        SpeechState.Speaking => "暫停",
        SpeechState.Paused => "繼續",
        _ => "播放",
    };

    /// <summary>目前念到這一章的哪一節；0＝沒有。</summary>
    public int CurrentVerse =>
        _index >= 0 && _index < _verses.Count ? _verses[_index].Start : 0;

    /// <summary>目前朗讀的是哪一欄（0–3）；面板上的狀態與高亮都跟著它。</summary>
    public int ActiveColumn
    {
        get => _column;
        private set => Set(ref _column, value);
    }

    public string StatusText
    {
        get
        {
            if (_state == SpeechState.Idle || _book is null || CurrentVerse <= 0)
                return "按「播放」從目前這一欄的這一章開始朗讀。";

            var verse = _verses[_index];
            var range = verse.End > verse.Start ? $"第 {verse.Start}–{verse.End} 節" : $"第 {verse.Start} 節";
            var position = $"{_book.Name} 第 {_chapter} 章 {range}";
            var version = _context.VersionNameFor(_column);
            if (version.Length > 0) position += $"｜{version}";
            return _state == SpeechState.Paused ? $"已暫停：{position}" : position;
        }
    }

    /// <summary>語音與文本語言不符、或台語譯本時的提醒；空字串＝不顯示。</summary>
    public string HintText
    {
        get
        {
            if (!IsAvailable) return "沒有可用語音";

            var voice = SelectedVoice;
            var version = _context.VersionCodeFor(_column);
            var english = string.Equals(version, "kjv", StringComparison.OrdinalIgnoreCase);

            if (english && voice is { IsChinese: true }) return "英文譯本建議換成英文語音";
            if (!english && voice is { IsChinese: false }) return "中文譯本建議換成中文語音";
            if (!english && version is "ttvhl2021" or "tghg") return "台語譯本沒有專用語音，讀音以華語為準";
            return string.Empty;
        }
    }

    /// <summary>頂列那顆按鈕：不開工具列，直接告訴使用者現在是在念、還是暫停。</summary>
    public string ButtonText => _state switch
    {
        SpeechState.Speaking => "朗讀中",
        SpeechState.Paused => "已暫停",
        _ => "朗讀",
    };

    public string ButtonTip => IsActive
        ? (HintText.Length > 0 ? $"{StatusText}\n{HintText}" : StatusText)
        : "朗讀聖經：按一下開啟朗讀選單";

    /// <summary>選單第一行的狀態；沒有語音時直接說怎麼裝，不讓人對著灰掉的按鈕猜。</summary>
    public string MenuStatusText => !IsAvailable
        ? "沒有可用語音。請到 Windows 設定安裝中文語音。"
        : _state == SpeechState.Idle || _book is null || CurrentVerse <= 0
            ? "尚未開始朗讀。"
            : StatusText;

    // ── 語音 ─────────────────────────────────────────────────

    /// <summary>設定視窗的下拉選的是「實際存在的語音」，不是存檔裡的字串。</summary>
    public SpeechVoice? SelectedVoice
    {
        get => _speaker.ResolveVoice(Preferences.VoiceName);
        set
        {
            if (value is null || value.Name == Preferences.VoiceName) return;

            Preferences.VoiceName = value.Name;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HintText));
            OnPropertyChanged(nameof(ButtonTip));

            // 換語音時若正在念，直接從這一節重念，讓使用者馬上聽到差別。
            if (IsActive) RestartCurrent();
        }
    }

    public string VoiceSummary => SelectedVoice?.DisplayName ?? "（沒有語音）";

    // ── 對外操作 ─────────────────────────────────────────────

    public void TogglePlay(int column, int fromVerse = 0)
    {
        switch (_state)
        {
            case SpeechState.Speaking:
                Pause();
                break;
            case SpeechState.Paused:
                Resume();
                break;
            default:
                Start(column, fromVerse);
                break;
        }
    }

    /// <summary>從第 column 欄這一章的 fromVerse 開始朗讀；0＝章首。</summary>
    public void Start(int column, int fromVerse = 0)
    {
        if (!IsAvailable) return;

        if (!LoadCurrentChapter(column, fromVerse, singleVerse: false)) return;

        ActiveColumn = column;
        _state = SpeechState.Speaking;
        RaiseState();
        SpeakCurrent();
    }

    /// <summary>
    /// 從某一欄的某一節開始朗讀。singleVerse＝只念這一節（右鍵「朗讀這一節」），
    /// 否則一路念到章末（「從這一節朗讀」）。章節位置由閱讀畫面那一欄決定。
    /// </summary>
    public void StartAt(int column, int fromVerse, bool singleVerse = false)
    {
        if (!IsAvailable) return;

        if (!LoadCurrentChapter(column, fromVerse, singleVerse)) return;

        ActiveColumn = column;
        _state = SpeechState.Speaking;
        RaiseState();
        SpeakCurrent();
    }

    public void Pause()
    {
        if (_state != SpeechState.Speaking) return;

        _speaker.Pause();
        if (_speaker.IsPaused) _state = SpeechState.Paused;

        RaiseState();
    }

    public void Resume()
    {
        if (_state != SpeechState.Paused) return;

        _state = SpeechState.Speaking;
        _generation++;

        if (_speaker.IsPaused)
        {
            _speaker.Resume();
            RaiseState();
            return;
        }

        // 暫停期間剛好念完（例如按得太慢）就從這一節重念，不要卡在「繼續」。
        SpeakCurrent();
    }

    public void Stop()
    {
        if (_state == SpeechState.Idle) return;

        _state = SpeechState.Idle;
        _generation++;
        _speaker.Stop();

        _verses.Clear();
        _index = -1;
        _book = null;
        _chapter = 0;
        _singleVerse = false;

        _context.HighlightSpokenVerse(_column, 0);
        _column = 0;
        RaiseState();
    }

    /// <summary>下一節；章末接下一章第一節。</summary>
    public void NextVerse()
    {
        if (_state == SpeechState.Idle)
        {
            Start(_column, _context.PreferredStartVerse(_column));
            return;
        }

        _speaker.Stop();
        _generation++;
        _headingPending = false;
        _singleVerse = false;

        if (_index + 1 < _verses.Count)
        {
            _index++;
        }
        else if (_book is not null && BibleBooks.Next(_book, _chapter) is { } next)
        {
            if (!LoadChapter(next.Book, next.Chapter, 0)) return;
        }
        else
        {
            Stop();
            return;
        }

        _state = SpeechState.Speaking;
        SpeakCurrent();
    }

    /// <summary>上一節；章首接上一章最後一節。</summary>
    public void PreviousVerse()
    {
        if (_state == SpeechState.Idle)
        {
            Start(_column, _context.PreferredStartVerse(_column));
            return;
        }

        _speaker.Stop();
        _generation++;
        _headingPending = false;
        _singleVerse = false;

        if (_index > 0)
        {
            _index--;
        }
        else if (_book is not null && BibleBooks.Previous(_book, _chapter) is { } previous)
        {
            if (!LoadChapter(previous.Book, previous.Chapter, int.MaxValue)) return;
        }
        else
        {
            return;
        }

        _state = SpeechState.Speaking;
        SpeakCurrent();
    }

    /// <summary>設定視窗的「試聽」：沒在朗讀就念一段示範；正在朗讀就重念這一節，順便聽新設定。</summary>
    public void Preview()
    {
        if (!IsAvailable) return;

        if (IsActive)
        {
            RestartCurrent();
            return;
        }

        _speaker.Stop();
        _speaker.Speak(
            "起初，上帝創造天地。這是朗讀語音的試聽。",
            Preferences.VoiceName,
            Preferences.Rate,
            Preferences.Volume);
    }

    /// <summary>套用新語速／音量：重念目前這一節。</summary>
    public void RestartCurrent()
    {
        if (_state == SpeechState.Idle) return;

        _speaker.Stop();
        _generation++;
        _state = SpeechState.Speaking;
        SpeakCurrent();
    }

    // ── 內部 ─────────────────────────────────────────────────

    private bool LoadCurrentChapter(int column, int fromVerse, bool singleVerse)
    {
        var book = _context.ColumnBook(column);
        var chapter = _context.ColumnChapter(column);
        if (book is null || chapter <= 0) return false;

        _column = column;
        _singleVerse = singleVerse;
        return LoadChapter(book, chapter, fromVerse);
    }

    /// <summary>讀一章並把指標放到 fromVerse 之後的第一節；fromVerse 很大時放最後一節。</summary>
    private bool LoadChapter(BibleBook book, int chapter, int fromVerse)
    {
        var repository = _context.Repository;
        if (repository is null) return false;

        var verses = repository
            .LoadChapter(_context.VersionCodeFor(_column), book, chapter)?
            .Verses
            .Where(verse => verse.Start > 0 && SpokenText.Clean(verse.Text).Length > 0)
            .ToList();

        if (verses is not { Count: > 0 }) return false;

        _book = book;
        _chapter = chapter;
        _verses.Clear();
        _verses.AddRange(verses);

        var index = fromVerse > 0 ? _verses.FindIndex(verse => verse.Start >= fromVerse) : 0;
        _index = index >= 0 ? index : _verses.Count - 1;
        _headingPending = true;
        return true;
    }

    private void SpeakCurrent()
    {
        if (_state != SpeechState.Speaking || _book is null) return;

        if (_index < 0 || _index >= _verses.Count)
        {
            Stop();
            return;
        }

        var verse = _verses[_index];
        var text = BuildSpokenText(verse);
        _headingPending = false;

        // 先讓畫面換章／捲到這一節，再發聲；慢的機器才不會聲音先到、畫面還停在上一章。
        _context.ShowFromSpeech(_column, _book, _chapter, verse.Start);
        _context.HighlightSpokenVerse(_column, verse.Start);

        _generation++;
        if (!_speaker.Speak(text, Preferences.VoiceName, Preferences.Rate, Preferences.Volume))
        {
            Stop();
            return;
        }

        VerseChanged?.Invoke(this, verse.Start);
        RaiseState();
    }

    private string BuildSpokenText(BibleVerse verse)
    {
        var builder = new StringBuilder();

        if (_headingPending && Preferences.ReadChapterHeading && _book is not null)
            builder.Append(SpokenText.AnnounceChapter(_book, _chapter));

        if (Preferences.ReadVerseNumbers)
            builder.Append(SpokenText.AnnounceVerse(verse.Start, verse.End));

        builder.Append(SpokenText.Clean(verse.Text));
        return builder.ToString();
    }

    private void Advance()
    {
        if (_state != SpeechState.Speaking) return;

        // 「只朗讀這一節」：念完就停，不自動接下去。
        if (_singleVerse)
        {
            Stop();
            return;
        }

        if (_index + 1 < _verses.Count)
        {
            _index++;
            SpeakCurrent();
            return;
        }

        if (Preferences.AutoAdvance
            && _book is not null
            && BibleBooks.Next(_book, _chapter) is { } next
            && LoadChapter(next.Book, next.Chapter, 0))
        {
            // 換章後 SpeakCurrent 會先請畫面載入新章，再念第一章第一節。
            SpeakCurrent();
            return;
        }

        Stop();
    }

    private void OnSpeechCompleted(object? sender, SpeechFinishedEventArgs e)
    {
        if (e.Cancelled) return;

        var generation = _generation;

        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed || _state != SpeechState.Speaking || generation != _generation) return;

            Advance();
        }, DispatcherPriority.Background);
    }

    private void OnSpeechFailed(object? sender, string message)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed) return;

            // 合成或播放失敗：收回停止狀態，至少按鈕不會卡在「朗讀中」。
            Stop();
        }, DispatcherPriority.Background);
    }

    private void RaiseState()
    {
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IsSpeaking));
        OnPropertyChanged(nameof(IsPaused));
        OnPropertyChanged(nameof(PlayPauseText));
        OnPropertyChanged(nameof(ActiveColumn));
        OnPropertyChanged(nameof(CurrentVerse));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(MenuStatusText));
        OnPropertyChanged(nameof(ButtonText));
        OnPropertyChanged(nameof(ButtonTip));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _speaker.Completed -= OnSpeechCompleted;
        _speaker.Failed -= OnSpeechFailed;
        _speaker.Dispose();
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;

        field = value;
        OnPropertyChanged(name);
    }
}
