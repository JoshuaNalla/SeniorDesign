namespace Tests;
using System.Net;
using static Tests.CameraTestHelpers;

// TS-2: Verifies that recording starts and stops on command, and that the app's recording state stays
// correct when the camera returns an error.
[Trait("Suite", "TS-2")]
public class TS2_CameraRecordingControlTests
{
    // TC-2.1 (Unit): Verify that starting a recording sends the shutter start command and marks the camera
    // as recording. (SF-1.3, SF-5.1)
    [Fact]
    public async Task StartRecording_SendsShutterStart_AndSetsIsRecording()
    {
        var (cam, stub) = Make();
        await cam.StartRecordingAsync();

        Assert.True(cam.IsRecording);
        Assert.Equal("/gopro/camera/shutter/start", Path(stub.Requests.Single()));
    }

    // TC-2.2 (Unit): Verify that the system reports an error and stays in the not-recording state when the
    // camera fails to start recording. (SF-5.1)
    [Fact]
    public async Task StartRecording_OnCameraError_Throws_AndStaysNotRecording()
    {
        var (cam, _) = Make(respond: Always(HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<HttpRequestException>(() => cam.StartRecordingAsync());
        Assert.False(cam.IsRecording);
    }

    // TC-2.3 (Unit): Verify that stopping a recording sends the shutter stop command and marks the camera as
    // not recording. (SF-5.1)
    [Fact]
    public async Task StopRecording_SendsShutterStop_AndClearsIsRecording()
    {
        var (cam, stub) = Make();
        await cam.StartRecordingAsync();
        await cam.StopRecordingAsync();

        Assert.False(cam.IsRecording);
        Assert.Equal("/gopro/camera/shutter/stop", Path(stub.Requests.Last()));
    }

    // TC-2.4 (Unit): Verify that a full recording session sends exactly two commands, start and then stop,
    // in that order. (SF-5.1)
    [Fact]
    public async Task StartThenStop_SendsCommandsInOrder()
    {
        var (cam, stub) = Make();
        await cam.StartRecordingAsync();
        await cam.StopRecordingAsync();

        Assert.Equal(
            new[] { "/gopro/camera/shutter/start", "/gopro/camera/shutter/stop" },
            stub.Requests.Select(Path));
    }

    // TC-2.5 (Unit): Verify that a cancelled start sends no commands and leaves the camera not recording. (SF-5.1)
    [Fact]
    public async Task StartRecording_Cancelled_SendsNothing_AndStaysNotRecording()
    {
        var (cam, stub) = Make();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cam.StartRecordingAsync(new CancellationToken(canceled: true)));

        Assert.Empty(stub.Requests);
        Assert.False(cam.IsRecording);
    }

    // TC-2.6 (Unit): Verify that a newly created camera controller starts in the not-recording state. (SF-5.1)
    [Fact]
    public void NewController_IsNotRecording()
    {
        var (cam, _) = Make();
        Assert.False(cam.IsRecording);
    }
}
