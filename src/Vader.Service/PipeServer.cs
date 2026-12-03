using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Service;

// Accepts clients on the named pipe and hands each to the hub. Every client gets its own pipe instance.
internal sealed class PipeServer(ChannelHub hub, ILog log) : IDisposable
{
    // One agent per signed-in user and the settings window are normal; past this a client is misbehaving.
    private const int MaxInstances = 16;
    private const int BufferBytes = 4096;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(2);

    private readonly CancellationTokenSource stop = new();
    private Task? loop;

    public void Start()
    {
        loop = Task.Run(() => AcceptLoopAsync(stop.Token));
    }

    public void Dispose()
    {
        stop.Cancel();
        _ = loop?.Wait(StopWait);
        stop.Dispose();
    }

    // LocalSystem and administrators own the pipe, and so does this process's account, which lets console mode
    // open more instances. Interactive users may read and write but not create instances, so nobody else can serve
    // clients under this name while the service runs. Network logons lack the INTERACTIVE SID: remote clients fail.
    internal static PipeSecurity CreateSecurity()
    {
        var security = new PipeSecurity();
        security.AddAccessRule(Rule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl));
        security.AddAccessRule(Rule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl));
        using WindowsIdentity self = WindowsIdentity.GetCurrent();
        if (self.User is { } user)
        {
            security.AddAccessRule(Rule(user, PipeAccessRights.FullControl));
        }
        security.AddAccessRule(Rule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite));
        return security;
    }

    private static PipeAccessRule Rule(SecurityIdentifier who, PipeAccessRights rights)
    {
        return new PipeAccessRule(who, rights, AccessControlType.Allow);
    }

    private async Task AcceptLoopAsync(CancellationToken cancel)
    {
        PipeSecurity security = CreateSecurity();
        log.Write($"pipe {IpcProtocol.PipeName} listening");
        while (!cancel.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = TryCreate(security);
            if (pipe is null || !await TryConnectAsync(pipe, cancel).ConfigureAwait(false))
            {
                if (!await DelayAsync(cancel).ConfigureAwait(false))
                {
                    return;
                }
                continue;
            }
            _ = hub.ServeAsync(pipe, cancel);
        }
    }

    private NamedPipeServerStream? TryCreate(PipeSecurity security)
    {
        try
        {
            return NamedPipeServerStreamAcl.Create(IpcProtocol.PipeName, PipeDirection.InOut, MaxInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous, BufferBytes, BufferBytes, security);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // All instances in use, or the name is held by a process we do not trust to share it.
            log.Write($"pipe instance not created: {ex.Message}");
            return null;
        }
    }

    private async Task<bool> TryConnectAsync(NamedPipeServerStream pipe, CancellationToken cancel)
    {
        try
        {
            await pipe.WaitForConnectionAsync(cancel).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException)
        {
            if (ex is IOException)
            {
                log.Write($"pipe connection failed: {ex.Message}");
            }
            await pipe.DisposeAsync().ConfigureAwait(false);
            return false;
        }
    }

    private static async Task<bool> DelayAsync(CancellationToken cancel)
    {
        try
        {
            await Task.Delay(RetryDelay, cancel).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
