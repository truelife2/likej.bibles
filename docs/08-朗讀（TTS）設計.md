# 朗讀（TTS）設計

用 Windows 內建的語音引擎把經文念出來，也可以選擇微軟 Edge 的線上語音。預設是離線的本機引擎：
「打開就能聽」、不必另外安裝，整個程式資料夾複製到別台電腦仍然可用；想要更自然的聲音時再切到 Edge，
但 Edge 需要網路，連線失敗會自動退回本機。中文與英文可以分別指定不同語音。

## 已定案

| 項目 | 選擇 | 理由 |
|---|---|---|
| 引擎 | 本機 `Windows.Media.SpeechSynthesis`（WinRT／OneCore，預設）＋ Edge 線上語音（可選） | 本機是 Windows 內建、離線、單檔發佈沒有額外資料檔；Edge 聲音較自然，但需要網路，所以只當選項 |
| 播放 | WPF `MediaPlayer` 播引擎產生的音訊 | 暫停／繼續能精準停在同一句；本機合成 WAV、Edge 合成 MP3，播放器共用 |
| 目標框架 | `net10.0-windows10.0.19041.0` | 需要 Windows SDK 投影才能呼叫 WinRT 語音；WPF 與單檔發佈不受影響 |
| 朗讀範圍 | 以欄為單位：一次唸那一欄的一章，逐節念；可指定欄、章、節 | 一節念完才排下一節，暫停／跳節／高亮都能對到「現在這一節」；不同譯本可以各自朗讀 |
| 中英文語音 | 分開兩個下拉，各自記住選擇 | 中文經文用中文語音、英文經文（KJV 等）用英文語音，不必每次手動換 |
| 預設語音 | 本機：第一個中文／英文語音；Edge：`zh-TW-HsiaoChenNeural`／`en-US-AriaNeural` | 正體中文介面優先；英文譯本自動走英文語音 |
| 接續 | 章末自動接下一章（可關） | 長篇閱讀不用一直按；跨卷照 `BibleBooks.Next` 的規則，次經不跨作品 |
| 設定存放 | `config\settings.json` 的扁平欄位 | 與其他閱讀偏好同一套存檔、同一套搬移方式 |

已排除：

- **Microsoft Speech Platform／Azure Speech**：要另外安裝或申請金鑰，違反「複製就能用」。
- **System.Speech（SAPI 5）**：只有舊的 Desktop 語音，這台只看得到 Hanhan，Yating／Zhiwei 用不到。
- **把語音檔打包進程式**：體積大、授權複雜，而且各機 Windows 本來就有語音；Edge 語音則由微軟服務產生。
- **把 Edge 當唯一引擎**：Edge 的朗讀介面沒有官方 API，靠 WebSocket 與權杖，需要網路、微軟改版就可能失效；
  所以只做成可選項，預設仍用本機。

## 目錄規劃

語音是「功能」，不是核心規則；所以文字處理放 Core（可測試），引擎與 UI 放 App 的一個資料夾：

```
src\LikeJ.Bibles.Core\
    SpokenText.cs                 把經文整理成朗讀句子（純函式，xUnit 驗證）；含中英文書名與章節播報
src\LikeJ.Bibles.App\Speech\
    SpeechVoice.cs                語音選項與完成事件
    SpeechEngine.cs               引擎列舉（Local／Edge）與下拉選項
    LocalSpeechEngine.cs          OneCore：語音清單、合成 WAV、MediaPlayer 播放
    EdgeSpeechEngine.cs           Edge：WebSocket 合成 MP3、MediaPlayer 播放
    EdgeVoiceCatalog.cs           Edge 精選語音（台灣／中國中文、美國／英國英文）
    BibleSpeaker.cs               引擎 facade：目前引擎、切換、事件轉發
    SpeechPreferences.cs          引擎、中英文語音、語速、音量、接續、唸節號、唸章號（可綁定、可存檔）
    SpeechViewModel.cs            朗讀佇列與狀態機；對外只露出播放／暫停／跳節與狀態文字
    SpeechSettingsWindow.xaml     朗讀設定對話框（引擎、中英文語音、語速、音量、三個開關、試聽）
tests\LikeJ.Bibles.Tests\
    SpokenTextTests.cs            數字念法、造字區清除、中英文章節開頭文案
tests\tools\
    portable.ps1                  產生「整個資料夾複製就能用」的可攜版
docs\08-朗讀（TTS）設計.md        本文件
```

