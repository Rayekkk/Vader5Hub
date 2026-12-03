using System.Text;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.Tests;

public sealed class ProfileFileTests
{
    private const int Slot = 1;
    private static readonly PcProfile Pc = new([new PcBinding(19, PcTarget.Key, 0xA0)], new GyroMouse(On: true), new StickMouse(MouseStick.Right));

    [Fact]
    public async Task Saving_writes_the_active_slots_blocks_name_pc_side_and_firmware()
    {
        var (connection, shell, store, files) = Open();
        store.Write(PcSettings.Default.WithProfile(Slot, Pc));
        shell.Editors.Pc.ChangeProfile(Slot, _ => Pc);

        await shell.Profiles.File.SaveCommand.ExecuteAsync(null);

        ProfileFile saved = ProfileFile.Parse(files.Saved!)!;
        Assert.Equal(connection.Stored[BlockKind.Lights], saved.Lights);
        Assert.Equal(connection.Stored[BlockKind.Macros], saved.Macros);
        Assert.Equal(("7154", EditorTests.Now, true), (saved.Firmware, saved.Saved, saved.Pc.Gyro.On));
        Assert.Equal(MouseStick.Right, saved.Pc.StickSettings.Stick);
        Assert.EndsWith(ProfileFile.Extension, files.SavedName, StringComparison.Ordinal);
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.WriteBlock);
    }

    [Fact]
    public async Task Loading_shows_what_the_file_holds_and_writes_only_after_the_user_agrees()
    {
        var (connection, shell, store, files) = Open();
        ProfileFile file = Sample(connection) with { Name = "Wyścigi" };
        file.Lights[40] ^= 0xFF;
        files.Next = ("Wyscigi.vaderprofile", file.ToJson());
        ProfileFileViewModel model = shell.Profiles.File;

        await model.OpenCommand.ExecuteAsync(null);

        Assert.True(model.Confirming);
        Assert.Contains("Wyścigi", model.Question, StringComparison.Ordinal);
        Assert.Contains(model.Contents, line => line.Contains("żyroskop jako mysz", StringComparison.Ordinal));
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.WriteBlock);

        await model.ApplyCommand.ExecuteAsync(null);

        Request[] writes = [.. connection.Sent.Where(r => r.Kind == RequestKind.WriteBlock)];
        Assert.Equal([BlockKind.Profile, BlockKind.Lights, BlockKind.Macros], writes.Select(w => w.Block!.Value));
        Assert.Single(writes.Select(w => w.Stamp).Distinct());
        Assert.All(writes, w => Assert.Equal(Slot, w.Slot));
        Assert.Equal(file.Lights, connection.Stored[BlockKind.Lights]);
        Assert.True(store.Stored.Profile(Slot).Gyro.On);
        Assert.False(model.Confirming);
        Assert.Contains("Wczytano", model.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_pads_data_version_is_kept_when_a_profile_is_loaded()
    {
        var (connection, shell, _, files) = Open();
        ProfileFile file = Sample(connection);
        file.Profile[BlockWrites.DataVersionIndex] ^= 0x5A;
        byte padVersion = connection.Stored[BlockKind.Profile][BlockWrites.DataVersionIndex];
        files.Next = ("a.vaderprofile", file.ToJson());

        await shell.Profiles.File.OpenCommand.ExecuteAsync(null);
        await shell.Profiles.File.ApplyCommand.ExecuteAsync(null);

        Assert.Equal(padVersion, connection.Stored[BlockKind.Profile][BlockWrites.DataVersionIndex]);
    }

    [Fact]
    public async Task A_file_from_other_firmware_or_another_layout_or_no_file_at_all_is_refused_before_anything_is_written()
    {
        var (connection, shell, _, files) = Open();
        ProfileFileViewModel model = shell.Profiles.File;
        ProfileFile sample = Sample(connection);
        (byte[] Content, string Expected)[] cases =
        [
            ((sample with { Firmware = "7000" }).ToJson(), "7000"),
            ((sample with { Lights = [.. sample.Lights, 0] }).ToJson(), "układ"),
            ((sample with { Macros = [.. sample.Macros[..BlockWrites.FormatBytes], .. Enumerable.Repeat((byte)0xFF, sample.Macros.Length - BlockWrites.FormatBytes)] }).ToJson(), "Makra"),
            (Encoding.UTF8.GetBytes("{ not json"), "uszkodzony"),
            ((sample with { Format = ProfileFile.CurrentFormat + 1 }).ToJson(), "uszkodzony"),
        ];

        foreach ((byte[] content, string expected) in cases)
        {
            files.Next = ("x.vaderprofile", content);
            await model.OpenCommand.ExecuteAsync(null);
            Assert.False(model.Confirming);
            Assert.Contains(expected, model.Message, StringComparison.Ordinal);
        }
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.WriteBlock);
    }

    [Fact]
    public async Task Another_slot_made_active_meanwhile_drops_the_question()
    {
        var (connection, shell, _, files) = Open();
        files.Next = ("a.vaderprofile", Sample(connection).ToJson());
        ProfileFileViewModel model = shell.Profiles.File;
        await model.OpenCommand.ExecuteAsync(null);

        connection.Push(connection.State with { Status = connection.State.Status! with { ActiveSlot = 2 } });
        await model.ApplyCommand.ExecuteAsync(null);

        Assert.False(model.Confirming);
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.WriteBlock);
    }

    [Fact]
    public async Task A_factory_reset_asks_first_then_writes_the_factory_blocks_and_clears_the_pc_side_of_that_slot_only()
    {
        var (connection, shell, store, _) = Open();
        shell.Editors.Pc.ChangeProfile(Slot, _ => Pc);
        shell.Editors.Pc.ChangeProfile(Slot + 1, _ => Pc);
        byte padVersion = connection.Stored[BlockKind.Profile][BlockWrites.DataVersionIndex];
        ProfileFileViewModel model = shell.Profiles.File;

        model.ResetCommand.Execute(null);

        Assert.True(model.Confirming);
        Assert.Contains("fabryczne profilu 2", model.Question, StringComparison.Ordinal);
        Assert.Contains("Makra: brak", model.Contents);
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.WriteBlock);

        await model.ApplyCommand.ExecuteAsync(null);

        Request[] writes = [.. connection.Sent.Where(r => r.Kind == RequestKind.WriteBlock)];
        Assert.Single(writes.Select(w => w.Stamp).Distinct());
        Assert.All(writes, w => Assert.Equal(Slot, w.Slot));
        Assert.Equal(FactoryBlocks.Lights(), connection.Stored[BlockKind.Lights]);
        Assert.Equal(FactoryBlocks.Macros(), connection.Stored[BlockKind.Macros]);
        byte[] profile = connection.Stored[BlockKind.Profile];
        Assert.Equal(padVersion, profile[BlockWrites.DataVersionIndex]);
        Assert.Equal("配置2", ProfileTitle.Read(profile));
        Assert.Equal(PcProfile.Empty.Bindings, store.Stored.Profile(Slot).Bindings);
        Assert.False(store.Stored.Profile(Slot).Gyro.On);
        Assert.True(store.Stored.Profile(Slot + 1).Gyro.On);
        Assert.Equal("Profil 2 ma znowu ustawienia fabryczne.", model.Message);
    }

    [Fact]
    public void A_file_reads_back_with_its_pc_side_cleaned()
    {
        var file = new ProfileFile(ProfileFile.CurrentFormat, EditorTests.Now, null, "N", [1, 2], [3], [4],
            Pc with { Stick = new StickMouse(MouseStick.Left, Speed: 900) });

        ProfileFile read = ProfileFile.Parse(file.ToJson())!;

        Assert.Equal([1, 2], read.Profile);
        Assert.Equal(100, read.Pc.StickSettings.Speed);
    }

    private static ProfileFile Sample(FakeConnection connection)
    {
        return new ProfileFile(ProfileFile.CurrentFormat, EditorTests.Now, "7154", "Sample",
            [.. connection.Stored[BlockKind.Profile]], [.. connection.Stored[BlockKind.Lights]], [.. connection.Stored[BlockKind.Macros]], Pc);
    }

    private static (FakeConnection, ShellViewModel, MemoryPcStore, FakeFiles) Open()
    {
        var store = new MemoryPcStore();
        var files = new FakeFiles();
        var (connection, _) = EditorTests.Open();
        connection.Stored[BlockKind.Macros] = MacroBlob.Build(new MacroSet(MacroSet.FactoryVersion, []));
        var shell = new ShellViewModel(connection, UiTexts.Polish, null, now: () => EditorTests.Now, pcStore: store, profileFiles: files);
        return (connection, shell, store, files);
    }

    private sealed class FakeFiles : IProfileFiles
    {
        public byte[]? Saved { get; private set; }

        public string SavedName { get; private set; } = "";

        public (string Name, byte[]? Content)? Next { get; set; }

        public string? Save(string name, byte[] content, string filter)
        {
            Saved = content;
            SavedName = name;
            return @"C:\Profiles\" + name;
        }

        public (string Name, byte[]? Content)? Open(string filter)
        {
            return Next;
        }
    }
}
