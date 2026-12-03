using System.ServiceProcess;

namespace Vader.Service;

// ServiceBase publishes under NativeAOT without trim or AOT warnings, so the SCM plumbing is not hand-written.
internal sealed class BridgeService : ServiceBase
{
    private readonly BridgeHost host;

    public BridgeService(string name, BridgeHost host)
    {
        ServiceName = name;
        CanShutdown = true;
        // The service writes its own log; the Application event log stays clean.
        AutoLog = false;
        this.host = host;
    }

    protected override void OnStart(string[] args)
    {
        host.Start();
    }

    protected override void OnStop()
    {
        host.Dispose();
    }

    protected override void OnShutdown()
    {
        host.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            host.Dispose();
        }
        base.Dispose(disposing);
    }
}
