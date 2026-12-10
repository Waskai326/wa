using System.Text.Json;
using Fx3uMonitor.Station3;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Fx3uMonitor.Forms;

/// <summary>
/// 機電整合丙級第三題「3D 數位孿生（虛實同動 / 純模擬）」視窗。
/// 透過 WebView2 載入本地 Three.js 場景並與 FX3U PLC 即時同步。
/// </summary>
public sealed class DigitalTwinForm : Form
{
    private const string VirtualHostName = "fx3u.local";

    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    private bool _webViewReady;
    private string? _pendingJsonMessage;

    public DigitalTwinForm(bool initiallyConnected)
    {
        InitializeComponent();
        Load += async (_, _) => await InitializeWebViewAsync(initiallyConnected);
    }

    public void UpdatePlcState(bool connected, bool[] xStates, bool[] yStates, Station3Snapshot? snapshot)
    {
        string directionText = snapshot?.LatchedDirection switch
        {
            GrooveDirection.Left => "左側凹槽",
            GrooveDirection.Right => "右側凹槽",
            _ => "待判別"
        };

        var payload = new
        {
            type = "plcState",
            connected,
            isEmergencyStopped = snapshot?.IsEmergencyStopped ?? false,
            modeText = snapshot?.ModeDisplayText ?? (connected ? "已連線" : "未連線"),
            stepDescription = snapshot?.StepDescription ?? "待機 / 機械原點",
            latchedDirection = directionText,
            totalCompletedCount = snapshot?.TotalCompletedCount ?? 0,
            continuousProgress = snapshot?.ContinuousCycleProgress ?? 0,
            x = xStates,
            y = yStates
        };

        string json = JsonSerializer.Serialize(payload);
        SendJsonToWebView(json);
    }

    public void SetDisconnected()
    {
        var payload = new
        {
            type = "plcState",
            connected = false,
            isEmergencyStopped = false,
            modeText = "未連線",
            stepDescription = "尚未連線至 FX3U PLC",
            latchedDirection = "待判別",
            totalCompletedCount = 0,
            continuousProgress = 0,
            x = Array.Empty<bool>(),
            y = Array.Empty<bool>()
        };
        SendJsonToWebView(JsonSerializer.Serialize(payload));
    }

    private void InitializeComponent()
    {
        Text = "機丙第三題 — 3D 數位孿生 (Three.js 虛實同動 / 純模擬)";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(1020, 700);
        Size = new Size(1180, 800);
        BackColor = Color.FromArgb(210, 239, 255);

        Controls.Add(_webView);
    }

    private async Task InitializeWebViewAsync(bool initiallyConnected)
    {
        try
        {
            string userDataFolder = Path.Combine(Path.GetTempPath(), "Fx3uMonitor_WebView2");
            CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
            await _webView.EnsureCoreWebView2Async(env);

            string wwwrootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                VirtualHostName,
                wwwrootPath,
                CoreWebView2HostResourceAccessKind.Allow);

            _webView.CoreWebView2.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess)
                {
                    return;
                }

                _webViewReady = true;
                string initialMode = initiallyConnected ? "live" : "sim";
                _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { type = "setMode", mode = initialMode }));

                if (_pendingJsonMessage is not null)
                {
                    _webView.CoreWebView2.PostWebMessageAsJson(_pendingJsonMessage);
                    _pendingJsonMessage = null;
                }
            };

            _webView.Source = new Uri($"https://{VirtualHostName}/digital-twin.html");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"無法初始化 3D 數位孿生 WebView2 視窗：{ex.Message}\n請確認系統已安裝 Microsoft Edge WebView2 Runtime。",
                "3D 視窗初始化失敗",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void SendJsonToWebView(string json)
    {
        if (IsDisposed)
        {
            return;
        }

        if (!_webViewReady || _webView.CoreWebView2 is null)
        {
            _pendingJsonMessage = json;
            return;
        }

        _webView.CoreWebView2.PostWebMessageAsJson(json);
    }
}
