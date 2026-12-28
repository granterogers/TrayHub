namespace TrayHub.Core;

/// <summary>Small rolling log. Never pass passwords or profile XML to it.</summary>
public static class Log
{
    private const long MaxBytes = 256 * 1024;
    private const int OldFiles = 2;
    private static readonly Lock Gate = new();

    public static string Folder { get; set; } = Path.Combine(AppFolder, "logs");

    public static string AppFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrayHub");

    public static void Info(string area, string message) => Write("INFO ", area, message);

    public static void Error(string area, string message, long code) => Write("ERROR", area, $"{message} (0x{code & 0xFFFFFFFF:X8})");

    public static void Error(string area, string message, Exception ex) =>
        Write("ERROR", area, $"{message}: {ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}{Environment.NewLine}{ex.StackTrace}");

    private static void Write(string level, string area, string message)
    {
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, "trayhub.log");
                if (new FileInfo(path) is { Exists: true, Length: > MaxBytes })
                {
                    for (int i = OldFiles; i >= 1; i--)
                    {
                        string from = i == 1 ? path : Path.Combine(Folder, $"trayhub.{i - 1}.log");
                        if (File.Exists(from))
                        {
                            File.Move(from, Path.Combine(Folder, $"trayhub.{i}.log"), overwrite: true);
                        }
                    }
                }

                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {area}: {message}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Logging must never break the app.
            }
        }
    }
}
