using Vader.Core;
using Vader.Core.Session;

namespace Vader.Tests;

// Steam modes driven through time. Every scenario also checks that no rule was taken before an acknowledged 0x11.
public class SteamSessionTests
{
    [Fact]
    public void Cold_start_with_Steam_running_sends_0x11_once_hides_on_its_reply_and_then_polls_every_30_s()
    {
        // The flag is already on from an earlier run: Steam takes the pad as it appears; 0x11 is sent anyway.
        var sim = new SessionSim { SteamRunning = true, ThirdParty = true };
        sim.Settle();
        Assert.Equal([(1000L, true)], sim.Sets);
        Assert.Equal([(1000L, true)], sim.HideLog);
        sim.Run(65_000);
        Assert.Equal(SessionPhase.Steam, sim.Last.Phase);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
        // Steam holds the pad from the start: one 0x10 every 30 s and nothing else.
        Assert.Equal([31_000L, 61_000L], sim.StatusQueries);
        Assert.Single(sim.Sets);
        Assert.Equal(0, sim.TakenBeforeAck);
    }

    [Fact]
    public void Auto_hands_the_pad_to_Steam_when_it_starts_hiding_in_the_step_after_the_0x11()
    {
        var sim = new SessionSim();
        sim.Run(3000);
        Assert.Equal([(1000L, false)], sim.Sets);
        Assert.Equal(SessionPhase.XInput, sim.Last.Phase);
        Assert.False(sim.Hidden);

        sim.SteamRunning = true;
        var settled = sim.Settle();
        Assert.Equal((4000L, true), sim.Sets[^1]);
        Assert.Equal([(4000L, true)], sim.HideLog);
        Assert.True(settled.Hide);
        sim.Run(1500);
        Assert.Equal(SessionPhase.Steam, sim.Last.Phase);
        Assert.Equal(0, sim.TakenBeforeAck);
    }

    [Fact]
    public void A_pad_that_appears_with_the_flag_on_and_no_owner_is_reported_missed_at_once()
    {
        // Steam's own init failed when the pad appeared; it will not try again until the pad reconnects.
        var sim = new SessionSim { SteamRunning = true, ThirdParty = true, SteamTakes = false };
        sim.Settle();
        Assert.Equal(AttentionCode.SteamMissed, sim.Last.Attention);
        Assert.True(sim.Hidden);

        sim.SteamTakes = true;
        sim.Run(SessionTimings.SteamResendMs[0] + 500);
        Assert.Equal(SessionPhase.Steam, sim.Last.Phase);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
    }

    [Fact]
    public void A_pad_that_appears_with_the_flag_off_waits_the_full_time_before_reporting_a_miss()
    {
        var sim = new SessionSim { SteamRunning = true, SteamTakes = false };
        sim.Run(SessionTimings.SteamMissedMs);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
        sim.Run(2000);
        Assert.Equal(AttentionCode.SteamMissed, sim.Last.Attention);
    }

    [Fact]
    public void Auto_gives_the_pad_back_as_XInput_when_Steam_exits()
    {
        var sim = new SessionSim { SteamRunning = true };
        sim.Run(2000);
        Assert.True(sim.Hidden);

        sim.SteamRunning = false;
        sim.Settle();
        Assert.False(sim.Hidden);
        Assert.Equal((3000L, false), sim.Sets[^1]);
        Assert.Equal(SessionPhase.XInput, sim.Last.Phase);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
    }

    [Fact]
    public void Never_switches_third_party_off_once_and_never_hides()
    {
        var sim = new SessionSim { Mode = SteamMode.Never, SteamRunning = true, ThirdParty = true };
        sim.Run(10_000);
        Assert.Equal([(1000L, false)], sim.Sets);
        Assert.Empty(sim.HideLog);
        Assert.Equal(SessionPhase.XInput, sim.Last.Phase);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
    }

    [Fact]
    public void Always_hides_without_Steam_and_does_not_resend()
    {
        var sim = new SessionSim { Mode = SteamMode.Always };
        sim.Run(30_000);
        Assert.Equal([(1000L, true)], sim.Sets);
        Assert.True(sim.Hidden);
        Assert.Equal(SessionPhase.Ready, sim.Last.Phase);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
        Assert.Equal(29, sim.StatusQueries.Count);
    }

    [Fact]
    public void A_mode_switch_applies_at_once()
    {
        var sim = new SessionSim { Mode = SteamMode.Always };
        sim.Run(2000);
        Assert.True(sim.Hidden);

        sim.Mode = SteamMode.Never;
        sim.Settle();
        Assert.False(sim.Hidden);
        Assert.Equal((3000L, false), sim.Sets[^1]);
        Assert.Equal(SessionPhase.XInput, sim.Last.Phase);

        sim.Now += 100;
        sim.Mode = SteamMode.Always;
        sim.Settle();
        Assert.True(sim.Hidden);
        Assert.Equal((3100L, true), sim.Sets[^1]);
        Assert.Equal(0, sim.TakenBeforeAck);
    }

    [Fact]
    public void Releasing_the_rule_while_Steam_runs_asks_for_a_reconnect_until_the_pad_or_Steam_comes_back()
    {
        var sim = new SessionSim { SteamRunning = true };
        sim.Run(2000);
        Assert.True(sim.Hidden);

        sim.Mode = SteamMode.Never;
        sim.Settle();
        Assert.False(sim.Hidden);
        Assert.Equal(AttentionCode.SteamLostPad, sim.Last.Attention);
        sim.Run(5000);
        Assert.Equal(AttentionCode.SteamLostPad, sim.Last.Attention);

        sim.PadOn = false;
        sim.Run(1000);
        sim.PadOn = true;
        sim.Run(2000);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);

        sim.Mode = SteamMode.Auto;
        sim.Run(2000);
        sim.Mode = SteamMode.Never;
        sim.Settle();
        Assert.Equal(AttentionCode.SteamLostPad, sim.Last.Attention);
        sim.SteamRunning = false;
        sim.Settle();
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
    }

    [Fact]
    public void A_missed_Steam_takeover_is_resent_at_3_8_and_15_s_then_reported_at_20_s()
    {
        var sim = new SessionSim { SteamRunning = true, SteamTakes = false };
        sim.Run(20_000);
        Assert.Equal([(1000L, true), (4000L, true), (9000L, true), (16_000L, true)], sim.Sets);
        Assert.Equal(SessionPhase.WaitingForSteam, sim.Last.Phase);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);

        sim.Settle();
        Assert.Equal(AttentionCode.SteamMissed, sim.Last.Attention);
        Assert.True(sim.Hidden);
        sim.Run(30_000);
        Assert.Equal(4, sim.Sets.Count);
        Assert.Equal(AttentionCode.SteamMissed, sim.Last.Attention);

        // Steam exiting clears it.
        sim.SteamRunning = false;
        sim.Settle();
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
    }

    [Fact]
    public void Old_firmware_gets_no_takeover()
    {
        var sim = new SessionSim { Mode = SteamMode.Always, Firmware = 0x7140, ThirdParty = true };
        sim.Run(5000);
        Assert.Equal([(1000L, false)], sim.Sets);
        Assert.Empty(sim.HideLog);
        Assert.Equal(SessionPhase.XInput, sim.Last.Phase);
        Assert.Equal(AttentionCode.OldFirmware, sim.Last.Attention);

        sim.Mode = SteamMode.Never;
        sim.Settle();
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
    }
}
