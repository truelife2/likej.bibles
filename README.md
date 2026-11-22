# likej.bibles

Windows 桌面聖經軟體（正體中文介面），.NET 10 + WPF。開發中：目前是可執行的骨架。

## 快速開始

```powershell
.\啟動.bat        # 首次會發佈到 bin\，之後直接開程式
```

或開發模式：

```powershell
dotnet run --project src\LikeJ.Bibles.App
```

## 目前可用

- 右上角「查詢」：輸入 `約3:16`、`詩23`、`創1:1-5`、`民1:5-15`，按 Enter 載入；
  點進輸入框會全選，直接打字即可換段。格式錯了只會換底部提示，不會清掉目前經文。
- 兩欄固定對照：現代台語漢文（2021）／和合本（2010，上帝版）；可在下拉換成其他七個譯本（含英文 KJV、和合本2010 神版、新標點和合本神版）。
- 範圍節整段呈現（例：`民1:5-15`），不會被拆開。

## 目錄

```
AGENTS.md      給 AI session 的作業指引（先讀這個）
docs\          設計文件：願景、架構、資料規格、UI、工作流程
src\           LikeJ.Bibles.Core（經文模型／解析）＋ LikeJ.Bibles.App（WPF）
tests\         xUnit 測試；tests\tools 放發佈腳本
data\聖經\      六個中文／台語譯本（txt 為主，json 為原始快取）
bin\           發佈產物：單一自足 exe（可重建；經文資料讀專案根 data\聖經）
```

## 發佈

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\publish.ps1
```

產生 `bin\LikeJ.Bibles.exe`（自足、單檔、免安裝 .NET）。經文資料不再複製進 `bin`，
程式執行時讀專案根 `data\聖經`；把 exe 搬到別台時要連 `data\聖經` 一起帶（或設 `LIKEJ_BIBLES_DATA`）。

## 資料授權

經文抓取自 bible.fhl.net。各譯本有版權，公開發佈前需確認授權（詳見 `docs\03-經文資料規格.md`）。