App 內的界線：

- `LocalSpeechEngine`／`EdgeSpeechEngine` 只管語音合成與播放，不知道聖經、不知道章節。
- `BibleSpeaker` 是穩定的對外介面，切換引擎時先停止目前發聲，事件只轉發目前引擎。
- `SpeechViewModel` 管「念哪一章、第幾節、下一步去哪裡」，透過 `ISpeechContext` 跟閱讀畫面要資料、
  請畫面換章與高亮；它不直接碰 `MainViewModel` 的欄位。
- `MainViewModel` 只做三件事：建立 `ReadAloud`、把目前位置與載入章節的能力接給它、
  在換章／換譯本時停止朗讀（避免念到舊內容）。

## 資料流

```
MainViewModel（各欄目前卷章與譯本）
        │  ISpeechContext：ColumnBook / VersionCodeFor / ShowFromSpeech / HighlightSpokenVerse
        ▼
SpeechViewModel（記住正在唸第幾欄、判斷中英文） ── SpokenText ──► BibleSpeaker（引擎 facade）
        │                                              ├─ 本機：SynthesizeSsmlToStreamAsync → WAV
        │                                              └─ Edge：WebSocket → MP3
        │ VerseChanged(節號)                                       ↓
        ▼                                                    MediaPlayer
MainViewModel.ApplySpeechHighlight ──► VerseCell/VerseLine.IsReadAloud ──► XAML 底色與節號
MainWindow.ScrollToVerse            ──► 把目前念到的那一節捲進視野
```

合成是非同步的，完成後回到 UI 執行緒交給 `MediaPlayer`；`SpeechViewModel` 用 `Dispatcher.BeginInvoke` 回 UI。
每次發聲都遞增一個 generation，手動跳節／停止會讓舊的完成回呼失效，不會多跳一節。
合成或播放失敗時引擎發 `Failed`；若正在用 Edge 且本機可用，`SpeechViewModel` 會自動改用本機、
從同一節重念並在設定視窗留下提示，否則收回停止狀態，按鈕不會卡在「朗讀中」。
Edge 引擎整段朗讀共用同一條 WebSocket，不每節重連；微軟對短時間大量新連線會回 HTTP 429，
遇到時關閉連線並退避重試（約 0.7 秒、1.8 秒），成功後沿用同一條連線。
退回本機後，預設這一輪都留在本機（避免每節都等一次失敗）；使用者可在朗讀設定選擇
「下一章再試 Edge」或「下一節再試 Edge」，讓長篇朗讀自動回到線上語音。再試仍失敗就再次退回本機，
不會停在無聲狀態。停止後重新播放一定先照設定試 Edge。

## 朗讀文字規則

1. **一欄一串**：用正在朗讀那一欄的譯本讀那一欄的章節。對照模式各欄共用卷章、各自譯本；
   自由對照時每欄有自己的卷章。換譯本再按播放就用新譯本。只念這一欄**畫面顯示的節**：
   畫面是 1–5 節就念到第 5 節停止，不會在看不到的地方繼續念；顯示整章才會自動接下一章。
2. **語言自動判斷**：經文含中文（CJK）就用「中文語音」，其餘（KJV、`*charles1917` 等英文譯本）
   用「英文語音」。中英文語音在設定裡分開指定，選了會記住，不必每次手動換。
3. **章開頭**（可關）：只在「這一次朗讀從章的第一節開始」或「自動接到新章」時念。
   中文「創世記，第一章。」、英文「Genesis, chapter 1.」；章號用中文數字／英文單字，
   語音念阿拉伯數字容易斷錯。從章中間某一節開始（含右鍵「朗讀這一節」）不念書名章號，
   才符合設定寫的「每一章開頭」。
4. **節號**（可關）：中文單節「第三節。」、範圍節「第五到十五節。」；英文「Verse 3.」／「Verses 5 to 15.」。
   範圍節（台語版 `5-15`）整段只念一次。
5. **標題節跳過**：詩篇等第 0 節是標題，不算經文，不排進朗讀。
6. **造字區清除**：`U+E000–U+F8FF` 是台語罕字的造字區碼位，語音引擎念不出來，直接去掉；
   換行直接移除（中文換行不是斷詞），其他連續空白（含全形空白）摺成一個半角空格。
