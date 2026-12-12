namespace FarmVilla.Services;

public static class TelemetryService
{
    public static void LogEvent(string logPath, string category, string message)
    {
        try
        {
            var dir = Path.GetDirectoryName(logPath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            var line = $"{DateTimeOffset.UtcNow:O} [{category}] {message}{Environment.NewLine}";
            File.AppendAllText(logPath, line);
        }
        catch
        {
            // Never crash gameplay if telemetry log fails
        }
    }
}
