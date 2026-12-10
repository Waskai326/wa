using Fx3uMonitor.Communication;
using Xunit;

namespace Fx3uMonitor.Tests;

public sealed class Fx3uProtocolTests
{
    [Fact]
    public void BuildReadYCommand_MatchesSpecification()
    {
        byte[] actual = Fx3uProtocol.BuildReadYCommand();
        byte[] expected = { 0x02, 0x30, 0x30, 0x30, 0x41, 0x30, 0x30, 0x32, 0x03, 0x36, 0x36 };

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void BuildReadXCommand_MatchesSpecification()
    {
        byte[] actual = Fx3uProtocol.BuildReadXCommand();
        byte[] expected = { 0x02, 0x30, 0x30, 0x30, 0x38, 0x30, 0x30, 0x32, 0x03, 0x35, 0x44 };

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(0, true, "02 37 30 30 30 35 03 46 46")]
    [InlineData(0, false, "02 38 30 30 30 35 03 30 30")]
    [InlineData(1, true, "02 37 30 31 30 35 03 30 30")]
    [InlineData(1, false, "02 38 30 31 30 35 03 30 31")]
    [InlineData(2, true, "02 37 30 32 30 35 03 30 31")]
    [InlineData(2, false, "02 38 30 32 30 35 03 30 32")]
    [InlineData(3, true, "02 37 30 33 30 35 03 30 32")]
    [InlineData(3, false, "02 38 30 33 30 35 03 30 33")]
    [InlineData(4, true, "02 37 30 34 30 35 03 30 33")]
    [InlineData(4, false, "02 38 30 34 30 35 03 30 34")]
    [InlineData(5, true, "02 37 30 35 30 35 03 30 34")]
    [InlineData(5, false, "02 38 30 35 30 35 03 30 35")]
    [InlineData(6, true, "02 37 30 36 30 35 03 30 35")]
    [InlineData(6, false, "02 38 30 36 30 35 03 30 36")]
    [InlineData(7, true, "02 37 30 37 30 35 03 30 36")]
    [InlineData(7, false, "02 38 30 37 30 35 03 30 37")]
    [InlineData(8, true, "02 37 30 38 30 35 03 30 37")]
    [InlineData(8, false, "02 38 30 38 30 35 03 30 38")]
    [InlineData(9, true, "02 37 30 39 30 35 03 30 38")]
    [InlineData(9, false, "02 38 30 39 30 35 03 30 39")]
    [InlineData(10, true, "02 37 30 41 30 35 03 31 30")]
    [InlineData(10, false, "02 38 30 41 30 35 03 31 31")]
    [InlineData(11, true, "02 37 30 42 30 35 03 31 31")]
    [InlineData(11, false, "02 38 30 42 30 35 03 31 32")]
    [InlineData(12, true, "02 37 30 43 30 35 03 31 32")]
    [InlineData(12, false, "02 38 30 43 30 35 03 31 33")]
    [InlineData(13, true, "02 37 30 44 30 35 03 31 33")]
    [InlineData(13, false, "02 38 30 44 30 35 03 31 34")]
    [InlineData(14, true, "02 37 30 45 30 35 03 31 34")]
    [InlineData(14, false, "02 38 30 45 30 35 03 31 35")]
    [InlineData(15, true, "02 37 30 46 30 35 03 31 35")]
    [InlineData(15, false, "02 38 30 46 30 35 03 31 36")]
    public void BuildForceYCommand_All32Commands_MatchSpecification(int pointIndex, bool turnOn, string expectedHex)
    {
        byte[] actual = Fx3uProtocol.BuildForceYCommand(pointIndex, turnOn);
        Assert.Equal(expectedHex, Fx3uProtocol.FormatHex(actual));
    }

    [Fact]
    public void ParseIoStates_5584WithValidChecksum_DecodesExpectedBits()
    {
        // "5584" + ETX(0x03) -> Checksum = 0x35 + 0x35 + 0x38 + 0x34 + 0x03 = 0xD9 ("D9" = 44 39)
        byte[] response = { 0x02, 0x35, 0x35, 0x38, 0x34, 0x03, 0x44, 0x39 };

        bool[] states = Fx3uProtocol.ParseIoStates(response, verifyChecksum: true);

        bool[] expected =
        {
            true,  false, true,  false, // 0, 1, 2, 3  -> 0, 2 ON
            true,  false, true,  false, // 4, 5, 6, 7  -> 4, 6 ON
            false, false, true,  false, // 10,11,12,13 -> 12 ON (index 10)
            false, false, false, true   // 14,15,16,17 -> 17 ON (index 15)
        };

        Assert.Equal(expected, states);
    }

    [Fact]
    public void ParseIoStates_InvalidChecksum_ThrowsFormatException()
    {
        // 需求檔範例筆誤之 Checksum (43 33) 應被驗證攔截
        byte[] responseWithBadChecksum = { 0x02, 0x35, 0x35, 0x38, 0x34, 0x03, 0x43, 0x33 };

        Assert.Throws<FormatException>(() => Fx3uProtocol.ParseIoStates(responseWithBadChecksum, verifyChecksum: true));
    }

    [Fact]
    public void FormatPointName_UsesOctalAddressing()
    {
        Assert.Equal("Y0", Fx3uProtocol.FormatPointName("Y", 0));
        Assert.Equal("Y7", Fx3uProtocol.FormatPointName("Y", 7));
        Assert.Equal("Y10", Fx3uProtocol.FormatPointName("Y", 8));
        Assert.Equal("Y17", Fx3uProtocol.FormatPointName("Y", 15));
    }
}
