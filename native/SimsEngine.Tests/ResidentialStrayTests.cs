using SimsEngine.Simulation;

namespace SimsEngine.Tests;

public sealed class ResidentialStrayTests
{
    [Theory]
    [InlineData(2, 4000, 0, true, true)]
    [InlineData(4, 4000, 0, true, true)]
    [InlineData(2, 4000, 1, true, false)]
    [InlineData(2, 5, 0, true, false)]
    [InlineData(0, 4000, 0, true, false)]
    [InlineData(2, 4000, 0, false, false)]
    public void OnlyUngreetedStrayPetsAreRestrictedAtHome(short gender, short family, short greeted, bool home, bool restricted)
    {
        var world = new SimulationWorld { ResidentialStrayFamily = home ? NeighborhoodEdits.StrayFamilyId : (ushort)0 };
        var pet = world.Add(new XPerson(1, PrimitiveTestWorld.Definition(2)));
        pet[PersonData.FamilyNumber] = family;
        pet[PersonData.Gender] = gender;
        pet[PersonData.GreetStatus] = greeted;
        Assert.Equal(restricted, world.RestrictStray(pet));
    }
}
