using SimsEngine.Character;

namespace SimsEngine.Simulation;

public sealed class ToddlerFacing(XPerson actor, XPerson child)
{
    internal bool Turning => turnTicks > 0;
    private int turnTicks;
    private int duration = 12;
    private float actorTurn;
    private float childTurn;
    private float actorStart;
    private float childStart;

    public (float Phase, float Delta, float Direction) Turn(XPerson person, float alpha)
    {
        if (turnTicks == 0) return default;
        var phase = Math.Min(1, (turnTicks + alpha) / duration);
        var delta = person == actor ? actorTurn : childTurn;
        var start = person == actor ? actorStart : childStart;
        return (phase, delta, AvatarDirection.Wrap(start + delta * phase * phase * (3 - 2 * phase)));
    }

    internal bool Face(ObjectPosition point, bool attached)
    {
        var heading = AvatarDirection.Toward(point.X - actor.Position.X, point.Y - actor.Position.Y);
        var opposite = AvatarDirection.Wrap(heading + 4);
        if (turnTicks == 0)
        {
            actorStart = actor.AnimatorRootDirection ?? actor[ObjectData.Direction];
            childStart = child.AnimatorRootDirection ?? child[ObjectData.Direction];
            actorTurn = Math.Clamp(AvatarDirection.ShortestDelta(actorStart, heading), -1.25f, 1.25f);
            childTurn = attached ? 0 : Math.Clamp(AvatarDirection.ShortestDelta(childStart, opposite), -1.25f, 1.25f);
            if (Math.Max(Math.Abs(actorTurn), Math.Abs(childTurn)) < .07f)
            {
                actor.AnimatorRootDirection = heading;
                actor[ObjectData.Direction] = AvatarDirection.ToObjectDirection(heading);
                if (!attached)
                {
                    child.AnimatorRootDirection = opposite;
                    child[ObjectData.Direction] = AvatarDirection.ToObjectDirection(opposite);
                }
                return true;
            }
        }
        if (turnTicks == 0)
            duration = MathF.Abs(childTurn) >= .07f && ToddlerCrawl.IsDown(child) || MathF.Abs(actorTurn) >= .07f && ToddlerCrawl.IsDown(actor) ? 20 : 12;
        turnTicks++;
        actor.AnimatorRootDirection = Turn(actor, 0).Direction;
        if (!attached) child.AnimatorRootDirection = Turn(child, 0).Direction;
        if (turnTicks == duration) turnTicks = 0;
        return false;
    }
}
