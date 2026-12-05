using Vader.Core;
using Vader.Core.Session;

namespace Vader.Tests;

// Steam modes driven through time. Every scenario also checks that no rule was taken over a present pad before an
// acknowledged 0x11.
public class SteamSessionTests
{
    [Fact]
    public void Cold_start_with_Steam_running_sends_0x11_once_hides_on_its_reply_and_then_polls_every_30_s()
    {
        // The flag is already on from an earlier run: 0x11 is sent anyway, Steam re-checks on its reply.
        var sim = new SessionSim { SteamRunning = true, ThirdParty = true };
        sim.Settle();
        Assert.Equal([(1000L, true)], sim.Sets);
        Assert.Equal([(1000L, true)], sim.HideLog);
        sim.Run(65_000);
        Assert.Equal(SessionPhase.Steam, sim.Last.Phase);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
        // Once Steam holds the pad, one 0x10 every 30 s and nothing else.
        Assert.Equal([2000L, 32_000L, 62_000L], sim.StatusQueries);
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
    public void With_no_pad_the_rule_is_armed_while_Steam_mode_applies_and_held_as_the_pad_appears()
    {
        var sim = new SessionSim { Pads = 0, SteamRunning = true, ThirdParty = true };
        sim.Run(2000);
        Assert.True(sim.Hidden);

        sim.SteamRunning = false;
        sim.Settle();
        Assert.False(sim.Hidden);

        sim.SteamRunning = true;
        sim.Settle();
        Assert.True(sim.Hidden);
        int changes = sim.HideLog.Count;

        sim.Pads = 1;
        sim.Run(5000);
        Assert.Equal(changes, sim.HideLog.Count);
        Assert.Equal(SessionPhase.Steam, sim.Last.Phase);
        Assert.Equal(0, sim.TakenBeforeAck);
    }

    [Fact]
    public void With_no_pad_nothing_is_armed_in_Never_or_while_Space_Station_runs()
    {
        var never = new SessionSim { Pads = 0, SteamRunning = true, Mode = SteamMode.Never };
        never.Run(2000);
        Assert.Empty(never.HideLog);

        var spaceStation = new SessionSim { Pads = 0, SteamRunning = true, SpaceStation = true };
        spaceStation.Run(2000);
        Assert.Empty(spaceStation.HideLog);
    }

    [Fact]
    public void An_armed_rule_is_released_when_the_pad_appears_and_0x11_is_never_acknowledged()
    {
        var sim = new SessionSim { Pads = 0, SteamRunning = true, SetAnswers = false };
        sim.Run(1000);
        Assert.True(sim.Hidden);

        sim.Pads = 1;
        sim.Run(SessionTimings.KeptRuleMs + 2000);
        Assert.False(sim.Hidden);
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
