namespace VspGui;

using System.IO;
using System.Text;
using System.Windows.Threading;
using System.Windows;

public partial class App : Application
{
    private static readonly string LogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VspGui");

    private static readonly string LogPath = Path.Combine(LogDirectory, "startup.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        base.OnStartup(e);
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteLog("DispatcherUnhandledException", e.Exception);
        MessageBox.Show(
            $"VspGui failed during startup or UI execution.{Environment.NewLine}{Environment.NewLine}" +
            $"Details: {e.Exception.Message}{Environment.NewLine}" +
            $"Log: {LogPath}",
            "VspGui Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
        Shutdown(-1);
    }

    private void CurrentDomain_UnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        Exception? exception = e.ExceptionObject as Exception;
        WriteLog("CurrentDomainUnhandledException", exception);
    }

    internal static void WriteLog(string stage, Exception? exception)
    {
        try {
            Directory.CreateDirectory(LogDirectory);
            StringBuilder builder = new();
            builder.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {stage}");
            if (exception != null) {
                builder.AppendLine(exception.ToString());
            }

            builder.AppendLine();
            File.AppendAllText(LogPath, builder.ToString(), Encoding.UTF8);
        } catch {
        }
    }
}
