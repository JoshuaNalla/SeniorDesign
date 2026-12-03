namespace Tests;
using System.Net;
using SeniorDesign.src.VideoCollection;
using static Tests.CameraTestHelpers;

// TS-1: Verifies that the app connects to the GoPro over USB and WiFi, builds the right camera address
// for each, and reports failed or cancelled connections.
[Trait("Suite", "TS-1")]
public class TS1_CameraConnectionTests
{
    // TC-1.1 (Unit): Verify that the system builds the camera's USB address 172.27.189.51 from the
    // serial number C0000123456789. (SF-1.3, SNF-IN-2.1)
    [Fact]
    public void ForUsb_BuildsAddressFromSerial()
    {
        Assert.Equal("172.27.189.51", CameraConnectionOptions.ForUsb("C0000123456789").Host);
    }

    // TC-1.2 (Unit): Verify that the system rejects a serial number shorter than three characters. (SF-1.3)
    [Fact]
    public void ForUsb_SerialShorterThanThreeChars_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => CameraConnectionOptions.ForUsb("12"));
    }

    // TC-1.3 (Unit): Verify that a WiFi connection uses the GoPro access point address, 10.5.5.9 on port 8080.
    // (SF-1.3, SNF-IN-2.1)
    [Fact]
    public void ForWifiAp_UsesGoProAccessPointDefaults()
    {
        var o = CameraConnectionOptions.ForWifiAp();
        Assert.Equal("10.5.5.9", o.Host);
        Assert.Equal(TransportType.WifiAp, o.Transport);
        Assert.Equal(new Uri("http://10.5.5.9:8080"), o.BaseUri);
    }

    // TC-1.4 (Unit): Verify that connecting over USB sends the wired control command to the camera.
    // (SF-1.3, SNF-IN-2.1)
    [Fact]
    public async Task Connect_OverUsb_EnablesWiredControl()
    {
        var (cam, stub) = Make(TransportType.Usb);
        await cam.ConnectAsync();
        Assert.Equal("/gopro/camera/control/wired_usb?p=1", Path(stub.Requests.Single()));
    }

    // TC-1.5 (Unit): Verify that connecting over WiFi sends no requests to the camera. (SF-1.3)
    [Fact]
    public async Task Connect_OverWifi_SendsNothing()
    {
        var (cam, stub) = Make(TransportType.WifiAp);
        await cam.ConnectAsync();
        Assert.Empty(stub.Requests);
    }

    // TC-1.6 (Unit): Verify that the system reports an error when the camera refuses wired USB control. (SF-1.3)
    [Fact]
    public async Task Connect_OverUsb_CameraError_Throws()
    {
        var (cam, _) = Make(TransportType.Usb, Always(HttpStatusCode.ServiceUnavailable));
        await Assert.ThrowsAsync<HttpRequestException>(() => cam.ConnectAsync());
    }

    // TC-1.7 (Unit): Verify that when wired USB control is already enabled (GoPro returns 500 to wired_usb?p=1)
    // and the camera responds to media list, ConnectAsync succeeds.
    [Fact]
    public async Task Connect_OverUsb_AlreadyEnabled_SucceedsWhenResponsive()
    {
        var (cam, stub) = Make(TransportType.Usb, req =>
            Path(req) == "/gopro/camera/control/wired_usb?p=1"
                ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"media":[]}""") });

        await cam.ConnectAsync();

        Assert.Equal(
            new[] { "/gopro/camera/control/wired_usb?p=1", "/gopro/media/list" },
            stub.Requests.Select(Path));
    }
}
