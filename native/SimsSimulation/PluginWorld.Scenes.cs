using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;
using SimsNative.Plugins;

namespace SimsSimulation;

internal sealed partial class PluginWorld
{
    private const float TurnStep = .35f;

    private (string Root, SimsEngine.Content.ObjectRegistry Catalog) Installed =>
        registry() is { GameRoot: { } root } catalog ? (root, catalog) : throw new InvalidOperationException("No installed game is loaded");

    private XObject Item(short objectId) => World.ObjectById(objectId) ?? throw new ArgumentException($"No object {objectId} is on the lot");

    private XPerson AnySim(short simId) => Item(simId) as XPerson ?? throw new ArgumentException($"Object {simId} is not a Sim");

    private static ObjectPosition Spot(PluginPlace place) =>
        new((int)MathF.Round(place.X * 16), (int)MathF.Round(place.Y * 16), place.Level);

    public IReadOnlyList<short> SimIds => World.WalkOrder.OfType<XPerson>().Select(sim => sim.Id).ToArray();

    public PluginSimState? GetSimState(short simId) => World.ObjectById(simId) is not XPerson sim ? null :
        new(simId, unchecked((uint)(sim.TypeRecord?.Key ?? 0)), sim[PersonData.FamilyNumber])
        {
            Facing = sim[ObjectData.Direction],
            Animation = sim.AnimationPlayback?.Clip.Name,
            Female = sim[PersonData.Gender] == 1,
            Child = PersonAgeCategory.IsChild(sim),
            Pet = PersonAgeCategory.IsPet(sim),
            Resident = sim[PersonData.PersonType] == 0,
            Ghost = sim[PersonData.IsGhost] != 0,
            Hidden = sim[ObjectData.Hidden] != 0,
            Away = sim[PersonData.IsPersonAtWorkSchool] != 0,
            Swimming = sim[PersonData.IsSwimming] != 0,
            Asleep = sim.Motives[(int)Motive.SleepState] < 0,
            Walking = sim.NativeRoute != null,
            ChangingClothes = sim.NativeOutfitTransitionActive,
            Dying = sim.NaturalDeathCaption != null,
            Free = SimulationWorld.IsFree(sim),
            Idle = World.IsIdleInMainLoop(sim),
            StandingAbout = World.IsIdling(sim),
            InScene = sim.SceneMember != null,
            ActionTargetId = sim.CurrentActionRecord?.Owner?.Id
        };

    public IReadOnlyList<short> FindObjects(uint guid) =>
        World.WalkOrder.Where(item => item.TypeRecord?.Key is { } key && unchecked((uint)key) == guid).Select(item => item.Id).ToArray();

    public PluginPlace? GetPlace(short objectId) => World.ObjectById(objectId)?.Position is { X: >= 0, Y: >= 0, Height: >= 1 } at
        ? new(at.X / 16f, at.Y / 16f, at.Height) : null;

    public int LotSize => World.ActiveLotDimension;

    public int ViewRotation => World.ViewOrientation;

    public short GetRoom(PluginPlace place) => World.RoomAtTile((int)place.X, (int)place.Y, place.Level);

    public bool CanPlace(short objectId, PluginPlace place)
    {
        var at = Spot(place);
        return !World.IsPoolTile(at) && World.CanPlaceObject(Item(objectId), at);
    }

    public void PutAt(short objectId, PluginPlace place, int? facing = null)
    {
        var item = Item(objectId);
        if (facing is { } direction) item[ObjectData.Direction] = (short)(direction & 7);
        World.SetObjectPosition(item, Spot(place));
    }

    public bool TryWalkTo(short simId, PluginPlace place) => World.StartDirectPositionRoute(AnySim(simId), Spot(place));

    public bool TurnToward(short simId, float facing)
    {
        var sim = AnySim(simId);
        sim.AnimatorRootDirection = AvatarDirection.Approach(sim.AnimatorRootDirection ?? sim[ObjectData.Direction], facing, TurnStep, out var turning);
        sim[ObjectData.Direction] = AvatarDirection.ToObjectDirection(facing);
        return !turning;
    }

    public bool IsInvolvedWith(short simId, short objectId) => World.IsInvolvedWith(AnySim(simId), Item(objectId));

    public void PlaySimSound(short simId, string cue) => World.AnimationSound?.Invoke(AnySim(simId).Id, new(0, "", "sound", cue, false, false));

    public void DismissReaper(short simId) => World.DismissReaper(AnySim(simId));

    public PluginScene OpenScene(IPluginSceneScript script, PluginPlace origin, int heading, Action<string, Action> guard)
    {
        var (root, catalog) = Installed;
        var scene = new PluginScene(World, AvatarSceneGeometry.For(root, catalog), script, origin, heading, guard);
        scene.Begin(World);
        return scene;
    }

    public PluginSimModel ReadSimModel(short simId) => new PluginScene.SimModel(AnySim(simId));

    public PluginSimModel CreateSimModel(params (string Mesh, string Texture)[] parts)
    {
        var person = new XPerson(2, new short[XObject.DefinitionCount])
        {
            SavedCharacter = new PersonCharacter(0, 0, parts, [], ["", "", ""], 3, new float[9])
        };
        person[PersonData.PersonAge] = 27;
        return new PluginScene.SimModel(person);
    }

    public int AnimationFrames(string animation)
    {
        var (root, catalog) = Installed;
        return AvatarSceneGeometry.For(root, catalog).ResolveAnimation(animation)?.Animation.PlaybackFrameCount ?? 0;
    }

    public PluginImage ReadGameTexture(string name)
    {
        var (root, catalog) = Installed;
        var source = AvatarAnimations.GetSharedIndex(root, catalog).Textures.Find(name) ?? throw new FileNotFoundException(name);
        var (width, height, rgba) = BitmapCodec.Read(source.Read().ToArray());
        return new(width, height, rgba);
    }

    public PluginImage ReadGameFloor(ushort id)
    {
        var floors = FloorCatalog.TryOpenCoreIff(Installed.Root, "floors.iff") ?? throw new FileNotFoundException("floors.iff");
        var sprite = DepthSprite.Read(floors, floors.Find(ResourceType.Spr2, id) ?? throw new ArgumentException($"No floor {id} is installed"));
        var palette = SceneExporter.PaletteFor(floors, sprite.PaletteId) ?? throw new InvalidDataException($"Floor {id} has no palette");
        var frame = sprite.Frames[0];
        var rgba = new byte[frame.Width * frame.Height * 4];
        for (var i = 0; i < frame.Width * frame.Height; i++)
        {
            var color = palette[frame.Indices[i]];
            (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = (color.Red, color.Green, color.Blue, 255);
        }
        return new(frame.Width, frame.Height, rgba);
    }
}
