using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SeniorDesign.Data;
using SeniorDesign.Data.Repositories;
using SeniorDesign.ImageProcessing;
using SeniorDesign.Sensors;
using SeniorDesign.Sensors.XSens;
using SeniorDesign.Services;
using SeniorDesign.VideoCollection;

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

        builder.Services.AddDbContextFactory<SeniorDesignContext>(options =>
            options.UseSqlite($"Data Source={SeniorDesignContext.DefaultDbPath}"));

        builder.Services.AddTransient(typeof(Repository<>), typeof(Repository<>));
        builder.Services.AddTransient<PlayerRepository>();
        builder.Services.AddTransient<SessionRepository>();
        builder.Services.AddTransient<MotionRepository>();
        builder.Services.AddTransient<ThresholdRepository>();
        builder.Services.AddTransient<SensorFileRepository>();
        builder.Services.AddTransient<VideoFileRepository>();
        builder.Services.AddTransient<SettingsRepository>();

        builder.Services.AddSingleton<ISensorProcessor>(_ => CreateSensorProcessor());
        builder.Services.AddSingleton<SensorPlotService>();
        builder.Services.AddTransient<IImageProcessor, ImageProcessor>();

        builder.Services.AddSingleton(new VideoStorage(Path.Combine(FileSystem.AppDataDirectory, "Videos")));
        builder.Services.AddSingleton(_ => CreateCameraController());
        builder.Services.AddSingleton<IRecordedVideoStore, VideoRecordingStore>();
        builder.Services.AddSingleton(sp => new RecordingSession(
            sp.GetRequiredService<ICameraController>(),
            sp.GetRequiredService<VideoStorage>(),
            videoStore: sp.GetRequiredService<IRecordedVideoStore>()));

        var app = builder.Build();

        var contextFactory = app.Services.GetRequiredService<IDbContextFactory<SeniorDesignContext>>();
        using (var context = contextFactory.CreateDbContext())
        {
            context.Database.Migrate();
        }

        return app;
    }

    private static ISensorProcessor CreateSensorProcessor() => Settings.SensorType switch
    {
        SensorType.MovellaDot => new XSensSensorProcessor(),
        _ => throw new InvalidOperationException($"Unsupported sensor type: {Settings.SensorType}.")
    };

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
