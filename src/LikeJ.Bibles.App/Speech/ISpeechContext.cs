using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.Speech;

/// <summary>
/// 朗讀需要的閱讀畫面：某一欄讀到哪、用哪個譯本、怎麼換章與高亮。
/// 由 MainViewModel 實作；朗讀控制器不直接碰它的欄位。
/// 朗讀是「以欄為單位」的：對照時各欄共用卷章、各自譯本；自由對照時各欄有自己的卷章。
/// </summary>
public interface ISpeechContext
{
    BibleRepository? Repository { get; }

    /// <summary>第 column 欄目前讀的卷；沒有就回 null。</summary>
    BibleBook? ColumnBook(int column);

    /// <summary>第 column 欄目前讀的章；0＝沒有。</summary>
    int ColumnChapter(int column);

    /// <summary>第 column 欄的譯本代碼（朗讀要用那一個譯本）。</summary>
    string VersionCodeFor(int column);

    /// <summary>第 column 欄的譯本顯示名稱（狀態列用）。</summary>
    string VersionNameFor(int column);

    /// <summary>從第 column 欄按播放時從哪一節開始；0＝這一欄目前顯示的第一節，有整節選取時是選取的第一節。</summary>
    int PreferredStartVerse(int column);

    /// <summary>第 column 欄目前顯示的第一節；朗讀只念畫面上看得到的節，不跨到畫面外。</summary>
    int ColumnFirstVisibleVerse(int column);

    /// <summary>第 column 欄目前顯示的最後一節；0＝沒有限制（整章）。</summary>
    int ColumnLastVisibleVerse(int column);


    /// <summary>請閱讀畫面把第 column 欄換到某一卷某一章，並把某一節捲進視野；同一章只捲動，不重讀。</summary>
    void ShowFromSpeech(int column, BibleBook book, int chapter, int verse);

    /// <summary>把第 column 欄「正在念的那一節」標起來；0＝清掉。</summary>
    void HighlightSpokenVerse(int column, int verse);
}
