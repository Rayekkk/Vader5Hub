using System.Globalization;
using System.Text;
using Vader.Core;

namespace Vader.Service;

// Appends lines; past MaxBytes the file becomes <name>.old.log (replacing the previous one) and a new one starts.
internal sealed class FileLog : ILog
{
    private const long MaxBytes = 1024 * 1024;

    private readonly string path;
    private readonly string oldPath;
    private readonly Lock gate = new();
    private long size;

    public FileLog(string path)
    {
        this.path = path;
        oldPath = Path.ChangeExtension(path, ".old" + Path.GetExtension(path));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var file = new FileInfo(path);
        size = file.Exists ? file.Length : 0;
    }

    public void Write(string message)
    {
        string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        string line = $"{stamp} {message}{Environment.NewLine}";
        lock (gate)
        {
            try
            {
                RollOver();
                File.AppendAllText(path, line);
                size += Encoding.UTF8.GetByteCount(line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A log that cannot be written must not stop the service.
            }
        }
    }

    private void RollOver()
    {
        if (size < MaxBytes)
        {
            return;
        }
        size = 0;
        File.Move(path, oldPath, overwrite: true);
    }
}
