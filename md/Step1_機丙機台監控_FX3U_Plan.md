# Step1 機丙機台監控 (三菱 PLC FX3U) 實作計畫書

- **需求來源**：[Step1.機丙機台監控_FX3U.txt](file:///C:/Users/User/Documents/anti/%E9%9C%80%E6%B1%82/Step1.%E6%A9%9F%E4%B8%99%E6%A9%9F%E5%8F%B0%E7%9B%A3%E6%8E%A7_FX3U.txt)
- **分析紀錄**：[Step1_分析與規劃過程.md](file:///C:/Users/User/Documents/anti/md/Step1_%E5%88%86%E6%9E%90%E8%88%87%E8%A6%8F%E5%8A%83%E9%81%8E%E7%A8%8B.md)
- **開發工具**：C# / Visual Studio 2026
- **規劃日期**：2026-12-10

---

## 1. 專案目標與功能範圍

建立一套 Windows 桌面監控介面，透過 RS-232 / USB-to-RS422（序列埠）連接真實 **三菱 PLC FX3U**，提供即時 I/O 狀態監視與 Y 接點強制輸出控制：

1. **讀取監控功能（32 顆燈號）**：
   - 顯示 `X0~X7`、`X10~X17`（16 點輸入）與 `Y0~Y7`、`Y10~Y17`（16 點輸出）。
   - 狀態為 `ON` 時亮綠燈；狀態為 `OFF` 時燈號熄滅（暗色/灰燈）。
2. **強制輸出功能（16 顆按鈕）**：
   - 對應 `Y0~Y7`、`Y10~Y17`。
   - 系統於畫面上持續記錄目前從 PLC 讀取到的 Y 接點狀態；點擊任一 Y 按鈕時，若目前讀取狀態為 `OFF` 則發送該點 `ON` 指令，反之若為 `ON` 則發送 `OFF` 指令。
3. **通訊獨立封裝**：
   - 將序列埠連線管理與 FX3U 協定封包編解碼獨立為單一通訊類別，與 UI 層徹底分離。

---

## 2. 技術選型與專案結構建議

### 2.1 開發環境與套件
- **IDE**：Visual Studio 2026
- **目標框架建議**：`.NET 8.0` / `.NET 10.0`（`net8.0-windows` 或對應 VS 2026 預設 LTS）WinForms 應用程式（亦可依偏好改用 WPF）。
- **序列埠套件**：`System.IO.Ports`（NuGet 套件，若採 .NET Core / .NET 8+ 需安裝此套件；若採 .NET Framework 4.8 則已內建）。
- **環境提醒**：目前本機檢查僅見 `.NET 5.0 / 6.0 Runtime`，尚未安裝 .NET SDK 與預設路徑之 Visual Studio；建立專案時需於備有 Visual Studio 2026（含「.NET 桌面開發」工作負載）的環境進行，或先補齊對應 SDK。

### 2.2 建議方案目錄結構
```text
Fx3uMonitor/
├── Fx3uMonitor.sln
├── Fx3uMonitor/
│   ├── Fx3uMonitor.csproj
│   ├── Program.cs
│   ├── Communication/
│   │   ├── Fx3uSerialClient.cs      # 獨立的 FX3U 序列埠通訊類別
│   │   └── PlcPointState.cs         # (可選) X/Y 16點狀態結構與八進位點位定義
│   ├── Forms/
│   │   └── MainForm.cs              # 主監控視窗 (COM 設定、32 燈號、16 按鈕、通訊狀態)
│   └── Controls/
│       └── StatusLamp.cs            # 自訂圓形指示燈控制項 (綠燈 ON / 熄滅 OFF)
└── Fx3uMonitor.Tests/               # 單元測試 (封包組裝、Checksum、ASCII 位元解析)
    └── Fx3uProtocolTests.cs
```

---

## 3. 通訊協定規格設計（`Fx3uSerialClient`）

### 3.1 序列埠連線參數
| 參數 | 設定值 | 說明 |
| :--- | :--- | :--- |
| PortName | 使用者於 UI 選擇（如 `COM1`, `COM3`） | 透過 `SerialPort.GetPortNames()` 動態列出 |
| BaudRate | `9600` | 依規格書第 9 行 |
| DataBits | `7` | 依規格書第 10 行 |
| Parity | `Parity.Even` | 依規格書第 11 行 |
| StopBits | `StopBits.One` | 依規格書第 12 行 |
| ReadTimeout / WriteTimeout | 建議 `500 ms ~ 1000 ms` | 避免 PLC 未回應或斷線時卡死 |

### 3.2 封包指令集與公式化設計
不必在程式碼中硬寫死 34 組 byte 陣列，建議以統一的協定編碼函式產生（同時可由單元測試驗證與規格書 100% 一致）：

1. **Checksum 計算規則**：
   $$\text{Checksum} = \left(\sum \text{Bytes}[\text{STX 之後} \dots \text{ETX 含}]\right) \bmod 256$$
   結果格式化為 2 位大寫十六進位 ASCII 字元（例如 `0x66` $\rightarrow$ `0x36, 0x36`）。

2. **讀取 X0~X17 / Y0~Y17**：
   - **讀取 Y0~Y17**：起始位址 `"00A0"`，長度 `"02"`（2 bytes）
     - 產生封包：`02 30 30 30 41 30 30 32 03 36 36`
   - **讀取 X0~X17**：起始位址 `"0080"`，長度 `"02"`（2 bytes）
     - 產生封包：`02 30 30 30 38 30 30 32 03 35 44`
   - **回傳封包解析**（`[0x02] + [4 ASCII Hex] + [0x03] + [2 ASCII Checksum]`，共 8 bytes）：
     - 驗證首尾控制碼（`STX=0x02`, `ETX=0x03`）與 Checksum（注意：需求檔範例 `02 35 35 38 34 03 43 33` 的 Checksum 為範例筆誤，真實資料 `"5584"` 的正確 Checksum 應為 `0xD9` 即 `44 39`）。
     - 4 個 ASCII Hex 字元解碼對應表（`bitIndex` 0~15 依序對應點位 `0~7, 10~17`）：
       - `char[0]`（高半位元組）：bit 0~3 $\rightarrow$ 點位 `4, 5, 6, 7`
       - `char[1]`（低半位元組）：bit 0~3 $\rightarrow$ 點位 `0, 1, 2, 3`
       - `char[2]`（高半位元組）：bit 0~3 $\rightarrow$ 點位 `14, 15, 16, 17`
       - `char[3]`（低半位元組）：bit 0~3 $\rightarrow$ 點位 `10, 11, 12, 13`
     - 注：需求檔第 30~33 行 X 區文字誤植為 Y 且 `35` 誤植為 `X4, X7`（應為 `X4, X6`），解析函式共用同一套位元邏輯即可正確處理 X 與 Y。

3. **強制 Y0~Y17 ON/OFF**：
   - 指令碼：`0x37`（`'7'` = Force ON）、`0x38`（`'8'` = Force OFF）。
   - 位址公式：對於點位索引 $i \in [0, 15]$（對應 `Y0~Y7`, `Y10~Y17`），位址字串為 `{i:X2}05`（小端序位址 `0x0500 + i`）。
     - 例如 `Y0` ($i=0$) $\rightarrow$ `"0005"`；`Y12` ($i=10$) $\rightarrow$ `"0A05"`；`Y17` ($i=15$) $\rightarrow$ `"0F05"`。
   - **回傳處理**：讀取 1 byte 回應，預期為 `0x06`（ACK）代表成功；若收到 `0x15`（NAK）或超時則回報錯誤。

### 3.3 `Fx3uSerialClient` 類別公開介面規劃
```csharp
public sealed class Fx3uSerialClient : IDisposable
{
    public bool IsConnected { get; }
    public event Action<string>? LogMessage; // 供除錯/監看 Raw Hex 封包

    public void Connect(string portName);
    public void Disconnect();

    // 讀取 16 點狀態：bool[16] 索引 0..7 對應 X0..X7/Y0..Y7，索引 8..15 對應 X10..X17/Y10..Y17
    public bool[] ReadX0ToX17();
    public bool[] ReadY0ToY17();

    // 強制寫入：pointIndex 0..15 對應 Y0..Y7, Y10..Y17
    public void ForceY(int pointIndex, bool turnOn);
}
```
- **執行緒安全**：內部使用 `SemaphoreSlim(1, 1)` 或 `lock (_syncRoot)` 保護所有序列埠「清空緩衝 $\rightarrow$ 寫入指令 $\rightarrow$ 讀取完整回應」交易流程，避免背景輪詢（Polling）與使用者按下強制按鈕同時交錯發送導致封包錯亂。
- **讀取緩衝處理**：序列埠通訊屬串流機制，不可只呼叫一次 `Read` 即假設收齊 8 bytes，需實作迴圈讀取直到收到完整定長封包（讀取回應為 8 bytes、強制回應為 1 byte）或超過 Timeout，並於每次送出指令前 `DiscardInBuffer()` 清除殘留雜訊。

---

## 4. UI 介面與互動流程設計

### 4.1 畫面配置規劃
1. **頂部連線控制列**：
   - `ComboBox`：選擇 COM Port（附「重新整理埠號」按鈕）。
   - `Button`：「連線 / 斷線」切換按鈕。
   - `Label` / 狀態指示：顯示連線狀態（已連線 / 未連線 / 通訊逾時）與最後更新時間。
2. **X 輸入監控區（X0~X7、X10~X17，共 16 燈）**：
   - 分兩排或兩組呈現（`X0~X7` 與 `X10~X17`），每點含標籤與圓形指示燈。
   - ON = 亮綠燈（如 `Color.LimeGreen`）；OFF = 熄滅（如 `Color.FromArgb(45, 45, 48)` 或深灰）。
3. **Y 輸出監控與控制區（Y0~Y7、Y10~Y17，共 16 燈 + 16 按鈕）**：
   - 每個 Y 點位成對顯示：**指示燈**（反映 PLC 實際讀取到的狀態）+ **控制按鈕**（如 `Y0` ~ `Y17`）。
   - 按鈕提示或文字可顯示目前狀態（如 `Y0 (OFF)` / `Y0 (ON)`），確保符合需求「畫面上會記錄目前讀取到的 Y 狀態」。
4. **底部通訊紀錄區（可收合或精簡列表）**：
   - 顯示最近發送/接收的 Hex 封包或錯誤訊息（例如 `TX: 02 30 ...` / `RX: 02 35 ...`），方便實機連線除錯。

### 4.2 輪詢與按鈕操作流程
```text
[背景輪詢迴圈 (每 150ms ~ 200ms)]
   ├── 取得通訊鎖 -> ReadX0ToX17() -> 更新 X0~X17 狀態與燈號
   └── 取得通訊鎖 -> ReadY0ToY17() -> 更新畫面記錄的 _currentYStates[16] 與 Y0~Y17 燈號

[使用者點擊 Y_i 按鈕]
   ├── 確認已連線
   ├── 讀取畫面上目前記錄的狀態：bool current = _currentYStates[i];
   ├── 決定目標指令：bool targetOn = !current;
   ├── 非同步呼叫 Task.Run(() => _plc.ForceY(i, targetOn))  (避免 UI 凍結)
   └── 成功後立即觸發一次 ReadY0ToY17() 刷新畫面狀態與燈號
```
- **防連點保護**：按下按鈕發送指令期間暫時鎖定該按鈕（或顯示等待），待寫入與重讀完成後恢復，避免連續點擊在狀態尚未回讀前重複送出相同指令。

---

## 5. 分階段實作與驗證計畫

### 階段一：建立專案與核心通訊類別
1. 於 Visual Studio 2026 建立 C# WinForms 專案（及單元測試專案）。
2. 實作 `Fx3uSerialClient`，包含：
   - 9600, 7, Even, 1 串列埠組態設定。
   - Read X / Read Y / Force Y 指令建構器與 Checksum 計算。
   - ASCII Hex 4 字元轉 `bool[16]` 位元解析器。
   - `SemaphoreSlim` / `lock` 交易互斥鎖與逾時/異常處理。

### 階段二：單元測試驗證（無須實體 PLC 即可執行）
針對 [Step1.機丙機台監控_FX3U.txt](file:///C:/Users/User/Documents/anti/%E9%9C%80%E6%B1%82/Step1.%E6%A9%9F%E4%B8%99%E6%A9%9F%E5%8F%B0%E7%9B%A3%E6%8E%A7_FX3U.txt) 所列全部指令進行位元級比對測試：
- 驗證 `BuildReadYCommand()` 輸出等於 `02 30 30 30 41 30 30 32 03 36 36`。
- 驗證 `BuildReadXCommand()` 輸出等於 `02 30 30 30 38 30 30 32 03 35 44`。
- 驗證 `BuildForceYCommand(0..15, true/false)` 共 32 組輸出與需求檔第 37~83 行完全逐位元組相符。
- 驗證 `"5584"` 解析結果：點位 `0, 2, 4, 6, 12(index 10), 17(index 15)` 為 `true`，其餘為 `false`。

### 階段三：UI 介面整合與非同步輪詢
1. 實作 `StatusLamp` 自訂控制項（綠燈/熄滅）。
2. 建立 `MainForm`，完成 32 燈號 + 16 按鈕動態排列與事件綁定。
3. 串接背景 `Task` / `PeriodicTimer` 輪詢與按鈕非同步寫入邏輯，確保跨執行緒更新 UI 使用 `Invoke` 且關閉視窗時正確取消輪詢並釋放 `SerialPort`。

### 階段四：實機（或虛擬序列埠模擬器）測試
1. **虛擬 COM Port 模擬測試**：若實機尚未接線，可用 `com0com` + 簡易模擬回應腳本測試 32 燈號顯示與切換邏輯。
2. **真實三菱 FX3U PLC 聯機測試**：
   - 依序測試連線/斷線、X0~X17 外部訊號觸發亮燈、Y0~Y17 強制 ON/OFF 輸出與燈號同步。
   - 驗證拔線/斷電等異常狀況下的 Timeout 提示與自動停止/重連表現。

---

## 6. 實作前待確認事項

在開始撰寫 C# 程式碼前，請確認以下 3 項偏好設定：
1. **UI 框架**：採用 **WinForms**（推薦，工控介面開發快且直覺）或 **WPF**？
2. **目標框架**：`.NET 8 / .NET 10 (Windows)`（Visual Studio 2026 現代主流）或 `.NET Framework 4.8`？
3. **輪詢週期與專案位置**：輪詢間隔預設 `200 ms` 是否合適？專案是否直接建立在 `c:\Users\User\Documents\anti\` 目錄下？
