using System.IO.Ports;

namespace Fx3uMonitor.Communication;

/// <summary>
/// 獨立的三菱 PLC FX3U 序列埠通訊類別（9600, 7, Even, 1）。
/// 與 UI 控制項完全分離，內部透過號誌鎖定確保輪詢讀取與強制寫入不會交錯搶佔序列埠。
/// </summary>
public sealed class Fx3uSerialClient : IDisposable
{
    private const int DefaultBaudRate = 9600;
    private const int DefaultDataBits = 7;
    private const int DefaultTimeoutMs = 800;

    private readonly SemaphoreSlim _ioLock = new(1, 1);
    private SerialPort? _serialPort;
    private bool _disposed;

    /// <summary>
    /// 取得目前是否已開啟序列埠連線。
    /// </summary>
    public bool IsConnected => _serialPort is { IsOpen: true };

    /// <summary>
    /// 取得或設定讀取回應時是否驗證 Checksum（預設為 true）。
    /// </summary>
    public bool VerifyResponseChecksum { get; set; } = true;

    /// <summary>
    /// 通訊紀錄事件（傳送/接收之 Raw Hex 封包或異常資訊）。
    /// </summary>
    public event Action<string>? LogMessage;

    /// <summary>
    /// 取得目前本機可用的 COM Port 名稱清單。
    /// </summary>
    public static string[] GetAvailablePorts()
    {
        string[] ports = SerialPort.GetPortNames();
        Array.Sort(ports, StringComparer.OrdinalIgnoreCase);
        return ports;
    }

