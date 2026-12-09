using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SeniorDesign.Database;
using SeniorDesign.ORM;
using SeniorDesign.src.VideoCollection;
using SeniorDesign.src.VideoCollection.Livestream;
using SeniorDesign.src.VideoCollection.Livestream.Ble;

namespace SeniorDesign;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        CrashLog.Init();
        CrashLog.Write("MauiProgram", "CreateMauiApp start");
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            });

        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddBlazorBootstrap();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif
        // Generic repository
        builder.Services.AddTransient(
            typeof(Repository<>),
            typeof(Repository<>)
        );

        // Specialized repositories
        builder.Services.AddTransient<PlayerCRUD>();
        builder.Services.AddTransient<SessionCRUD>();
        builder.Services.AddTransient<MotionCRUD>();
        builder.Services.AddTransient<ThresholdCRUD>();
        builder.Services.AddTransient<SensorFileCRUD>();
        builder.Services.AddTransient<VideoFileCRUD>();
        builder.Services.AddTransient<SettingsCRUD>();

        // Camera recording (Observation page, right column)
        builder.Services.AddSingleton(new VideoStorage(Path.Combine(FileSystem.AppDataDirectory, "Videos")));
        builder.Services.AddSingleton<ICameraController>(_ => CreateCameraController());
        builder.Services.AddSingleton<IRecordedVideoStore, VideoRecordingStore>();
        builder.Services.AddSingleton(sp => new RecordingSession(
            sp.GetRequiredService<ICameraController>(),
            sp.GetRequiredService<VideoStorage>(),
            videoStore: sp.GetRequiredService<IRecordedVideoStore>()));

        // GoPro livestream page. See CreateLivestreamSession for the environment variables.
        builder.Services.AddSingleton(CreateLivestreamSession);

        // Create the SQLite database if it does not exist yet
        using (var context = new SeniorDesignContext())
        {
            context.Database.Migrate();
        }

        return builder.Build();
    }

    // Builds the livestream page's session from environment variables:
    //   COURTSIDE_FAKE_LIVESTREAM=1               -> simulated camera and server (demos, no hardware); add
    //                                                COURTSIDE_FAKE_CAMERA_CLIP to also simulate the SD copy
    //   COURTSIDE_GOPRO_BLE_NAME=<"GoPro 1234">   -> only connect to this camera (optional)
    //   COURTSIDE_MEDIAMTX_PATH=<path to mediamtx.exe> -> defaults to mediamtx.exe on PATH
    //   COURTSIDE_LIVESTREAM_HOST=<this PC's IP>  -> overrides the guessed address the camera streams to
    //   COURTSIDE_GOPRO_SERIAL=<camera serial>    -> also reads the SD card over USB to find the recorded copy
    //   COURTSIDE_LIVESTREAM_SSID / _PASSWORD     -> prefill the Wi-Fi fields on the page (optional)
    private static LivestreamSession CreateLivestreamSession(IServiceProvider sp)
    {
        var storage = sp.GetRequiredService<VideoStorage>();
#if WINDOWS
        if (Environment.GetEnvironmentVariable("COURTSIDE_FAKE_LIVESTREAM") != "1")
        {
            var camera = new GoProLivestreamController(
                new GoProBleClient(new WindowsGoProBleTransport(Environment.GetEnvironmentVariable("COURTSIDE_GOPRO_BLE_NAME"))));
            var server = new MediaMtxServer(
                Environment.GetEnvironmentVariable("COURTSIDE_MEDIAMTX_PATH") is { Length: > 0 } path ? path : "mediamtx.exe");
            // The SD card can only be read over USB while the camera's Wi-Fi is busy streaming.
            var usbCamera = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("COURTSIDE_GOPRO_SERIAL"))
                ? null
                : sp.GetRequiredService<ICameraController>();
            return new LivestreamSession(camera, server, usbCamera, storage);
        }
#endif
        var fake = new FakeLivestreamController();
        // With COURTSIDE_FAKE_CAMERA_CLIP set, each simulated stream also "records" that clip to a simulated SD card.
        SimulatedSdCard? sdCard = null;
        if (Environment.GetEnvironmentVariable("COURTSIDE_FAKE_CAMERA_CLIP") is { Length: > 0 } sampleClip)
        {
            sdCard = new SimulatedSdCard(sampleClip);
            fake.StreamStopped += sdCard.AddRecording;
        }
        return new LivestreamSession(fake, new FakeStreamServer(() => fake.State == LivestreamState.Streaming), sdCard, storage)
        {
            IsSimulated = true,
        };
    }

    // Picks the camera from environment variables:
    //   COURTSIDE_FAKE_CAMERA_CLIP=<path to an .mp4>  -> no camera; every recording "saves" that file (for demos)
    //   COURTSIDE_GOPRO_SERIAL=<camera serial number> -> GoPro over USB
    //   neither                                       -> GoPro over its WiFi access point (10.5.5.9)
    private static ICameraController CreateCameraController()
    {
        var fakeClip = Environment.GetEnvironmentVariable("COURTSIDE_FAKE_CAMERA_CLIP");
        if (!string.IsNullOrWhiteSpace(fakeClip))
            return new FakeCameraController(fakeClip);

        var serial = Environment.GetEnvironmentVariable("COURTSIDE_GOPRO_SERIAL");
        var options = string.IsNullOrWhiteSpace(serial)
            ? CameraConnectionOptions.ForWifiAp()
            : CameraConnectionOptions.ForUsb(serial.Trim());
        return new GoProCameraController(options);
    }
}
