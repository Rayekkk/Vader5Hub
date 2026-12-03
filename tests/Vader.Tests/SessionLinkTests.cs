using Vader.Core;
using Vader.Core.Session;

namespace Vader.Tests;

// The link, the kept hiding rule and the cases where the pad is left alone, driven through time.
public class SessionLinkTests
{
    [Fact]
    public void A_dead_link_asks_for_a_power_cycle_after_5_s_and_never_hides()
    {
        // 0x10 answers with the flag on, 0x01 and 0x11 never do.
        var sim = new SessionSim { SteamRunning = true, ThirdParty = true, CommandsAnswer = false };
        sim.Run(5000);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
        sim.Settle();
        Assert.Equal(AttentionCode.Relink, sim.Last.Attention);
        Assert.Empty(sim.HideLog);
        // Retried each second meanwhile.
        Assert.Equal(6, sim.Sets.Count);

        sim.PadOn = false;
        sim.Settle();
        sim.CommandsAnswer = true;
        sim.PadOn = true;
        sim.Now += 100;
        sim.Settle();
        Assert.True(sim.Hidden);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
        Assert.Equal(0, sim.TakenBeforeAck);
    }

    [Fact]
    public void A_lost_channel_keeps_the_rule_for_10_s_from_the_loss_not_from_the_pad_appearing()
    {
        var sim = new SessionSim { SteamRunning = true };
        sim.Run(30_000);
        Assert.True(sim.Hidden);

        // Switched off on the dongle: the channel stops answering before the XInput instances go away.
        sim.ChannelAnswers = false;
        sim.CommandsAnswer = false;
        for (int i = 0; i < 1200 && sim.Channel; i++)
        {
            sim.Settle();
            sim.Now += 100;
        }
        Assert.False(sim.Channel);
        Assert.True(sim.Hidden);
        sim.Run(9000);
        Assert.True(sim.Hidden);
        sim.Run(2000);
        Assert.False(sim.Hidden);
    }

    [Fact]
    public void A_pad_switched_off_and_on_keeps_its_rule_and_gets_a_new_0x11()
    {
        var sim = new SessionSim { SteamRunning = true };
        sim.Run(2000);
        Assert.True(sim.Hidden);

        sim.PadOn = false;
        sim.Run(60_000);
        Assert.False(sim.Channel);
        Assert.True(sim.Hidden);
        Assert.Equal(SessionPhase.Connecting, sim.Last.Phase);

        sim.PadOn = true;
        sim.Settle();
        Assert.Equal([(1000L, true), (63_000L, true)], sim.Sets);
        Assert.Equal([(1000L, true)], sim.HideLog);
        sim.Run(2000);
        Assert.Equal(SessionPhase.Steam, sim.Last.Phase);
    }

    [Fact]
    public void A_silent_pad_releases_the_kept_rule_10_s_after_it_appears()
    {
        var sim = new SessionSim { Mode = SteamMode.Always };
        sim.Run(2000);
        sim.PadOn = false;
        sim.Run(5000);
        Assert.True(sim.Hidden);

        sim.ChannelAnswers = false;
        sim.PadOn = true;
        sim.Run(10_100);
        Assert.Equal([(1000L, true), (18_000L, false)], sim.HideLog);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
    }

    [Fact]
    public void A_kept_rule_needs_the_0x11_reply_not_only_0x01()
    {
        var sim = new SessionSim { Mode = SteamMode.Always };
        sim.Run(2000);
        sim.PadOn = false;
        sim.Run(5000);

        sim.SetAnswers = false;
        sim.PadOn = true;
        sim.Run(10_000);
        Assert.True(sim.Hidden);
        sim.Settle();
        Assert.False(sim.Hidden);
        Assert.Equal((18_000L, false), sim.HideLog[^1]);
    }

    [Fact]
    public void Two_pads_release_the_rule_and_end_the_session()
    {
        var sim = new SessionSim { SteamRunning = true };
        sim.Run(2000);
        sim.Pads = 2;
        sim.Run(3000);
        Assert.False(sim.Hidden);
        Assert.False(sim.Channel);
        Assert.Equal(SessionPhase.Blocked, sim.Last.Phase);
        Assert.Equal(AttentionCode.MultiplePads, sim.Last.Attention);
        Assert.Single(sim.Sets);

        sim.Pads = 1;
        sim.Settle();
        Assert.Equal((6000L, true), sim.Sets[^1]);
        Assert.True(sim.Hidden);
        Assert.Equal(0, sim.TakenBeforeAck);
    }

    [Fact]
    public void Space_Station_gets_the_pad_with_nothing_sent_or_hidden()
    {
        var sim = new SessionSim { Mode = SteamMode.Always };
        sim.Run(2000);
        int queries = sim.StatusQueries.Count;
        sim.SpaceStation = true;
        sim.Run(5000);
        Assert.False(sim.Hidden);
        Assert.False(sim.Channel);
        Assert.Equal(SessionPhase.Blocked, sim.Last.Phase);
        Assert.Equal(AttentionCode.SpaceStation, sim.Last.Attention);
        Assert.Single(sim.Sets);
        Assert.Equal(queries, sim.StatusQueries.Count);

        sim.SpaceStation = false;
        sim.Settle();
        Assert.True(sim.Hidden);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
    }

    [Fact]
    public void Hiding_problems_are_reported_and_a_failed_rule_is_retried_after_30_s()
    {
        var missing = new SessionSim { Mode = SteamMode.Always, HidHideInstalled = false };
        missing.Run(2000);
        Assert.Equal(SessionPhase.Ready, missing.Last.Phase);
        Assert.Equal(AttentionCode.HidHideMissing, missing.Last.Attention);

        var sim = new SessionSim { Mode = SteamMode.Always, HideFails = true };
        sim.Run(2000);
        Assert.Equal(AttentionCode.HidingFailed, sim.Last.Attention);
        sim.HideFails = false;
        sim.Run(28_100);
        Assert.False(sim.Hidden);
        sim.Run(200);
        Assert.Equal([(31_100L, true)], sim.HideLog);
        Assert.Equal(AttentionCode.None, sim.Last.Attention);
    }

    [Fact]
    public void No_pad_and_a_closed_channel_are_waiting_phases()
    {
        var sim = new SessionSim { Pads = 0 };
        sim.Settle();
        Assert.Equal(SessionPhase.NoPad, sim.Last.Phase);
        sim.Pads = 1;
        sim.ChannelAnswers = false;
        sim.Settle();
        Assert.Equal(SessionPhase.Connecting, sim.Last.Phase);
        Assert.Empty(sim.Sets);
    }
}