7. **讀音以語音引擎為準**：台語譯本沒有台語語音，用華語語音硬念一定不準；
   英文譯本會自動走英文語音，不需要手動切換。

## 狀態機

```
Idle ──播放──► Speaking ──暫停──► Paused
  ▲               │  │             │
  │               │  └──繼續───────┘
  │               │
  └──停止／章末（未開接續）──┘
```

- `Speaking` 時按「播放」＝暫停；`Paused` 時按＝繼續。欄位標頭的「朗讀」對同一欄也遵守這個切換；
  正在念別欄時，按這一欄的「朗讀」是切換到這一欄，不會誤暫停原本那一欄。
- 上一節／下一節：先取消目前發聲，再移動；章首往前＝上一章最後一節，章末往後＝下一章第一節。
- 自動接續：最後一節念完才換章；換章時先請畫面載入新章、捲到第一節，再發聲。
- 使用者自己換卷、換章、換譯本（任何 `Reload`）都會停止朗讀；自動接續走 `_speechNavigating` 旗標，
  不會被自己的換章誤停。

## 設定欄位（`config\settings.json`）

| 欄位 | 型別 | 預設 | 說明 |
|---|---|---|---|
| `SpeechEngine` | string? | `local` | `local`（本機 OneCore）或 `edge`（Edge 線上） |
| `SpeechEdgeRetry` | string? | `never` | Edge 失敗退回本機後何時再試：`never`（本輪不再試）、`chapter`（下一章）、`verse`（下一節） |
| `SpeechLocalChineseVoice` | string? | null | 本機中文語音顯示名稱；null＝自動挑第一個中文語音 |
| `SpeechLocalEnglishVoice` | string? | null | 本機英文語音顯示名稱；null＝自動挑第一個英文語音 |
| `SpeechEdgeChineseVoice` | string? | `zh-TW-HsiaoChenNeural` | Edge 中文語音代碼 |
| `SpeechEdgeEnglishVoice` | string? | `en-US-AriaNeural` | Edge 英文語音代碼 |
| `SpeechVoice` | string? | null | 舊版單一語音欄位；讀取時遷移為本機中文語音，仍會寫回相容值 |
| `SpeechRate` | int? | 0 | 語速 −10（最慢）～10（最快） |
| `SpeechVolume` | int? | 100 | 音量 0–100 |
| `SpeechAutoAdvance` | bool? | true | 章末自動接下一章 |
| `SpeechReadVerseNumbers` | bool? | true | 念節號 |
| `SpeechReadChapterHeading` | bool? | true | 念書名與章號 |

舊版設定檔沒有這些欄位時用預設值，不需要升級程式。

## 介面

- 頂列「查詢」「標記」旁多一顆安靜的「朗讀」：按一下開選單，不設常駐工具列，
  閱讀區不多佔高度。按鈕文字隨狀態變成「朗讀中／已暫停」。
- 選單第一行是現況（書名、章、節、譯本），下面是播放／暫停（閒置時「開始朗讀」）、停止、
  上一節、下一節、多欄時的「從指定欄朗讀」子選單、朗讀設定。禁用狀態由 `SpeechViewModel` 決定。
- **指定欄**：每一欄的譯本列右端都有一顆小「朗讀」，用那一欄的譯本、從那一欄的這一章第一節開始。
  這一欄正在念時再按一次＝暫停，暫停中再按＝繼續；別欄在念時按下去才切換到這一欄重頭念。
  （朗讀選單的「從指定欄朗讀」是明確的開始指令，不跟著切換成暫停。）
  放在譯本列而不是卷章列，因為對照模式只有第 1 欄畫卷章列，其他欄也要有入口。
- **指定章**：先用卷章列翻到要聽的章，再按那一欄的「朗讀」；自由對照每欄各自翻章。
- **指定節**：經文右鍵選單最上面是「只朗讀第 N 節」與「從第 N 節開始朗讀」；
  前者念完這一節就停，後者一路念到這一欄顯示範圍結束（顯示整章時可再接續下一章）。
  範圍節（5–15）整段算一節。
- 正在念的那一節：只標**正在朗讀的那一欄**，淡暖底＋節號轉磚紅。不加左框線、不加列高，避免整頁跳動。
  狀態列同時寫出譯本名，四欄並排時也看得出是哪一欄在念。
