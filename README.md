> 敬畏耶和華是智慧的開端，認識至聖者便是聰明。
>
> *The fear of the LORD is the beginning of wisdom: and the knowledge of the holy is understanding.*
>
> ——箴言 9:10

# LikeJ 聖經

Windows 桌面聖經軟體，正體中文介面，.NET 10 + WPF。
以紙張色調與出版物排版為基調，為長時間讀經、跨譯本對照與講道預備而設計。目前持續開發中。

![兩欄對照](docs/images/compare.png)

## 功能

- **九個正典譯本**：現代台語漢文（2021）、巴克禮台漢本（1933）、和合本（2010，上帝版／神版）、
  和合本（1919，上帝版）、新標點和合本（神版）、現代中文譯本（2019）、恢復本、英王欽定本（1611）。
- **次經**：以諾一書、禧年書，中英版本可讀、可搜尋。
- **多欄對照**：同章 2–4 欄並排、逐節對齊；「自由」模式可讓每一欄停在不同章；也有單欄專注閱讀。
- **多頁籤**：每頁記住自己的卷章、譯本與模式，可拖曳排序，關閉後再開仍會還原。
- **查詢與搜尋**：右上角同一個輸入框，`約3:16`、`詩23`、`創1:1-5` 直接跳轉；
  看不懂就當關鍵字全文搜尋，可換搜尋譯本，命中字以磚紅標示。
- **全滑鼠導覽**：書名開經卷索引、章號開章號表，`‹ ›` 逐章移動；卷章列不隨經文捲走。
- **標記與複製**：卷章、經節、文字三種標記與分類；點節號選取整段，右鍵複製可帶經文參照。
- **朗讀**：預設 Windows 內建 OneCore 語音，可切換 Edge 線上語音；中英文分開指定語音，
  支援暫停、跳節、章末接續，朗讀中的節會高亮。
- **猶太曆**：自製希伯來曆，六千年表、安息年與禧年週期、節期卡；人物與事件直接標在年格。
- **人物年表**：生歿年表、橫向年代圖、聖經大事、世界歷史，以及可新增／編輯／刪除的自訂人物與事件。
- **閱讀設定**：字級、字型、粗體；記住上次的卷章、譯本、模式、視窗位置與大小。

## 畫面

| 四欄對照 | 單欄閱讀 |
| --- | --- |
| ![四欄對照](docs/images/four-columns.png) | ![單欄閱讀](docs/images/single.png) |

| 猶太曆與節期 | 人物年表 |
| --- | --- |
| ![猶太曆](docs/images/calendar.png) | ![人物年表](docs/images/people.png) |

## 快速開始

系統需求：Windows 10（2004 以上）或 Windows 11，x64。
建置需要 .NET 10 SDK（第一次發佈用）；發佈後的 exe 是自足單檔，目標電腦不必安裝 .NET。

