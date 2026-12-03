using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SeniorDesign.Database;
using SeniorDesign.ORM;
using SeniorDesign.src.VideoCollection;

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

        // Create the SQLite database if it does not exist yet
        using (var context = new SeniorDesignContext())
        {
            context.Database.Migrate();
        }

        return builder.Build();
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
