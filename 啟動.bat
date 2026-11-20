@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

if not exist "bin\LikeJ.Bibles.exe" (
    echo 尚未建立可執行檔，正在發佈到 bin ...
    powershell -NoProfile -ExecutionPolicy Bypass -File "tests\tools\publish.ps1"
    if errorlevel 1 (
        echo.
        echo 發佈失敗。請確認已安裝 .NET 10 SDK，且網路可還原套件。
        pause
        exit /b 1
    )
)

start "" "bin\LikeJ.Bibles.exe"
