using System.Globalization;
using System.IO;

namespace Vader.App.Services;

// The window's own log, beside the agent's: only failures that would otherwise vanish (EventGuard). Part of the
// diagnostics file.
internal static class WindowLog
{
    public static Action<string> At(string path)
    {
        return message =>
        {
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            try
            {
                _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.AppendAllText(path, $"{stamp} {message}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The window keeps running without its log.
            }
        };
    }
}
