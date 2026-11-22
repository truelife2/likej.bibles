using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.Speech;

/// <summary>
/// 朗讀需要的閱讀畫面：目前讀到哪、第一欄用哪個譯本、怎麼換章與高亮。
/// 由 MainViewModel 實作；朗讀控制器不直接碰它的欄位。
/// </summary>
public interface ISpeechContext
{
    BibleRepository? Repository { get; }

    BibleBook? CurrentBook { get; }

    int CurrentChapter { get; }

    /// <summary>朗讀要用的譯本代碼（目前第一欄）。</summary>
    string SpeechVersionCode { get; }

    /// <summary>按播放時從哪一節開始；0＝這一章開頭，有整節選取時是選取的第一節。</summary>
    int PreferredStartVerse { get; }

    /// <summary>請閱讀畫面換到某一卷某一章，並把某一節捲進視野；同一章只捲動，不重讀。</summary>
    void ShowFromSpeech(BibleBook book, int chapter, int verse);

    /// <summary>把「正在念的那一節」標起來；0＝清掉。</summary>
    void HighlightSpokenVerse(int verse);
}
