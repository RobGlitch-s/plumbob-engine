using SimsEngine.Character;
using SimsEngine.Formats;

namespace SimsEngine.Simulation;

public abstract class StagedScene
{
    public sealed class Member
    {
        internal Member(StagedScene scene, XObject item) => (Scene, Item) = (scene, item);

        public StagedScene Scene { get; }
        public XObject Item { get; }
        public bool Hidden { get; set; }
        public bool Held { get; set; }
        public bool HeldWhileFree { get; set; }
        public bool Reserved { get; set; }
        public IReadOnlyList<string> Muted { get; set; } = [];
        public Func<Skeleton, IReadOnlyList<BonePose>, float, IReadOnlyList<BonePose>>? Pose { get; set; }

        internal bool Holds => Held || HeldWhileFree && Item is XPerson sim && SimulationWorld.IsFree(sim);

        internal bool Mutes(string animation) => Muted.Any(start => animation.StartsWith(start, StringComparison.Ordinal));

        public void Leave()
        {
            if (Item.SceneMember != this) return;
            Item.SceneMember = null;
            Scene.members.Remove(this);
        }
    }

    private readonly List<Member> members = [];
    private SimulationWorld? world;

    public bool Open => world != null;

    public abstract void Update();

    public void Begin(SimulationWorld world)
    {
        this.world = world;
        world.Scenes.Add(this);
    }

    public Member? Add(XObject item)
    {
        if (world?.ObjectById(item.Id) != item || item.SceneMember != null) return null;
        var member = new Member(this, item);
        members.Add(member);
        return item.SceneMember = member;
    }

    public void Close()
    {
        if (world == null) return;
        foreach (var member in members.ToArray()) member.Leave();
        world.Scenes.Remove(this);
        world = null;
    }
}
