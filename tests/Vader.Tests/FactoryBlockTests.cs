using Vader.Protocol;

namespace Vader.Tests;

// The blocks a real pad held right after its own factory reset.
public sealed class FactoryBlockTests
{
    [Theory]
    [InlineData("profile-slot0-factory.txt", 0)]
    [InlineData("profile-slot3-factory.txt", 3)]
    public void The_factory_profile_is_what_the_pad_held_in_that_slot(string fixture, int slot)
    {
        byte[] read = Blocks.Assemble(Blocks.Profile, TestData.Fixture(fixture), slot);

        Assert.Equal(read, FactoryBlocks.Profile(slot));
        Assert.True(ProfileTitle.IsDefault(ProfileTitle.Read(read), slot));
    }

    [Fact]
    public void The_factory_lights_and_macros_are_what_the_pad_held()
    {
        byte[] lights = Blocks.Assemble(Blocks.Lights, TestData.Fixture("lights-slot0-factory.txt"), 0);
        byte[] macros = Blocks.Assemble(Blocks.Macros, TestData.Fixture("macros-slot0-factory.txt"), 0);

        Assert.Equal(lights, FactoryBlocks.Lights());
        Assert.Equal(macros, FactoryBlocks.Macros());
        Assert.True(MacroBlob.IsCanonical(macros));
        Assert.Empty(MacroBlob.Parse(macros).Macros);
    }
}
