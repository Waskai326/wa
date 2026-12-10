using System.Globalization;
using System.Text;

namespace Fx3uMonitor.Communication;

/// <summary>
/// 三菱 PLC FX3U 程式埠（Programming Port）序列通訊協定編解碼器。
/// </summary>
public static class Fx3uProtocol
{
    public const byte Stx = 0x02;
    public const byte Etx = 0x03;
    public const byte Ack = 0x06;
    public const byte Nak = 0x15;

    public const int PointCount = 16;
    public const int ReadResponseLength = 8;

    private const string ReadXAddress = "0080";
    private const string ReadYAddress = "00A0";
    private const string ReadTwoBytesLength = "02";

    /// <summary>
    /// 建立讀取 X0~X17（共 16 點）狀態的指令封包。
    /// </summary>
    public static byte[] BuildReadXCommand() => BuildReadCommand(ReadXAddress, ReadTwoBytesLength);

    /// <summary>
    /// 建立讀取 Y0~Y17（共 16 點）狀態的指令封包。
    /// </summary>
    public static byte[] BuildReadYCommand() => BuildReadCommand(ReadYAddress, ReadTwoBytesLength);

    /// <summary>
    /// 建立強制設定單一 Y 接點 ON/OFF 的指令封包。
    /// </summary>
    /// <param name="pointIndex">點位索引 0..15（依序對應 Y0~Y7、Y10~Y17）。</param>
    /// <param name="turnOn">true 為強制 ON（指令 '7'）；false 為強制 OFF（指令 '8'）。</param>
    public static byte[] BuildForceYCommand(int pointIndex, bool turnOn)
    {
        if (pointIndex < 0 || pointIndex >= PointCount)
        {
            throw new ArgumentOutOfRangeException(nameof(pointIndex), pointIndex, "點位索引必須介於 0 與 15 之間。");
        }

        char commandCode = turnOn ? '7' : '8';
        string payload = $"{commandCode}{pointIndex:X2}05";
        return BuildFramedPacket(payload);
    }

    /// <summary>
    /// 解析讀取 X0~X17 或 Y0~Y17 的 8-byte 回傳封包為 16 點布林陣列。
    /// 索引 0..7 對應 0~7，索引 8..15 對應八進位 10~17。
    /// </summary>
    public static bool[] ParseIoStates(ReadOnlySpan<byte> response, bool verifyChecksum = true)
    {
        if (response.Length != ReadResponseLength)
        {
            throw new FormatException($"讀取回應長度錯誤：預期 {ReadResponseLength} bytes，實際 {response.Length} bytes。");
        }

        if (response[0] != Stx || response[5] != Etx)
        {
            throw new FormatException("讀取回應框架錯誤：缺少正確的 STX (0x02) 或 ETX (0x03)。");
        }

        if (verifyChecksum)
        {
            byte expectedChecksum = CalculateChecksum(response.Slice(1, 5));
            byte actualChecksum = ParseTwoHexAsciiBytes(response[6], response[7]);
            if (expectedChecksum != actualChecksum)
            {
                throw new FormatException(
                    $"Checksum 驗證失敗：預期 0x{expectedChecksum:X2}，實際收到 0x{actualChecksum:X2}。");
            }
        }

        int highNibbleByte0 = ParseHexDigit((char)response[1]); // 點位 4..7
        int lowNibbleByte0 = ParseHexDigit((char)response[2]);  // 點位 0..3
        int highNibbleByte1 = ParseHexDigit((char)response[3]); // 點位 14..17 (index 12..15)
        int lowNibbleByte1 = ParseHexDigit((char)response[4]);  // 點位 10..13 (index 8..11)

        var states = new bool[PointCount];
        FillNibbleStates(states, offset: 0, lowNibbleByte0);
        FillNibbleStates(states, offset: 4, highNibbleByte0);
        FillNibbleStates(states, offset: 8, lowNibbleByte1);
        FillNibbleStates(states, offset: 12, highNibbleByte1);
        return states;
    }

    /// <summary>
    /// 計算 FX3U 協定 Checksum（STX 之後至 ETX 含之位元組總和 mod 256）。
    /// </summary>
    public static byte CalculateChecksum(ReadOnlySpan<byte> bodyThroughEtx)
    {
        int sum = 0;
        foreach (byte b in bodyThroughEtx)
        {
            sum += b;
        }
        return (byte)(sum & 0xFF);
    }

    /// <summary>
    /// 將點位索引（0..15）格式化為三菱八進位接點名稱（例如 X0~X7、X10~X17 或 Y0~Y7、Y10~Y17）。
    /// </summary>
    public static string FormatPointName(string prefix, int pointIndex)
    {
        if (pointIndex < 0 || pointIndex >= PointCount)
        {
            throw new ArgumentOutOfRangeException(nameof(pointIndex), pointIndex, "點位索引必須介於 0 與 15 之間。");
        }

        return $"{prefix}{Convert.ToString(pointIndex, 8)}";
    }

    /// <summary>
    /// 將位元組序列轉為大寫十六進位字串（以空白分隔），供通訊紀錄使用。
    /// </summary>
    public static string FormatHex(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
        {
            return string.Empty;
        }

        var sb = new StringBuilder(bytes.Length * 3 - 1);
        for (int i = 0; i < bytes.Length; i++)
        {
            if (i > 0)
            {
                sb.Append(' ');
            }
            sb.Append(bytes[i].ToString("X2", CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    private static byte[] BuildReadCommand(string startAddressHex, string lengthHex)
    {
        string payload = $"0{startAddressHex}{lengthHex}";
        return BuildFramedPacket(payload);
    }

    private static byte[] BuildFramedPacket(string asciiPayload)
    {
        int payloadLen = asciiPayload.Length;
        // [STX] + [payload] + [ETX] + [2-byte ASCII Checksum]
        var packet = new byte[1 + payloadLen + 1 + 2];
        packet[0] = Stx;

        for (int i = 0; i < payloadLen; i++)
        {
            packet[1 + i] = (byte)asciiPayload[i];
        }

        int etxIndex = 1 + payloadLen;
        packet[etxIndex] = Etx;

        byte checksum = CalculateChecksum(packet.AsSpan(1, payloadLen + 1));
        string checksumAscii = checksum.ToString("X2", CultureInfo.InvariantCulture);
        packet[etxIndex + 1] = (byte)checksumAscii[0];
        packet[etxIndex + 2] = (byte)checksumAscii[1];

        return packet;
    }

    private static void FillNibbleStates(bool[] states, int offset, int nibble)
    {
        for (int bit = 0; bit < 4; bit++)
        {
            states[offset + bit] = (nibble & (1 << bit)) != 0;
        }
    }

    private static int ParseHexDigit(char c)
    {
        if (c >= '0' && c <= '9') return c - '0';
        if (c >= 'A' && c <= 'F') return c - 'A' + 10;
        if (c >= 'a' && c <= 'f') return c - 'a' + 10;
        throw new FormatException($"無效的十六進位字元：'{c}'。");
    }

    private static byte ParseTwoHexAsciiBytes(byte highChar, byte lowChar)
    {
        int high = ParseHexDigit((char)highChar);
        int low = ParseHexDigit((char)lowChar);
        return (byte)((high << 4) | low);
    }
}
