using SimsEngine.Character;

namespace SimsEngine.Simulation;

public sealed partial class ToddlerCarry
{
    public const string SeatedClip = "c2o-campfire-sit-breathe";
    private const string AdultClip = "a2o-standing-loop";
    private const string TeenClip = "c2o-idle1";
    private const float ClosingMilliseconds = 3400;
    private const int StepsGap = 32;

    private sealed record Travel(XPerson Person, float From, float To, float Distance);

    public bool Playing { get; private set; }
    private Travel[] travels = [];
    private (AvatarAnimationClip Adult, AvatarAnimationClip Child)? scene;
    private int gap = 16;
    private int contact;
    private AvatarAnimationClip? staged;

    private static string? SceneOf(ToddlerAction? action) => action switch
    {
        ToddlerAction.Tickle => "toddler-tickle",
        ToddlerAction.Peekaboo => "toddler-peekaboo",
        ToddlerAction.Words => "toddler-words",
        ToddlerAction.Talk => "toddler-chat",
        ToddlerAction.Rhyme => "toddler-rhyme",
        ToddlerAction.Sing => "toddler-sing",
        ToddlerAction.Bottle => "toddler-bottle",
        ToddlerAction.Diaper => "toddler-diaper",
        ToddlerAction.Walk => "toddler-walk",
        _ => null
    };

    private (AvatarAnimationClip, AvatarAnimationClip)? FindScene(string name)
    {
        return Child.ToddlerClips is { } find &&
            find((PersonAgeCategory.IsChild(Actor) ? TeenClip : AdultClip) + AvatarAnimationClip.SceneMark + name) is { } adult &&
            (name == "toddler-walk" ? find("c2o-campfire-stand" + AvatarAnimationClip.SceneMark + name) : ToddlerCrawl.SceneClip(Child, name)) is { } child ? (adult, child) : null;
    }

    private void BeginScene(SimulationWorld world)
    {
        Refusing = Unwilling();
        var (adult, child) = (Refusing ? FindScene("toddler-refuse") : null) ?? (SceneOf(Action) is { } name ? FindScene(name) : null) ?? scene!.Value;
        staged = child;
        Playing = true;
        ActionFrame = 0;
        ActionLength = (int)MathF.Ceiling(adult.DurationMilliseconds / 42);
        contact = Math.Max(1, (int)((adult.DurationMilliseconds - ClosingMilliseconds) * .92f / 42));
        travels = [.. Travels(Actor, adult), .. Travels(Child, child)];
        Play(world, Actor, adult);
        Play(world, Child, child);
    }

