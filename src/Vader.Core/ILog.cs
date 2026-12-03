namespace Vader.Core;

// One line per event in the service or agent log; implementations never throw.
public interface ILog
{
    void Write(string message);
}
