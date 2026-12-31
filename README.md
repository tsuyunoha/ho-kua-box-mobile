# 好看櫃手機版（只能觀看）

## 拿到 ZIP 的人

- 需要 Windows 10 或 11，不用安裝。先把 ZIP 整個解壓縮到固定的資料夾，再執行 `HoKuaBoxMobile.exe`。
- 出現「Windows 已保護您的電腦」時，按「更多資訊」→「仍要執行」（程式沒有付費的數位簽章）。
- 更新：右下角圖示按「結束」，把新版解壓縮覆蓋到原本的資料夾。網址、資料夾清單和外觀設定都會保留。

## 使用方法

1. 電腦執行 `HoKuaBoxMobile.exe`（沒有這個檔案就先執行 `build.bat`）。自己開啟會出現視窗；開機自動啟動時只在右下角，按一下圖示就會打開視窗。
2. 按「新增資料夾」選要開放的資料夾，選完立刻生效。第一次啟動跳出權限詢問時按「是」，程式會自己設定防火牆。
3. 要在外面看才需要做：
   - 電腦和手機都裝 [Tailscale](https://tailscale.com/download)、登入同一個帳號。
   - 按視窗上的「分享電腦 IP」，在打開的網頁點這台電腦右邊的「⋯」→ Edit subnet routes → 勾選 IP → Save。
   - 到路由器把電腦的 IP 固定（DHCP 保留），IP 變了手機會連不到。
4. 安裝手機 APP：手機連同一個 Wi-Fi，按「產生 QRCode」再掃。
   - iPhone：分享 → 加入主畫面（打開「以網頁 App 打開」）。
   - Android：右上角「⋮」→ 加到主畫面。
5. 手機要看的時候，電腦（別睡眠）和這個程式要開著。

QRCode 旁邊會寫目前是哪種網址，手機圖示只記得安裝時的那個：

| 網址 | 在家（同一個 Wi-Fi） | 外出 |
|---|---|---|
| 在家、外出都能用（分享 IP 之後） | 不用開 Tailscale | 手機打開 Tailscale |
| 在家也要開 Tailscale（還沒分享 IP） | 要開 Tailscale | 要開 Tailscale |
| 僅限同一 Wi-Fi（電腦沒開 Tailscale） | 不用開 Tailscale | 連不到 |

### 這些設定是做什麼用的

| 設定 | 用途 |
|---|---|
| Tailscale | 在外面時，安全地連回家裡的電腦 |
| 分享電腦 IP | 在家和外出用同一個網址；在家直接走 Wi-Fi，外出才經過 Tailscale |
| Edit subnet routes 勾選 IP | 同意上面的分享，沒勾就不會生效。只分享這台電腦，不含家裡其他裝置 |
| 路由器固定電腦的 IP | 避免 IP 改變，手機圖示連不到 |
| Disable key expiry（可不設） | 登入不會過期，不用定期重新登入。裝置遺失時要到裝置頁移除 |
| VPN On Demand（可不設） | iPhone 外出時自動打開 Tailscale。不設的話，外出要看時自己打開就好 |

VPN On Demand 的設法：Tailscale App → 右上角頭像 → VPN On Demand，行動網路選 Always，Wi-Fi 選 Except On 並加入家裡的 Wi-Fi。

### 手機連不到時

依序檢查：電腦有沒有睡眠或關機、程式有沒有開、外出時手機的 Tailscale 有沒有開、電腦的 IP 有沒有變、Tailscale 登入有沒有過期（在 [裝置頁](https://login.tailscale.com/admin/machines) 對電腦和手機選 Disable key expiry 就不會過期）。

### 開放的範圍

只有清單裡的資料夾，手機才看得到。不用設定 Windows 的「右鍵 → 內容 → 共用」。

### 手機重新整理

在清單頁最上面往下拉再放開。電腦新增資料夾後，手機會跳出提示。

### 加到手機主畫面（移除後要加回來也是這樣做）

- iPhone：用 Safari 開網址 → 按「分享」按鈕 →「加入主畫面」→「加入」。
- Android：用 Chrome 開網址 → 右上角「⋮」→「加到主畫面」。

只要 `key.txt` 沒刪，網址就和原本一樣。圖示換過但手機還是舊的，先移除再重新加入。

## 注意

- 只讀取檔案，不更動任何東西。開放的資料夾存在 `folders.txt`。
- 只在家用網路或 Tailscale 使用（網頁本身沒有加密，不要在路由器開放連接埠）。`key.txt` 是通行碼，刪掉會重新產生。
- 改完 `src`：先按右下角「結束」，再開啟程式，它會自己重新編譯。只改 `app.html` 或 `web`：手機往下拉重新整理就好。
- 手機連不上又沒有錯誤訊息時，可能是防毒軟體或路由器擋住。搬移資料夾後要手動開一次程式（會再詢問一次權限），防火牆和開機自動啟動就會改到新位置。
- 只有圖片的資料夾會直接打開看；圖片旁邊還有影片或子資料夾時，清單會多一行「看圖片」。

## 檔案分工（只需要開和修改有關的檔案）

手機畫面：`app.html`（畫面上有哪些元件、載入哪些檔案）和 `web`

| 要改什麼 | 檔案 |
|---|---|
| 載入畫面、更新進度條 | app.html（連不到電腦時的等待在 web/list.js 的 `update`） |
| 外觀、主題顏色 | web/style.css |
| 共用工具、開關全螢幕檢視、返回按鈕的顯示 | web/common.js |
| 影片和聲音：播放、控制列、進度條、音量、鎖屏控制 | web/player.js |
| 影片上的手勢：快轉、亮度、音量、縮放 | web/gestures.js |
| 漫畫：長條、單頁 | web/comic.js |
| 主題、字型、字體大小的設定 | web/look.js |
| 資料夾清單、左右滑換資料夾、下拉重新整理、新資料夾提示 | web/list.js（最後載入，負責啟動） |

電腦端：`src`（C# 5 語法，全部一起編譯，新增 .cs 檔不用改設定）

| 要改什麼 | 檔案 |
|---|---|
| 視窗行為、滑鼠、開放的資料夾、右下角圖示、讀寫 gui.ini | src/Ho-kua-box-mobile.cs |
| 視窗畫面、使用說明文字、設定頁 | src/Paint.cs |
| 開機自動啟動、防火牆、連線網址、分享電腦 IP、啟動伺服器、自動編譯 | src/Setup.cs |
| 視窗字型（讀 woff2） | src/Fonts.cs |
| QRCode 產生 | src/Qr.cs |
| 伺服器：網址、清單、傳送檔案、檔案類型 | src/PhoneServer.cs |
| 封面：挑選、縮小、影片封面 | src/Covers.cs |

其他

| 要改什麼 | 檔案 |
|---|---|
| 做給別人的 ZIP（輸出到 `Release`，內附字型，不含 key.txt、folders.txt、gui.ini） | package.bat（只能用英數字元） |
| 手動編譯（還沒有 exe 時用） | build.bat（只能用英數字元） |
| 圖示（exe、右下角、iPhone 主畫面） | ho-kua-box.ico、ho-kua-box.png |
| 字型、影片封面的來源 | 有 `fonts` 資料夾就先用（只有 ZIP 裡有），否則借用 `../ho-kua-box` 的字型和 `UserData`；視窗字型先找 `../claude-manager/fonts` |