    private static IEnumerable<Travel> Travels(XPerson person, AvatarAnimationClip clip) =>
        (clip.SoundEvents ?? []).Where(item => item.Resource == "travel").Select(item =>
        {
            var parts = item.Cue.Split(':');
            return new Travel(person, item.TimeMilliseconds, item.TimeMilliseconds + float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
        });

    private float ReachDistance() =>
        MathF.Sqrt(MathF.Pow(Actor.Position.X - Child.Position.X, 2) + MathF.Pow(Actor.Position.Y - Child.Position.Y, 2));

    public (float X, float Y) TravelOffset(XPerson person, float alpha)
    {
        if (!Playing || travels.Length == 0 || person.AnimationPlayback is not { Clip.FrameCount: > 0 } playback) return default;
        var time = playback.Frame / playback.Clip.FrameCount * playback.Clip.DurationMilliseconds + (playback.EndReached ? 0 : alpha * 42);
        var moved = 0f;
        foreach (var step in travels)
            if (step.Person == person) moved += step.Distance * Math.Clamp((time - step.From) / (step.To - step.From), 0, 1);
        var (from, to) = person == Actor ? (Actor.Position, Ground) : (Ground, Actor.Position);
        var length = MathF.Max(1, ReachDistance());
        return ((to.X - from.X) / length * moved, (to.Y - from.Y) / length * moved);
    }

    internal static void Play(SimulationWorld world, XPerson person, AvatarAnimationClip clip, float from = 0)
    {
        var playback = new AvatarAnimationPlayback(clip, false, false, startedAtMils: person.AnimatorMilliseconds);
        if (from > 0) playback.StartAt(from);
        world.BeginPrimaryAnimation(person, playback);
        person.AnimatorControlState = 3;
    }

    private void StepScene(SimulationWorld world)
    {
        ActionFrame++;
        if (Cancelling && ActionFrame < contact)
        {
            if (ActionFrame * 42 < 900) { EndScene(world); return; }
            ActionFrame = ActionLength - (int)(ClosingMilliseconds / 42);
            foreach (var person in new[] { Actor, Child })
                if (person.AnimationPlayback is { Clip: { IsScene: true } clip })
                {
                    travels = [];
                    Play(world, person, clip, clip.DurationMilliseconds - ClosingMilliseconds);
                }
        }
        else if (ActionFrame == contact && !Cancelling)
        {
            if (Refusing) Decline(world);
            else FinishCare(world);
        }
        if (ActionFrame < ActionLength && Actor.AnimationPlayback is { Clip.IsScene: true } && Child.AnimationPlayback is { Clip.IsScene: true }) return;
        EndScene(world);
    }

    private void EndScene(SimulationWorld world)
    {
        var (x, y) = TravelOffset(Child, 0);
        var (atX, atY) = Standing(Child);
        var destination = new ObjectPosition((int)MathF.Round(atX + x * 16), (int)MathF.Round(atY + y * 16), Child.Position.Height);
        StopScene(world);
        if ((x != 0 || y != 0) && world.CanPlaceObject(Child, destination))
        {
            world.SetObjectPosition(Child, destination);
            (Child.AnimatorRootX, Child.AnimatorRootY) = (atX + x * 16, atY + y * 16);
        }
        Action = null;
        End(world);
    }

    private void StopScene(SimulationWorld world)
    {
        if (!Playing) return;
        Playing = false;
        foreach (var person in new[] { Actor, Child })
            if (person.AnimationPlayback is { Clip.IsScene: true }) world.StopReachAnimation(person);
        world.RestartIdle(Actor);
        Child.Crawl?.SitDown(Child, staged, ActionFrame * 42);
    }

    private bool OpenLine(SimulationWorld world, int dx, int dy, int length, out ObjectPosition end)
    {
        var (x, y, level) = (Child.Position.X, Child.Position.Y, Child.Position.Height);
        end = new(x + dx * length, y + dy * length, level);
        var room = world.RoomAtTile(x >> 4, y >> 4, level);
        var direction = AvatarDirection.ToObjectDirection(AvatarDirection.Toward(dx, dy));
        for (var step = 16; step <= length; step += 16)
        {
            var point = new ObjectPosition(x + dx * step, y + dy * step, level);
            int tx = point.X >> 4, ty = point.Y >> 4;
            if (tx < 1 || ty < 1 || tx >= world.ActiveLotDimension - 1 || ty >= world.ActiveLotDimension - 1 ||
                world.RoomAtTile(tx, ty, level) != room || world.IsPoolTile(point) ||
                world.LotRoomMaps.TryGetValue(level, out var map) &&
                    world.BlocksRouteDirectionAt(map, tx - dx, ty - dy, direction) ||
                !world.CanPlaceObject(step == length ? Actor : Child, point)) return false;
        }
        return true;
    }

    private bool StandBack(SimulationWorld world)
    {
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }
            .OrderBy(d => Math.Abs(Child.Position.X + d.Item1 * StepsGap - Actor.Position.X) + Math.Abs(Child.Position.Y + d.Item2 * StepsGap - Actor.Position.Y)))
        {
            if (!OpenLine(world, dx, dy, StepsGap, out var target)) continue;
            if (Actor.Position != target)
            {
                if (!world.StartDirectPositionRoute(Actor, target)) continue;
                approachTarget = target;
                approaching = true;
            }
            gap = StepsGap;
            return true;
        }
        return false;
    }
}
