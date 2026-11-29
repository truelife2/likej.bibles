# AGENTS.md

給後續 OpenCode session 的作業指引。只寫「不看就會做錯」的事；背景與理由在 `docs\`。

## 專案現況

Windows 桌面聖經軟體（正體中文介面），.NET 10 + WPF。目前是 M1／M2 的骨架：
九個譯本（含英文 KJV）、讀法（對照／自由）與欄數（1–4 欄）分開設定、全滑鼠卷章導覽（經卷索引／章號表）、
多頁籤查經（自動記住每頁位置）、字級／字型／粗體調整、記住上次狀態、點節號整段選取後右鍵複製（可帶參照）、
參照查詢與全文搜尋（同一個 Enter，可換搜尋版本）、經文可選取複製、錯誤就近、空狀態、十字架圖示、台語罕字字型 fallback、
六千年曆法與節期、人物年表（事件住曆法年格）與人物生歿年表（62 位、AM 生卒享年、含十二族長、在埃及與王國列王；
年份只標得出由聖經推導的，出埃及以後的絕對年先不標；人物清單是**獨立視窗**（可縮放、有邊框、記住上次大小），可切換人物（生歿＋歷史事件）、橫向生歿年代圖、
聖經大事清單與世界歷史清單；出生與去世留在人物資料；人物／聖經事件／人物事件／世界歷史都可新增、編輯、刪除，
新事件存回 TSV 後直接進曆法；年格事件標籤的 tooltip 會列出該年全部事件，聖經人物與自訂人物標籤也各有 tooltip 清單；
同年事件合併、年份與經文直接可點，曆法人物卡／事件卡可拖移，節期卡只跟年份移動；
另有「自訂」清單，分自訂人物（生、歿日期，可再加年＋事件）與獨立自訂事件；
兩者都會進曆法，自訂人物在曆法用藍色顯示，年格寫「姓名 生／歿／事件名」）。
進度與下一步看 `docs\06-工作記錄.md`；設計理由看 `docs\01`–`04`。
設計文件索引：`docs\README.md`。

## 語言

- 對話、文件、UI 文字、commit 訊息：**正體中文**。
- 程式碼：識別字、檔名、專案名、資料夾、測試方法名一律**英文**（例：`BibleReference.TryParse`、`Parses_reference`）。
- 例外：`data\聖經` 與卷名檔案本身是中文，照原樣使用。

## 常用指令

```powershell
dotnet build src\LikeJ.Bibles.slnx
dotnet test  src\LikeJ.Bibles.slnx
dotnet test  src\LikeJ.Bibles.slnx --filter "FullyQualifiedName~BibleRepositoryTests"
dotnet run   --project src\LikeJ.Bibles.App
powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\publish.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\screenshot.ps1 -Tag review
.\啟動.bat        # 沒有 bin 會先發佈再啟動
```

- `screenshot.ps1` 讓程式自己用 `RenderTargetBitmap` 把客戶區輸出成 PNG（`LIKEJ_BIBLES_SCREENSHOT`），
  不靠螢幕擷取，所以 GPU／DWM 擋 `PrintWindow` 時仍可用；可加 `-Width/-Height`（驗最小尺寸）
  與 `-Reference "拉6:9"`（換經文，會設 `LIKEJ_BIBLES_REFERENCE`）。截圖不含原生標題列。
  人物／事件表單另外有 `-PersonLifeForm 1`、`-WorldEventForm 1`、`-SacredEventForm 1`
  （會自動開曆法，面板留在曆法圖層才拍得到；獨立人物視窗與日期彈出月曆拍不到）。

- 一次只開一個實例（`Mutex Local\LikeJ.Bibles.SingleInstance`）；重複啟動會把現有視窗帶到前面，
  截圖模式（`LIKEJ_BIBLES_SCREENSHOT`）例外，否則背景有實例時就截不到圖。
- 方案檔是 `src\LikeJ.Bibles.slnx`，不要搬回根目錄。
- 發佈產物在 `bin\`：只有 `LikeJ.Bibles.exe`（單一檔，self-contained）。
  經文資料**不再複製進 `bin`**（第二十三輪）：執行時讀專案根 `data\聖經`（`ResolveDataRoot` 優先 `<bin 的上一層>\data\聖經`）。
  不要加 `PublishTrimmed`（WPF 不支援，會建置失敗）；衛星資源已鎖 `en`。

## 架構不變量

- `LikeJ.Bibles.Core` **不得引用 WPF**；所有解析、查詢、排序邏輯放 Core 並用測試驗證。
- 資料根目錄由呼叫端注入（`new BibleRepository(dataRoot)`）；解析順序：`LIKEJ_BIBLES_DATA` → 執行檔在 `bin` 底下時優先 `<bin 的上一層>\data\聖經`（專案根，與 `config\settings.json` 同一套定位） → 往上找 `data\聖經`。
- 不建資料庫、不做索引快取；先量測再優化。
- `data\次經` 放正典以外的書卷（目前有以諾一書、禧年書，各中英兩個版本），格式與 `data\聖經` 相同，
  但 `BibleRepository.Versions`（七個正典譯本）與 `BibleBooks.All`（66 卷）都不含它，
  App 目前讀不到；規格、來源與授權見 `docs\07-次經資料規格.md`。
- 經文資料留在專案根：`data\聖經\<版本>` 是執行資料、`data\聖經\json`（60 MB）是重建來源，兩者都不進 `bin`。
  把 `bin` 搬到別台時要一起帶 `data\聖經` 與 `data\人物`（或設 `LIKEJ_BIBLES_DATA`；
  人物年表由資料根的同層推出）。
- `data\人物\人物年表.tsv` 是人物自己的事件（TSV、九欄：人物、別名、期別、事件、西元年、希伯來年、依據、經文、備註），由 `PersonTimeline` 讀寫；
  只有 `期別＝族長` 的事件會進曆法年格（`HasScriptureDatableYear`）。
- `data\人物\聖經事件.tsv` 是聖經大事（TSV、七欄：事件、期別、西元年、希伯來年、依據、經文、備註），由 `SacredEvents` 讀寫；
  事件本身就是主角，不掛在人物底下；每一筆都依自己的希伯來年進曆法年格，不分期別。
- `data\人物\生歿年表.tsv` 是生歿年表（TSV、九欄），由 `PersonLives` 讀寫（App 只能新增／編輯，不提供刪除）；
  `data\人物\世界歷史.tsv` 是世界史時間點（TSV、四欄），由 `WorldHistory` 讀寫，目前只留第一次與第二次世界大戰兩筆；
  `data\人物\自訂人物.tsv` 是使用者自己加的人物（TSV、四欄：姓名、生日期、歿日期、備註），由 `CustomPeople` 讀寫；
  `data\人物\自訂事件.tsv` 是使用者自己加的獨立事件（TSV、三欄：事件、西元日期、備註），由 `CustomEvents` 讀寫；
  `data\人物\自訂人物事件.tsv` 是自訂人物底下的年＋事件（TSV、四欄：姓名、事件、西元日期、備註），由 `CustomPersonEvents` 讀寫；七者都不進 `bin`。
  格式、四級依據與限制見 `docs\10-人物年表.md`。

## 經文資料：五個必踩的坑

1. **範圍節不可拆**：`民1:5` 在台語版是 `5-15 經文…`（5–15 節共用），查 5 要整段回傳。
2. **缺節不是 bug**：檔頭 `缺節：` 是該譯本本來就沒有，不要重抓。
3. **詩篇第 0 節**是標題（`recover` 等），不算缺節。其他譯本把詩題寫在第 1 節開頭
   （`rcuv`／`ttvhl2021`／`tghg` 是〔〕、`unv` 是（）、`tcv2019` 沒有），不要把〔〕移掉。
4. **檔頭譯本名稱不可信**：`ttvhl2021`／`rcuv`／`tghg`／`unv` 的 txt 檔頭都誤標「（台語漢字）」；
   顯示名稱用 `BibleRepository.Versions`。
5. **簡寫衝突**：`約`＝約翰福音、`約一`＝約翰一書、`書`＝約書亞記；比對必須「完全相等」優先於「前綴」。

其他：`.txt` 是 UTF-8 無 BOM、一節一行，正規表達式見 `docs\03-經文資料規格.md`。
`rcuv` 的註腳直接夾在經文裡（`( [ 3.16] …)`），`BibleTextFile` 解析時已移除；其他譯本沒有。
`json\` 是原始快取，**不要修改**；裡面的 `bible_text` 帶 `<WG…>` 與 `{}` 標記，重建時要清掉（規則見
`G:\impl\feb.pptx\src\FebPptx\Bible\BibleText.cs`）。

## 環境陷阱

- 這台機器的 `powershell.exe` 是 **5.1**，`Get-Content`／`Set-Content` 預設不是 UTF-8：
  讀寫中文一律加 `-Encoding UTF8` 或用 `[IO.File]::ReadAllText($p,[Text.Encoding]::UTF8)`。
  看到亂碼不代表檔案壞掉。
- `tests\tools\*.ps1` 存成 **UTF-8 with BOM**（5.1 靠 BOM 判定編碼；沒有 BOM 會被當 ANSI，
  中文會亂碼甚至語法錯誤）。不要再用「ASCII only、中文只能用 `[char]0x…`」那套繞法。
- 特殊字需「Open Han Bible TC」（已安裝：`%LOCALAPPDATA%\Microsoft\Windows\Fonts\Open Han Bible TC-2024.09.10.ttf`）。
  驗收時要看 `ttvhl2021` 民數記這類含造字區的經文。

## 編輯公約

- 顏色、字級、間距只放 `src\LikeJ.Bibles.App\Themes\Design.xaml`，頁面不要寫死色碼。
- 動視覺前先跑 `screenshot.ps1` 留底；改完再截一次比對，不要只憑 XAML 判斷。
  需要專業設計意見時，用 `design-review` 子代理（只看不改，會自己截圖）；
  「高」嚴重度的項目要修完或明確寫下不修的理由。
- 新功能若牽涉資料格式、架構或視覺，先更新 `docs\` 對應文件，再改程式。
- 收工前至少跑 `dotnet build` + `dotnet test`；動到發佈流程就再跑一次 `publish.ps1` 並檢查 `bin` 內容。
- `bin\`、`obj\`、`src\**\bin` 都是產物，可刪可重建。
- 專案根目錄只留 `.gitignore`、`AGENTS.md`、`README.md`、`啟動.bat`。
  一次性的驗證腳本寫到 `%TEMP%`，用完就刪；要長期留的放 `tests\tools\`（ASCII only、寫進 `docs\05`）。