- 朗讀設定是一個獨立小視窗（`ShowDialog`，Owner 主視窗）：
  引擎下拉（「本機語音（離線）」／「Edge 線上語音（需網路）」）、中文語音、英文語音、
  語速、音量、三個開關、「試聽中文」「試聽英文」、關閉。試聽會先用掉目前朗讀（停止），
  再念該語言的示範句，所以不必先切換語音也聽得到英文。Edge 失敗改回本機時，視窗會用磚紅色提示，
  不讓使用者以為還在用 Edge。Edge 那行下面是「Edge 失敗後」下拉：本輪改用本機（預設）／
  下一章再試／下一節再試，讓長篇朗讀可自行回到線上語音。沒有安裝任何語音時顯示說明，不讓程式開不起來。
- 鍵盤：焦點不在文字框／經文時，空白鍵切換播放／暫停（從第 1 欄目前位置）。

## 可攜性

朗讀沒有額外資料檔；Windows SDK 投影與 WPF 會併進單一 exe。本機引擎合成中的 WAV、Edge 引擎合成中的 MP3
都暫存在 `%TEMP%\LikeJ.Bibles\speech\`，念完或停止就刪除。可攜版目錄：

```
portable\LikeJ.Bibles\
    LikeJ.Bibles.exe        單一執行檔（self-contained，免安裝 .NET）
    data\聖經\<版本>\*.txt   九個譯本（不含 60 MB 的 json 重建來源）
    data\次經\*.txt
    config\                 第一次關閉程式後產生 settings.json
```

`BibleRepository.ResolveDataRoot` 會從 exe 所在資料夾往上找 `data\聖經`；
`SettingsFile` 在沒有 `bin` 層級時把設定放在 exe 旁的 `config\`，所以整個資料夾複製到別台就能跑。
本機語音是 Windows 元件，複製不過去；到別台若沒有中文語音，朗讀設定會說明要去哪裡安裝。
Edge 引擎不需要安裝語音，但需要網路；整個資料夾複製後，離線仍可正常用本機引擎朗讀。

## 驗證

- `SpokenTextTests`：`Number` 的邊界（10、11、20、101、110、1001、1010）、造字區與空白清理、
  中英文章節開頭文案、範圍節、中文偵測與英文書名。
- `LIKEJ_BIBLES_SPEECH=play` 開程式就開始朗讀（截圖模式會出聲），供 `screenshot.ps1 -Speech`
  與設計審核驗證高亮；可用 `LIKEJ_BIBLES_SPEECH_COLUMN=0–3`、`LIKEJ_BIBLES_SPEECH_VERSE=N`
  指定欄與節，驗證只有那一欄高亮、自由對照各自換章。
- `LIKEJ_BIBLES_SPEECH_ENGINE=edge` 切到 Edge；`LIKEJ_BIBLES_SPEECH_TRACE=1` 會把實際使用的
  Edge 語音與錯誤寫到 `%TEMP%\likej-bibles-speech.log`，用來確認英文經文走英文語音。
- 實機：`publish.ps1` 後從 `bin\LikeJ.Bibles.exe` 以本機 `Microsoft Yating` 與 Edge `曉臻` 念創世記，
  確認暫停／繼續／跳節／自動接續；KJV 確認使用 `Aria`。再跑 `portable.ps1`，
  把 `portable\LikeJ.Bibles` 複製到別的位置啟動。
- `LIKEJ_BIBLES_SPEECH_VOICE`、`LIKEJ_BIBLES_SPEECH_RATE`、`LIKEJ_BIBLES_SPEECH_RETRY`
  （`never`／`chapter`／`verse`）可在驗收時覆寫，不動使用者的設定檔。

## 已知限制

- 台語譯本的讀音不準（沒有台語語音）；英文譯本會自動用英文語音。
- Edge 引擎需要網路，且它用的是微軟朗讀介面（非官方 API），微軟改版就可能失效；失效時自動退回本機。
- Edge 逐節即時合成 MP3，第一節出聲比本機稍慢；換節時不會預先抓下一節。
- Edge 同一段朗讀共用一條連線；連續快速開始／停止多次仍可能遇到 429，程式會退避重試，重試失敗才回本機。
- 每節都即時合成一次，經文很長時每節之間會有極短的換氣停頓；這是刻意的，方便跳節與高亮。
- 本機 OneCore 的線上／自然語音要在 Windows 設定另外安裝；沒安裝時清單只有機器內建的那幾個。
- 語音引擎的取樣率與音質由 Windows 與語音套件決定，程式不處理音訊後製。
