using PhoneMirror.Core;

namespace PhoneMirror.Tests;

public class ParserTests
{
    [Fact]
    public void Reads_every_kind_of_device_line()
    {
        var devices = AdbParser.ParseDevices(
            "* daemon started successfully\r\nList of devices attached\r\n" +
            "192.0.2.5:45501      offline product:x model:SM_G991U device:o1q transport_id:3\r\n" +
            "adb-TEST123-abCD12 (2)._adb-tls-connect._tcp device product:x model:SM_G991U device:o1q transport_id:5\r\n" +
            "TEST123\tunauthorized\r\n\r\n");
        Assert.Equal(["offline", "device", "unauthorized"], devices.Select(d => d.State));
        Assert.Equal("adb-TEST123-abCD12 (2)._adb-tls-connect._tcp", devices[1].Serial);
        Assert.Equal("SM G991U", devices[1].Model);
        Assert.Null(devices[2].Model);
    }

    [Fact]
    public void Reads_connect_services_and_skips_pairing()
    {
        var services = AdbParser.ParseConnectServices(
            "List of discovered mdns services\r\nadb-TEST123-abCD12\t_adb-tls-connect._tcp\t192.0.2.5:38603\r\n" +
            "adb-TEST123-abCD12\t_adb-tls-pairing._tcp\t192.0.2.5:40000\r\n");
        Assert.Equal(new AdbService("adb-TEST123-abCD12", "192.0.2.5:38603"), Assert.Single(services));
    }

    [Theory]
    [InlineData("adb-TEST123-abCD12", "TEST123")]
    [InlineData("adb-TEST-123-abCD12._adb-tls-connect._tcp", "TEST-123")]
    [InlineData("adb-TEST123-abCD12 (2)._adb-tls-connect._tcp", "TEST123")]
    [InlineData("192.0.2.5:38603", null)]
    [InlineData("TEST123", null)]
    public void Finds_hardware_serial_in_wireless_name(string name, string? expected) =>
        Assert.Equal(expected, AdbParser.SerialFromWirelessName(name));
}
