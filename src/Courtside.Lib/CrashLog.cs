using System.Diagnostics;

namespace SeniorDesign
{
    public static class CrashLog
    {
        private static readonly Lock _fileLock = new();
        public static string LogPath { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Courtside",
            "crash_diag.log");

        public static void Init()
        {
            lock (_fileLock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                File.WriteAllText(LogPath, $"=== CrashLog started at {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} (PID {Environment.ProcessId}) ==={Environment.NewLine}");
            }

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                Write("AppDomain.UnhandledException", $"IsTerminating={e.IsTerminating}, Exception={e.ExceptionObject}");
            };

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                Write("TaskScheduler.UnobservedTaskException", e.Exception.ToString());
            };
        }

        public static void Write(string source, string message)
        {
            string line = $"[{DateTime.Now:HH:mm:ss.fff}] [T{Environment.CurrentManagedThreadId}] [{source}] {message}";
            Debug.WriteLine(line);
            try
            {
                lock (_fileLock)
                {
                    File.AppendAllText(LogPath, line + Environment.NewLine);
                }
            }
            catch
            {
            }
        }

        public static void Error(string source, Exception ex)
        {
            Write(source, $"EXCEPTION {ex.GetType().FullName}: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
        }
    }
}
