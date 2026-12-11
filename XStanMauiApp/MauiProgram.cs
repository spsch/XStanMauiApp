using Microsoft.Extensions.Logging;
using XStanMauiApp.Services;
using XStanMauiApp.ViewModels;

namespace XStanMauiApp
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            builder.Services.AddSingleton<FtpLogger>();
            builder.Services.AddSingleton<UploadSettingsStore>();
            builder.Services.AddSingleton<PasswordVault>();
            builder.Services.AddSingleton<IFileUploadService, SftpFileUploadService>();
            builder.Services.AddTransient<MainViewModel>();
            builder.Services.AddTransient<MainPage>();

#if DEBUG
            builder.Logging.AddDebug();
#endif

            var app = builder.Build();
            app.Services.GetRequiredService<UploadSettingsStore>().EnsureExists();
            return app;
        }
    }
}
