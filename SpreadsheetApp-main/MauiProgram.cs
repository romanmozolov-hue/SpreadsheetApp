using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using SpreadsheetApp.Services;

namespace SpreadsheetApp;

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

#if WINDOWS
        builder.ConfigureLifecycleEvents(events => events.AddWindows(w => w.OnWindowCreated(window =>
        {
            var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
            var id = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(handle);
            var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(id);

            appWindow.Closing += (sender, args) =>
            {
                if (CloseGuard.AllowClose || CloseGuard.Confirm == null)
                    return;

                args.Cancel = true;
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    if (await CloseGuard.Confirm())
                    {
                        CloseGuard.AllowClose = true;
                        Application.Current?.Quit();
                    }
                });
            };
        })));
#endif

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
