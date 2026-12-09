# GoPro livestream and ball tracking

The HERO10 streams over RTMP to MediaMTX running on this PC. The app reads the stream back over RTSP, finds the ball in each frame, and tracks it. With `SaveToSdCard` on, the camera also records the stream to its SD card.

```
HERO10 --RTMP over Wi-Fi--> MediaMTX (this PC) --RTSP--> LiveBallTrackingPipeline --> BallTrackPoint events
   ^                                                      (IBallDetector + BallTracker)
   '-- BLE: GoProLivestreamController (pair, join Wi-Fi, configure, shutter)
```

## Pieces

| File | What it does |
|---|---|
| `Ble/BlePacketFramer.cs` | Splits messages into 20-byte BLE packets and rebuilds them |
| `Ble/GoProBleClient.cs` | Sends TLV, setting and protobuf messages and matches each response to its request |
| `Ble/WindowsGoProBleTransport.cs` | Windows BLE: scan, pair, subscribe (Windows only) |
| `GoProLivestreamController.cs` | Connect, join Wi-Fi, start and stop the stream, keep-alive |
| `LivestreamOptions.cs` | URL, resolution, lens, bitrates, save to SD |
| `MediaMtxServer.cs` | Starts and stops MediaMTX, writes its config, reads its stream stats from the API |
| `LivestreamSession.cs` | Runs a whole livestream for the Livestream page and checks that streaming and SD recording both worked |
| `FakeLivestreamController.cs` | Simulated camera, server and SD card for demos and tests |
| `/Components/Pages/Livestream.razor` | The Livestream page |
| `../../ImageProcessing/Tracking/` | `IBallDetector`, the Kalman `BallTracker`, and `LiveBallTrackingPipeline` |
| `/Protos/OpenGoPro/*.proto` | Official Open GoPro message definitions, compiled by Grpc.Tools into the `OpenGopro` namespace |

The message sequence follows the official Python SDK (`open_gopro/features/streaming/livestream.py`). The IDs were checked against its constants.

## Setup

1. Download MediaMTX from https://github.com/bluenviron/mediamtx/releases and set `COURTSIDE_MEDIAMTX_PATH` to `mediamtx.exe`, or put it on PATH.
2. Put the PC and camera on the same Wi-Fi network. A dedicated router or Windows Mobile Hotspot works. The hotspot address is usually `192.168.137.1`. If the guessed address is wrong, set `COURTSIDE_LIVESTREAM_HOST`.
3. First time only: on the camera open Preferences > Wireless Connections > Connect Device > GoPro Quik App so Windows can pair with it.
4. Optional: set `COURTSIDE_GOPRO_BLE_NAME` (for example `GoPro 1234`) if more than one GoPro is nearby.

## Demo: proving streaming and recording both work

Open the **Livestream** page, enter the Wi-Fi network and password, and press **Start Livestream**. The page shows the live video (MediaMTX's WebRTC player page), a LIVE timer, and three checks. Each check uses a different source of evidence:

| Check | Passes when | Evidence comes from |
|---|---|---|
| Stream reached this PC | The byte count MediaMTX reports keeps growing | The server, not the camera |
| Camera saving to SD | The camera reports `live_stream_encode` | The camera's status over BLE |
| SD copy found | After Stop, a new clip is on the SD card and downloads; the page then plays it | The SD card itself, read over USB |

The third check needs the camera's USB cable plugged in and `COURTSIDE_GOPRO_SERIAL` set. Over Wi-Fi the camera is busy streaming, so the SD card can only be read over USB. Without USB the check is skipped and says why. To check by hand instead, stop the stream and look for the new file on the SD card.

### Without a camera

Set `COURTSIDE_FAKE_LIVESTREAM=1` to run the page against a simulated camera and server. The page says "Simulated camera". Also set `COURTSIDE_FAKE_CAMERA_CLIP` to an .mp4 to simulate the SD copy too. Use this to show the UI flow, not as proof that the hardware works.

### Automated tests

- TS-9: BLE framing and the controller, against a simulated camera speaking the real packet format.
- TS-10: the ball tracker.
- TS-11: the session's checks and failure cases, the Livestream page (bUnit), and MediaMTX config and stats parsing.

### Manual test on the HERO10

1. Install MediaMTX (step 1 above). Plug the camera in over USB and set `COURTSIDE_GOPRO_SERIAL`.
2. Start the app, open Livestream, enter the network and press Start. Expected: the phases run through to LIVE, video appears, and "Stream reached this PC" and "Camera saving to SD" both pass within about 15 s.
3. Wave something in front of the camera and check the preview follows with a 1 to 3 s delay.
4. Press Stop. Expected: "SD copy found" passes and the SD copy plays on the left.
5. Failure cases: a wrong Wi-Fi password should show an error and let you start again. Blocking port 1935 in the firewall should make "Stream reached this PC" fail with a firewall hint.

If the preview stays blank but the stream check passes, open `http://127.0.0.1:8889/gopro/` in a browser or `rtsp://127.0.0.1:8554/gopro` in VLC.

## Using it from code

```csharp
await mediaMtx.StartAsync();
var endpoints = LivestreamEndpoints.ForMediaMtx(LocalNetwork.FindServerAddress()!);

await livestream.ConnectAsync();
await livestream.JoinWifiAsync(ssid, password);
await livestream.StartAsync(new LivestreamOptions(endpoints.PublishUrl));

var pipeline = new LiveBallTrackingPipeline(endpoints.ReadUrl, detector);
pipeline.FrameProcessed += point => { /* draw point.Ball, store it with the sensor data */ };
pipeline.Start();
```

## Not done yet

- **A detector.** `IBallDetector` has no implementation yet. Plan: a YOLO or TrackNet model trained on tennis balls, exported to ONNX, run with Emgu DNN or ONNX Runtime.
- **Ball tracking on the page.** The Livestream page streams and records, but doesn't run the tracker yet (it needs a detector).
- **Syncing with the sensor data.** `BallTrackPoint.ReceivedAt` is when this PC read the frame, which is 1 to 3 s behind real time. Measure the offset with a sync event, such as a racket tap that shows up on video and as a sensor spike.
- **Hardware testing.** Everything is tested against simulations, not a real HERO10. Check these on the real camera first:
  - Windows pairing works with `ConfirmOnly`.
  - The camera streams to a local RTMP server on a network with no internet. `RequestConnectNew` sets `bypass_eula_check`, but the livestream may still check for internet.
  - Whether the camera accepts 8000 Kbps over your Wi-Fi.
  - Whether reading the SD card over USB (wired USB control) gets in the way of the BLE livestream commands.
  - Whether the WebRTC preview plays inside the app's WebView.
