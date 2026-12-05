using Vader.Core;
using Vader.Core.Session;
using Vader.Device;

namespace Vader.Service;

// Holds at most one HideLease and turns the session's Hide flag into taking, extending or releasing it.
internal sealed class HidingControl(HideSetup setup) : IHiding
{
    private HideLease? lease;
    private bool failed;
    // When HidHide was found missing; checked again after HideRetryMs.
    private long? missingSince;
    private string lastError = "";

    public bool Held => lease is not null;

    private ILog Log => setup.Log;

    public HidingState Observe(long now)
    {
        if (lease is not null)
        {
            return HidingState.Held;
        }
        if (failed)
        {
            failed = false;
            return HidingState.Failed;
        }
        if (missingSince is null)
        {
            return HidingState.None;
        }
        if (now - missingSince >= SessionTimings.HideRetryMs)
        {
            missingSince = Installed() ? null : now;
        }
        return missingSince is null ? HidingState.None : HidingState.Missing;
    }

    // A rule is kept while no pad or a switched-off pad is present; it moves only to another root. With no pad
    // present one is armed over the instances the pad had last time.
    public void Apply(bool hide, PadScan scan, long now)
    {
        bool otherRoot = lease is not null && scan.Roots.Count == 1
            && !string.Equals(lease.Root, scan.Roots[0], StringComparison.OrdinalIgnoreCase);
        if (!hide || otherRoot)
        {
            Release();
        }
        if (!hide || scan.Roots.Count > 1 || (scan.Roots.Count == 0 && lease is not null))
        {
            return;
        }
        try
        {
            if (lease is null)
            {
                Take(scan.Roots.Count == 1 ? scan.Roots[0] : null, now);
            }
            else if (!lease.Covers(scan.XInput))
            {
                lease.Extend(scan.XInput);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Fail(ex.Message);
        }
    }

    public void Recover()
    {
        try
        {
            HideLease.Recover(setup);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Recovering the hiding rule failed: {ex.Message}");
        }
    }

    // Root null: arm over the known instances, if any.
    private void Take(string? root, long now)
    {
        if (root is null && !File.Exists(setup.KnownPath))
        {
            return;
        }
        if (!Installed())
        {
            missingSince = now;
            LogOnce("HidHide is not installed.");
            return;
        }
        HideLease.CheckAvailable(setup.HidHide);
        lease = root is null ? HideLease.Arm(setup) : HideLease.Create(setup, root);
        lastError = "";
    }

    private bool Installed()
    {
        try
        {
            return setup.HidHide.IsInstalled;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private void Fail(string message)
    {
        Release();
        failed = true;
        LogOnce(message);
    }

    private void LogOnce(string message)
    {
        if (message != lastError)
        {
            lastError = message;
            Log.Write($"Hiding the XInput pad failed: {message}");
        }
    }

    private void Release()
    {
        if (lease is null)
        {
            return;
        }
        try
        {
            lease.Dispose();
            lease = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Releasing the hiding rule failed; retrying: {ex.Message}");
        }
    }
}
