using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SeniorDesign.Database;
using SeniorDesign.ORM;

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

        // Create the SQLite database if it does not exist yet
        using (var context = new SeniorDesignContext())
        {
            context.Database.Migrate();
        }

        return builder.Build();
    }
}