1. 取得專案（clone 或下載 ZIP）。
2. 雙擊 `啟動.bat`。第一次會先發佈到 `bin\`，之後直接開啟。

> 專案不附經文資料：`data\聖經`、`data\次經` 要自己準備，程式才讀得到聖經（見〈譯本來源〉）。

或使用開發模式：

```powershell
dotnet build src\LikeJ.Bibles.slnx
dotnet test  src\LikeJ.Bibles.slnx
dotnet run   --project src\LikeJ.Bibles.App
```

## 操作說明

### 查詢與選取

| 查詢框按 Enter | 點節號選取 |
| --- | --- |
| ![查詢與全文搜尋](docs/images/search.png) | ![選取與複製](docs/images/selection.png) |

- 右上角同一個查詢框：`約3:16`、`詩23`、`創1:1-5` 看得懂就跳經文，看不懂就搜全文；
  可換搜尋譯本，命中字以磚紅標示。聚焦時全選，直接打字即可換段。
- 點節號選取一節，Shift 點另一節選整段；右鍵可複製經文、帶參照，或加入標記。
  底部會出現「已選 N 節 · 複製」。

### 經卷與章號

| 經卷索引 | 章號表 |
| --- | --- |
| ![經卷索引](docs/images/book-index.png) | ![章號表](docs/images/chapter-index.png) |

- 書名與章號都是按鈕；`‹ ›` 逐章移動，卷章列不隨經文捲走。
- 查詢結果與標記清單按右鍵，可在新頁籤或以新欄開啟，也可帶回指定欄；
  以新欄開啟最多四欄，會自動切到自由對照。
- Esc 依序關閉搜尋、索引與面板。

### 朗讀

![朗讀中的經節](docs/images/speech.png)

- 底部狀態列按「朗讀」開始；朗讀中的節會高亮，章末可自動接續。
- 預設 Windows 內建 OneCore 語音，可切換 Edge 線上語音；中英文可分開指定語音。

## 目錄

```
src\LikeJ.Bibles.Core\   經文模型、解析、搜尋、曆法、年表（不引用 WPF）
src\LikeJ.Bibles.App\    WPF 介面、朗讀、曆法與人物面板
tests\                   xUnit 測試與 UI 驗證腳本
data\聖經\               九個正典譯本（txt）
data\次經\               以諾一書、禧年書
data\人物\               人物、事件、生歿、世界歷史與自訂資料（TSV）
docs\                    設計文件與 README 用圖
config\                  settings.json（關閉程式時產生）
bin\                     發佈產物：單一自足 exe
```

## 發佈

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\publish.ps1
```

產生 `bin\LikeJ.Bibles.exe`（自足、單檔）。經文與人物資料不複製進 `bin`，程式執行時讀專案根的
`data\`；把 exe 搬到別台時要一起帶 `data\聖經`、`data\次經`、`data\人物`
（或設定 `LIKEJ_BIBLES_DATA`）。

需要「整個資料夾複製就能用」的可攜版時：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\portable.ps1
```

> 目前可攜版只打包 `data\聖經` 與 `data\次經`；人物年表需要的 `data\人物` 請自行一併複製。

## 譯本來源

九個正典譯本依下列來源取得，再整理成 `data\聖經\<版本>\<卷名>.txt`；版本代號與節數見
`docs\03-經文資料規格.md`。

| 譯本 | 資料出處 |
| --- | --- |
| 和合本（2010，神版） | [香港聖經公會和合本修訂版][rcuv]（RCUV1） |
| 新標點和合本（神版） | [香港聖經公會和合本修訂版][rcuv]（CUNP1） |
| 和合本（2010，上帝版） | [信望愛信仰與聖經資源中心][fhl] |
| 和合本（1919，上帝版） | [信望愛信仰與聖經資源中心][fhl] |
| 恢復本 | [信望愛信仰與聖經資源中心][fhl] |
| 現代中文譯本（2019） | [信望愛信仰與聖經資源中心][fhl] |
| 現代台語漢文（2021） | [信望愛信仰與聖經資源中心][fhl] |
| 巴克禮台漢本（1933） | [信望愛信仰與聖經資源中心][fhl] |
| 英王欽定本（1611） | [信望愛信仰與聖經資源中心][fhl]（公有領域） |

次經版本：以諾一書（中文）取自 [聖言 Verbum](https://legeverbum.com/) 的自譯；以諾一書（Charles 1917）
取自同站的 [英文逐節](https://legeverbum.com/r/apocrypha/enoch/1)；禧年書（Charles 1917）取自
[sacred-texts.com](https://sacred-texts.com/bib/jub/)，禧年書（中文）為黃根春《基督教典外文獻》舊約篇第四冊。
詳細出處與限制見 `docs\07-次經資料規格.md`。

**GitHub 上的專案沒有附經文資料。** `data\` 不進版控，clone 下來只有程式碼與文件；
`data\聖經`、`data\次經`、`data\人物` 都要自行準備（格式見 `docs\03`、`docs\07`、`docs\10`）。
各譯本權利屬原翻譯與出版機構，本專案不隨附、也不代為散布。

[rcuv]: https://rcuv.hkbs.org.hk/
[fhl]: https://bible.fhl.net/
