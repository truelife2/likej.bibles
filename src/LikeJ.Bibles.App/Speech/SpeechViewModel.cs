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
/// 朗讀的佇列與狀態機：以「欄」為單位，念那一欄畫面上顯示的節、逐節前進；顯示整章時章末可自動接下一章。
/// 引擎的事件在背景執行緒，這裡一律撥回 UI 執行緒；手動跳節會遞增 generation，
/// 讓舊的「念完了」回呼失效，不會多跳一節。
/// 中文與英文各自指定語音，實際用哪一個由這一節的經文語言決定。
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
    private bool _rangeLimited;
    private bool _currentEnglish;
    private bool _previewEnglish;
    private bool _fellBackToLocal;
    private SpeechState _state;
    private string _noticeText = string.Empty;
    private bool _disposed;

    public SpeechViewModel(ISpeechContext context, SpeechPreferences preferences)
    {
        _context = context;
        Preferences = preferences;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _speaker = new BibleSpeaker { Engine = preferences.Engine };
        _speaker.Completed += OnSpeechCompleted;
        _speaker.Failed += OnSpeechFailed;
    }

    public SpeechPreferences Preferences { get; }

    public IReadOnlyList<SpeechEngineOption> EngineOptions { get; } =
    [
        new(SpeechEngine.Local, "本機語音（離線）"),
        new(SpeechEngine.Edge, "Edge 線上語音（需網路）"),
    ];

    public IReadOnlyList<EdgeRetryOption> EdgeRetryOptions { get; } =
    [
        new(EdgeRetryMode.Never, "本輪改用本機（不再重試）"),
        new(EdgeRetryMode.NextChapter, "下一章再試 Edge"),
        new(EdgeRetryMode.NextVerse, "下一節再試 Edge"),
    ];

    public bool IsAvailable => _speaker.IsAvailable;

    public bool IsSelectedEngineAvailable => _speaker.IsEngineAvailable(Preferences.Engine);

    /// <summary>設定視窗的引擎說明；沒有語音時直接說怎麼裝，不讓人對著灰掉的下拉猜。</summary>
    public string AvailabilityText
    {
        get
        {
            if (Preferences.Engine == SpeechEngine.Edge)
            {
                var local = _speaker.IsLocalAvailable
                    ? "連線失敗時會自動改用本機語音。"
                    : "這台電腦沒有本機語音，連線失敗時只能停止。";
                return $"Edge 線上語音由微軟提供，需要網路；{local}";
            }

            if (!_speaker.IsLocalAvailable)
                return "這台電腦沒有可用的本機語音。請到「Windows 設定 → 時間與語言 → 語音」安裝語音，或改用 Edge 線上語音。";

            var chinese = ChineseVoices.Count;
            var english = EnglishVoices.Count;
            return $"這台電腦有 {chinese} 個中文語音、{english} 個英文語音。本機語音由 Windows 提供，換電腦時清單可能不同。";
        }
    }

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
                return "按「播放」從目前這一欄顯示的第一節開始朗讀。";

            var verse = _verses[_index];
            var range = verse.End > verse.Start ? $"第 {verse.Start}–{verse.End} 節" : $"第 {verse.Start} 節";
            var position = $"{_book.Name} 第 {_chapter} 章 {range}";
            var version = _context.VersionNameFor(_column);
            if (version.Length > 0) position += $"｜{version}";
            if (_speaker.Engine == SpeechEngine.Edge) position += "（Edge）";
            else if (_fellBackToLocal) position += "（本機備援）";
            return _state == SpeechState.Paused ? $"已暫停：{position}" : position;
        }
    }

    /// <summary>語音與文本語言不符、或台語譯本時的提醒；空字串＝不顯示。</summary>
    public string HintText
    {
        get
        {
            if (!IsAvailable) return "沒有可用語音";

            if (Preferences.Engine == SpeechEngine.Edge)
                return string.IsNullOrEmpty(_noticeText) ? "Edge 線上語音需要網路；失敗時自動改用本機語音" : _noticeText;

            if (EnglishVoices.Count == 0) return "這台電腦沒有英文語音，英文經文會用中文語音念";

            var version = _context.VersionCodeFor(_column);
            if (version is "ttvhl2021" or "tghg") return "台語譯本沒有專用語音，讀音以華語為準";

            return string.Empty;
        }
    }

    /// <summary>Edge 失敗改走本機時的提示；換引擎或重新開始時清除。</summary>
    public string NoticeText => _noticeText;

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
        ? "沒有可用語音。請到 Windows 設定安裝語音，或在朗讀設定改用 Edge。"
        : _state == SpeechState.Idle || _book is null || CurrentVerse <= 0
            ? "尚未開始朗讀。"
            : StatusText;

    // ── 引擎與語音 ───────────────────────────────────────────

    public SpeechEngine SelectedEngine
    {
        get => Preferences.Engine;
        set
        {
            if (Preferences.Engine == value) return;

            _speaker.Engine = value;
            Preferences.Engine = value;
            _fellBackToLocal = false;
            SetNotice(string.Empty);
            RaiseVoiceState();

            if (IsActive) RestartCurrent();
        }
    }

    /// <summary>Edge 失敗後何時再試；設定視窗的下拉綁這個。</summary>
    public EdgeRetryMode SelectedEdgeRetry
    {
        get => Preferences.EdgeRetry;
        set
        {
            if (Preferences.EdgeRetry == value) return;

            Preferences.EdgeRetry = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<SpeechVoice> ChineseVoices =>
        _speaker.Voices.Where(voice => voice.IsChinese).ToList();

    public IReadOnlyList<SpeechVoice> EnglishVoices =>
        _speaker.Voices.Where(voice => voice.IsEnglish).ToList();

    /// <summary>目前引擎的中文語音；設定視窗的中文下拉綁這個。</summary>
    public SpeechVoice? ChineseVoice
    {
        get => ResolveVoice(english: false, Preferences.ChineseVoice);
        set
        {
            if (value is null || value.Name == Preferences.ChineseVoice) return;

            Preferences.ChineseVoice = value.Name;
            _previewEnglish = false;
            RaiseVoiceState();

            // 正在念中文時換語音，直接從這一節重念，讓使用者馬上聽到差別。
            if (IsActive && !_currentEnglish) RestartCurrent();
        }
    }

    /// <summary>目前引擎的英文語音；設定視窗的英文下拉綁這個。</summary>
    public SpeechVoice? EnglishVoice
    {
        get => ResolveVoice(english: true, Preferences.EnglishVoice);
        set
        {
            if (value is null || value.Name == Preferences.EnglishVoice) return;

            Preferences.EnglishVoice = value.Name;
            _previewEnglish = true;
            RaiseVoiceState();

            if (IsActive && _currentEnglish) RestartCurrent();
        }
    }

    public string VoiceSummary =>
        $"中文：{ChineseVoice?.DisplayName ?? "（沒有）"}；英文：{EnglishVoice?.DisplayName ?? "（沒有）"}";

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

    /// <summary>從第 column 欄顯示的第一節開始朗讀；0＝顯示範圍開頭。</summary>
    public void Start(int column, int fromVerse = 0)
    {
        if (!IsAvailable) return;
        if (!PrepareEngine()) return;

        if (!LoadCurrentChapter(column, fromVerse, singleVerse: false)) return;

        ActiveColumn = column;
        _state = SpeechState.Speaking;
        RaiseState();
        SpeakCurrent();
    }

    /// <summary>
    /// 從某一欄的某一節開始朗讀。singleVerse＝只念這一節（右鍵「朗讀這一節」），
    /// 否則一路念到顯示範圍結束（「從這一節朗讀」）。章節位置由閱讀畫面那一欄決定。
    /// </summary>
    public void StartAt(int column, int fromVerse, bool singleVerse = false)
    {
        if (!IsAvailable) return;
        if (!PrepareEngine()) return;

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

    /// <summary>下一節；顯示範圍最後一節時，若整章都已顯示才接下一章。</summary>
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
            RetryEdgeIfNeeded(chapterChanged: false);
        }
        else if (_book is not null && BibleBooks.Next(_book, _chapter) is { } next)
        {
            if (!LoadChapter(next.Book, next.Chapter, 0)) return;
            RetryEdgeIfNeeded(chapterChanged: true);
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
            RetryEdgeIfNeeded(chapterChanged: false);
        }
        else if (_book is not null && BibleBooks.Previous(_book, _chapter) is { } previous)
        {
            if (!LoadChapter(previous.Book, previous.Chapter, int.MaxValue)) return;
            RetryEdgeIfNeeded(chapterChanged: true);
        }
        else
        {
            return;
        }

        _state = SpeechState.Speaking;
        SpeakCurrent();
    }

    /// <summary>設定視窗的「試聽」：用上次試聽的語言念一段示範。</summary>
    public void Preview() => Preview(_previewEnglish);

    public void PreviewChinese() => Preview(english: false);

    public void PreviewEnglish() => Preview(english: true);

    private void Preview(bool english)
    {
        if (!IsAvailable) return;

        // 正在朗讀時先停下來，試聽才聽得到設定的語言與語音；試聽完維持停止，不會自己接下一節。
        if (IsActive) Stop();

        _speaker.Engine = Preferences.Engine;
        _fellBackToLocal = false;
        SetNotice(string.Empty);
        _previewEnglish = english;
        SpeakPreview(english);
    }

    private void SpeakPreview() => SpeakPreview(_previewEnglish);

    private void SpeakPreview(bool english)
    {
        var text = english
            ? "In the beginning, God created the heavens and the earth. This is a voice preview."
            : "起初，上帝創造天地。這是朗讀語音的試聽。";

        var voice = ResolveVoice(english, PreferredVoice(english));

        _speaker.Stop();
        if (!_speaker.Speak(text, voice?.Name, Preferences.Rate, Preferences.Volume))
            SetNotice("這段示範念不出來，請確認語音與網路。");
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

    /// <summary>每次開始都回到設定選的引擎；上一次 Edge 失敗的自動退回不延續到下一次播放。</summary>
    private bool PrepareEngine()
    {
        _speaker.Engine = Preferences.Engine;
        _fellBackToLocal = false;
        SetNotice(string.Empty);

        return _speaker.IsEngineAvailable(Preferences.Engine);
    }

    /// <summary>
    /// Edge 失敗暫用本機後，依設定在下一節／下一章再試 Edge。
    /// 再試失敗時 OnSpeechFailed 會再次退回本機，不會停在無聲狀態。
    /// </summary>
    private void RetryEdgeIfNeeded(bool chapterChanged)
    {
        if (!_fellBackToLocal || Preferences.Engine != SpeechEngine.Edge) return;
        if (Preferences.EdgeRetry == EdgeRetryMode.Never) return;
        if (Preferences.EdgeRetry == EdgeRetryMode.NextChapter && !chapterChanged) return;

        _speaker.Engine = SpeechEngine.Edge;
        _fellBackToLocal = false;
        SetNotice(string.Empty);
    }

    private bool LoadCurrentChapter(int column, int fromVerse, bool singleVerse)
    {
        var book = _context.ColumnBook(column);
        var chapter = _context.ColumnChapter(column);
        if (book is null || chapter <= 0) return false;

        _column = column;
        _singleVerse = singleVerse;

        // 朗讀跟著畫面走：畫面只顯示 1–5 節時，念完第 5 節就停，不會在看不到的地方繼續念。
        var firstVisible = _context.ColumnFirstVisibleVerse(column);
        var lastVisible = _context.ColumnLastVisibleVerse(column);
        if (fromVerse <= 0) fromVerse = firstVisible;

        return LoadChapter(book, chapter, fromVerse, lastVisible);
    }

    /// <summary>
    /// 讀一章並把指標放到 fromVerse 之後的第一節；fromVerse 很大時放最後一節。
    /// lastVisibleVerse &gt; 0 表示畫面只顯示到這一節，朗讀範圍也跟著停在這裡。
    /// </summary>
    private bool LoadChapter(BibleBook book, int chapter, int fromVerse, int lastVisibleVerse = 0)
    {
        var repository = _context.Repository;
        if (repository is null) return false;

        var all = repository
            .LoadChapter(_context.VersionCodeFor(_column), book, chapter)?
            .Verses
            .Where(verse => verse.Start > 0 && SpokenText.Clean(verse.Text).Length > 0)
            .ToList();

        if (all is not { Count: > 0 }) return false;

        var chapterLast = all[^1].End;
        var verses = lastVisibleVerse > 0
            ? all.Where(verse => verse.Start <= lastVisibleVerse).ToList()
            : all;
        if (verses.Count == 0) return false;

        _book = book;
        _chapter = chapter;
        _rangeLimited = lastVisibleVerse > 0 && chapterLast > lastVisibleVerse;
        _verses.Clear();
        _verses.AddRange(verses);

        // 起點落在範圍節（例如台語版 5–15）中間時，也要從那一節整段開始念。
        var index = fromVerse > 0 ? _verses.FindIndex(verse => verse.End >= fromVerse) : 0;
        _index = index >= 0 ? index : _verses.Count - 1;

        // 「唸出書名與章號」只在章的第一節（或自動接到新章）生效；
        // 從章中間某一節開始（含右鍵「朗讀這一節」）不念，才符合「每一章開頭」。
        _headingPending = _index == 0;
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
        var text = BuildSpokenText(verse, out var english);
        _currentEnglish = english;
        _headingPending = false;

        // 先讓畫面換章／捲到這一節，再發聲；慢的機器才不會聲音先到、畫面還停在上一章。
        _context.ShowFromSpeech(_column, _book, _chapter, verse.Start);
        _context.HighlightSpokenVerse(_column, verse.Start);

        var voice = ResolveVoice(english, PreferredVoice(english));

        _generation++;
        if (!_speaker.Speak(text, voice?.Name, Preferences.Rate, Preferences.Volume))
        {
            Stop();
            return;
        }

        VerseChanged?.Invoke(this, verse.Start);
        RaiseState();
    }

    private string BuildSpokenText(BibleVerse verse, out bool english)
    {
        var version = _context.VersionCodeFor(_column);
        english = IsEnglishVersion(version) || !SpokenText.ContainsChinese(verse.Text);

        var builder = new StringBuilder();

        if (_headingPending && Preferences.ReadChapterHeading && _book is not null)
            builder.Append(SpokenText.AnnounceChapter(_book, _chapter, english));

        if (Preferences.ReadVerseNumbers)
            builder.Append(SpokenText.AnnounceVerse(verse.Start, verse.End, english));

        builder.Append(SpokenText.Clean(verse.Text));
        return builder.ToString();
    }

    private static bool IsEnglishVersion(string code) =>
        string.Equals(code, "kjv", StringComparison.OrdinalIgnoreCase)
        || code.EndsWith("charles1917", StringComparison.OrdinalIgnoreCase);

    /// <summary>目前實際引擎要用的語音偏好；Edge 失敗退回本機後，要用使用者指定的本機語音。</summary>
    private string? PreferredVoice(bool english) =>
        _speaker.Engine == SpeechEngine.Local
            ? (english ? Preferences.LocalEnglishVoice : Preferences.LocalChineseVoice)
            : (english ? Preferences.EdgeEnglishVoice : Preferences.EdgeChineseVoice);

    private SpeechVoice? ResolveVoice(bool english, string? preferred)
    {        var voices = _speaker.Voices;

        return voices.FirstOrDefault(voice =>
                   voice.IsEnglish == english
                   && string.Equals(voice.Name, preferred, StringComparison.OrdinalIgnoreCase))
               ?? voices.FirstOrDefault(voice => voice.IsEnglish == english)
               ?? voices.FirstOrDefault();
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
            RetryEdgeIfNeeded(chapterChanged: false);
            SpeakCurrent();
            return;
        }

        // 畫面只顯示部分節時，念到畫面最後一節就停，不自動跳到下一章。
        if (_rangeLimited)
        {
            Stop();
            return;
        }

        if (Preferences.AutoAdvance
            && _book is not null
            && BibleBooks.Next(_book, _chapter) is { } next
            && LoadChapter(next.Book, next.Chapter, 0))
        {
            RetryEdgeIfNeeded(chapterChanged: true);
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

            // Edge 連不上時，若本機有語音就接手，至少不會整個朗讀停掉。
            if (Preferences.Engine == SpeechEngine.Edge && !_fellBackToLocal && _speaker.IsLocalAvailable)
            {
                _fellBackToLocal = true;
                _speaker.Engine = SpeechEngine.Local;
                SetNotice("Edge 語音連線失敗，已改用本機語音。");

                if (_state == SpeechState.Idle)
                {
                    SpeakPreview();
                    return;
                }

                _generation++;
                _state = SpeechState.Speaking;
                SpeakCurrent();
                return;
            }

            // 真的沒轍：收回停止狀態，至少按鈕不會卡在「朗讀中」。
            SetNotice(message);
            Stop();
        }, DispatcherPriority.Background);
    }

    private void SetNotice(string text)
    {
        if (_noticeText == text) return;

        _noticeText = text;
        OnPropertyChanged(nameof(NoticeText));
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(ButtonTip));
    }

    private void RaiseVoiceState()
    {
        OnPropertyChanged(nameof(SelectedEngine));
        OnPropertyChanged(nameof(IsSelectedEngineAvailable));
        OnPropertyChanged(nameof(ChineseVoices));
        OnPropertyChanged(nameof(EnglishVoices));
        OnPropertyChanged(nameof(ChineseVoice));
        OnPropertyChanged(nameof(EnglishVoice));
        OnPropertyChanged(nameof(VoiceSummary));
        OnPropertyChanged(nameof(IsAvailable));
        OnPropertyChanged(nameof(AvailabilityText));
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(ButtonTip));
        OnPropertyChanged(nameof(StatusText));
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
        OnPropertyChanged(nameof(NoticeText));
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
