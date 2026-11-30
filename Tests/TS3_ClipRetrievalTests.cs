namespace Tests;
using System.Net;
using SeniorDesign.src.VideoCollection;
using static Tests.CameraTestHelpers;

// TS-3: Verifies that the app lists the clips stored on the camera and downloads them to local storage.
[Trait("Suite", "TS-3")]
public class TS3_ClipRetrievalTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("courtside-ts3-").FullName;
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static Func<HttpRequestMessage, HttpResponseMessage> Json(string json)
        => _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };

    // TC-3.1 (Unit): Verify that the system reads the camera's media list and returns each clip with its
    // folder and file name. (SF-5.2)
    [Fact]
    public async Task ListClips_ParsesMediaList()
    {
        // """...""" is a raw string literal, so you can write JSON without escaping quotes.
        var json = """{"media":[{"d":"100GOPRO","fs":[{"n":"GOPR0001.MP4"},{"n":"GOPR0002.MP4"}]}]}""";
        var (cam, _) = Make(respond: Json(json));

        var clips = await cam.ListClipsAsync();

        Assert.Equal(2, clips.Count);
        Assert.Equal(new ClipInfo("100GOPRO", "GOPR0001.MP4"), clips[0]);
    }

    // TC-3.2 (Unit): Verify that when the camera's SD card holds clips in more than one folder, the system
    // lists every clip with its correct folder. (SF-5.2)
    [Fact]
    public async Task ListClips_MultipleFolders_KeepsEachFolder()
    {
        var json = """{"media":[{"d":"100GOPRO","fs":[{"n":"GX010001.MP4"}]},{"d":"101GOPRO","fs":[{"n":"GX010002.MP4"}]}]}""";
        var (cam, _) = Make(respond: Json(json));

        var clips = await cam.ListClipsAsync();

        Assert.Equal(new[] { new ClipInfo("100GOPRO", "GX010001.MP4"), new ClipInfo("101GOPRO", "GX010002.MP4") }, clips);
    }

    // TC-3.3 (Unit): Verify that downloading a clip saves the exact video bytes as a local .mp4 file. (SF-5.2)
    [Fact]
    public async Task DownloadClip_SavesFileLocally()
    {
        var videoBytes = Enumerable.Range(0, 4096).Select(i => (byte)(i % 256)).ToArray();
        var (cam, stub) = Make(respond: _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(videoBytes) });
        var dest = System.IO.Path.Combine(_dir, "session.mp4");

        await cam.DownloadClipAsync(new ClipInfo("100GOPRO", "GOPR0001.MP4"), dest);

        Assert.Equal("/videos/DCIM/100GOPRO/GOPR0001.MP4", Path(stub.Requests.Single()));
        Assert.Equal(videoBytes, await File.ReadAllBytesAsync(dest));
    }
}
