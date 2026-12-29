# 好看櫃手機版（只能觀看）

電腦執行一次 `autostart.bat`，之後登入 Windows 就自動在背景啟動，手機連同一個 Wi-Fi 直接開 APP（再執行一次＝關閉自動啟動並停掉伺服器）。第一次用 `autostart.bat` 顯示的網址「加入主畫面」。要臨時手動開就用 `start.bat`。搬移資料夾後需重新開啟自動啟動。

- 讀取桌面版目前的媒體庫（`../ho-kua-box/UserData/settings.json`），不更動任何檔案。
- 只在家用網路使用（沒有加密）。`key.txt` 是通行碼，刪掉會重新產生。

| 要改什麼 | 檔案 |
|---|---|
| 伺服器、清單、傳送檔案 | server.ps1（只能用英數字元） |
| 開機自動啟動 | autostart.bat、autostart.ps1（只能用英數字元） |
| 手機畫面（播放手勢、全螢幕、鎖定畫面控制、主題設定） | app.html |
| 字型（芫荽、粉圓、霞鶩文楷） | 借用 `../ho-kua-box/app/web/fonts`，由 server.ps1 傳送 |