    /// <summary>
    /// 開啟指定 COM Port 並套用三菱 FX3U 標準序列埠參數（9600, 7, Even, 1）。
    /// </summary>
    public void Connect(string portName, int timeoutMs = DefaultTimeoutMs)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(portName))
        {
            throw new ArgumentException("請選擇有效的 COM Port。", nameof(portName));
        }

        _ioLock.Wait();
        try
        {
            ClosePortInternal();

            var port = new SerialPort(portName.Trim(), DefaultBaudRate, Parity.Even, DefaultDataBits, StopBits.One)
            {
                ReadTimeout = timeoutMs,
                WriteTimeout = timeoutMs,
                Handshake = Handshake.None,
                DtrEnable = true,
                RtsEnable = true
            };

            try
            {
                port.Open();
            }
            catch (UnauthorizedAccessException ex)
            {
                port.Dispose();
                throw new UnauthorizedAccessException(
                    $"{portName} 正被其他程式佔用（例如另一個 Fx3uMonitor 視窗、GX Works2 或序列埠監控工具），請先關閉佔用程式後再重試。",
                    ex);
            }
            catch
            {
                port.Dispose();
                throw;
            }
            port.DiscardInBuffer();
            port.DiscardOutBuffer();
            _serialPort = port;

            Log($"已連線至 {port.PortName} (9600, 7, E, 1)");
        }
        finally
        {
            ReleaseIoLockSafely();
        }
    }

    /// <summary>
    /// 關閉序列埠連線。
    /// </summary>
    public void Disconnect()
    {
        if (_disposed)
        {
            return;
        }

        _ioLock.Wait();
        try
        {
            string? portName = _serialPort?.PortName;
            ClosePortInternal();
            if (!string.IsNullOrEmpty(portName))
            {
                Log($"已中斷 {portName} 連線");
            }
        }
        finally
        {
            ReleaseIoLockSafely();
        }
    }

    /// <summary>
    /// 同步讀取 X0~X17（共 16 點）狀態。
    /// </summary>
    public bool[] ReadX0ToX17()
    {
        byte[] command = Fx3uProtocol.BuildReadXCommand();
        byte[] response = ExecuteReadTransaction(command, Fx3uProtocol.ReadResponseLength);
        return Fx3uProtocol.ParseIoStates(response, VerifyResponseChecksum);
    }

    /// <summary>
    /// 非同步讀取 X0~X17（共 16 點）狀態。
    /// </summary>
    public async Task<bool[]> ReadX0ToX17Async(CancellationToken cancellationToken = default)
    {
        byte[] command = Fx3uProtocol.BuildReadXCommand();
        byte[] response = await ExecuteReadTransactionAsync(command, Fx3uProtocol.ReadResponseLength, cancellationToken)
            .ConfigureAwait(false);
        return Fx3uProtocol.ParseIoStates(response, VerifyResponseChecksum);
    }

    /// <summary>
    /// 同步讀取 Y0~Y17（共 16 點）狀態。
    /// </summary>
    public bool[] ReadY0ToY17()
    {
        byte[] command = Fx3uProtocol.BuildReadYCommand();
        byte[] response = ExecuteReadTransaction(command, Fx3uProtocol.ReadResponseLength);
        return Fx3uProtocol.ParseIoStates(response, VerifyResponseChecksum);
    }

    /// <summary>
    /// 非同步讀取 Y0~Y17（共 16 點）狀態。
    /// </summary>
    public async Task<bool[]> ReadY0ToY17Async(CancellationToken cancellationToken = default)
    {
        byte[] command = Fx3uProtocol.BuildReadYCommand();
        byte[] response = await ExecuteReadTransactionAsync(command, Fx3uProtocol.ReadResponseLength, cancellationToken)
            .ConfigureAwait(false);
        return Fx3uProtocol.ParseIoStates(response, VerifyResponseChecksum);
    }

    /// <summary>
    /// 同步強制設定指定 Y 接點為 ON 或 OFF。
    /// </summary>
    /// <param name="pointIndex">點位索引 0..15（依序對應 Y0~Y7、Y10~Y17）。</param>
    /// <param name="turnOn">true 为 ON；false 为 OFF。</param>
    public void ForceY(int pointIndex, bool turnOn)
    {
        byte[] command = Fx3uProtocol.BuildForceYCommand(pointIndex, turnOn);
        byte[] response = ExecuteReadTransaction(command, expectedResponseLength: 1);
        ValidateAckResponse(pointIndex, turnOn, response[0]);
    }

    /// <summary>
    /// 非同步強制設定指定 Y 接點為 ON 或 OFF。
    /// </summary>
    public async Task ForceYAsync(int pointIndex, bool turnOn, CancellationToken cancellationToken = default)
    {
        byte[] command = Fx3uProtocol.BuildForceYCommand(pointIndex, turnOn);
        byte[] response = await ExecuteReadTransactionAsync(command, expectedResponseLength: 1, cancellationToken)
            .ConfigureAwait(false);
        ValidateAckResponse(pointIndex, turnOn, response[0]);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ClosePortInternal();
        _ioLock.Dispose();
    }

    private byte[] ExecuteReadTransaction(byte[] command, int expectedResponseLength)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _ioLock.Wait();
        try
        {
            SerialPort port = EnsureConnectedPort();
            port.DiscardInBuffer();

            Log($"TX: {Fx3uProtocol.FormatHex(command)}");
            port.Write(command, 0, command.Length);

            byte[] buffer = ReadExactBytes(port, expectedResponseLength);
            Log($"RX: {Fx3uProtocol.FormatHex(buffer)}");
            return buffer;
        }
        finally
        {
            ReleaseIoLockSafely();
        }
    }

    private async Task<byte[]> ExecuteReadTransactionAsync(
        byte[] command,
        int expectedResponseLength,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                SerialPort port = EnsureConnectedPort();
                port.DiscardInBuffer();

                Log($"TX: {Fx3uProtocol.FormatHex(command)}");
                port.Write(command, 0, command.Length);

                byte[] buffer = ReadExactBytes(port, expectedResponseLength, cancellationToken);
                Log($"RX: {Fx3uProtocol.FormatHex(buffer)}");
                return buffer;
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            ReleaseIoLockSafely();
        }
    }

    private SerialPort EnsureConnectedPort()
    {
        if (_serialPort is not { IsOpen: true })
        {
            throw new InvalidOperationException("尚未連線至 PLC 序列埠。");
        }
        return _serialPort;
    }

    private static byte[] ReadExactBytes(SerialPort port, int count, CancellationToken cancellationToken = default)
    {
        var buffer = new byte[count];
        int totalRead = 0;

        while (totalRead < count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int read = port.Read(buffer, totalRead, count - totalRead);
            if (read <= 0)
            {
                throw new TimeoutException($"序列埠讀取未完成（已讀取 {totalRead}/{count} bytes）。");
            }
            totalRead += read;
        }

        return buffer;
    }

    private static void ValidateAckResponse(int pointIndex, bool turnOn, byte ackByte)
    {
        if (ackByte == Fx3uProtocol.Ack)
        {
            return;
        }

        string pointName = Fx3uProtocol.FormatPointName("Y", pointIndex);
        string action = turnOn ? "ON" : "OFF";

        if (ackByte == Fx3uProtocol.Nak)
        {
            throw new InvalidOperationException($"PLC 拒絕強制寫入指令（NAK 0x15）：{pointName} {action}。");
        }

        throw new InvalidOperationException(
            $"強制寫入 {pointName} {action} 收到非預期回應：0x{ackByte:X2}（預期 ACK 0x06）。");
    }

    private void ClosePortInternal()
    {
        if (_serialPort is null)
        {
            return;
        }

        try
        {
            if (_serialPort.IsOpen)
            {
                _serialPort.Close();
            }
        }
        finally
        {
            _serialPort.Dispose();
            _serialPort = null;
        }
    }

    private void ReleaseIoLockSafely()
    {
        try
        {
            _ioLock.Release();
        }
        catch (ObjectDisposedException)
        {
            // Dispose() 已於關閉期間釋放號誌
        }
    }

    private void Log(string message)
    {
        LogMessage?.Invoke(message);
    }
}
