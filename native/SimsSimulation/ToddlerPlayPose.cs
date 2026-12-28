using System.Numerics;
using System.Security.Cryptography;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private const float ShapeRise = .058f, LidTop = .157f, CarryHeight = .19f, PushBarBack = .198f, PushBarHeight = .420f, ToyHeight = .305f;

    private static readonly (Vector2 Loose, Vector2 Hole, NurseryProp Block)[] SorterShapes =
    [
        (new(-.176f, -.205f), new(-.058f, -.010f), Block(Round(.031f), 0, 0xb23a2c, 0xd2604a)),
        (new(.030f, -.262f), new(.058f, -.008f), Block(Corners(.031f), -.35f, 0x24808a, 0x46a7ad)),
        (new(-.070f, -.262f), new(-.058f, -.116f), Block(Points(.0366f, 3, 1), .4f, 0x2f5f9e, 0x5686bf)),
        (new(.150f, -.222f), new(.058f, -.114f), Block(Points(.0357f, 5, .52f), -.3f, 0xd49a2c, 0xf0c455))
    ];

    private static Vector2[] Round(float r) => [.. Enumerable.Range(0, 16).Select(i => i * MathF.Tau / 16).Select(a => r * new Vector2(MathF.Cos(a), MathF.Sin(a)))];
    private static Vector2[] Corners(float r) => [.. new[] { new Vector2(1, -1), new(1, 1), new(-1, 1), new(-1, -1) }.Select(p => r * .86f * p)];
    private static Vector2[] Points(float r, int count, float waist) => [.. Enumerable.Range(0, waist < 1 ? 2 * count : count)
        .Select(i => (Angle: -i * MathF.PI / count * (waist < 1 ? 1 : 2), Size: waist < 1 && i % 2 == 1 ? r * waist : r))
        .Select(p => p.Size * new Vector2(MathF.Sin(p.Angle), MathF.Cos(p.Angle)))];

    private static NurseryProp Block(Vector2[] outline, float spin, int side, int top)
    {
        byte[] map = [(byte)(side >> 16), (byte)(side >> 8), (byte)side, 255, (byte)(top >> 16), (byte)(top >> 8), (byte)top, 255];
        var corners = new List<(Vector3, Vector3, float)>();
        var (sin, cos) = MathF.SinCos(spin);
        Vector3 At(int i, float height)
        {
            var p = outline[(i + outline.Length) % outline.Length];
            return new(p.X * cos - p.Y * sin, height, p.X * sin + p.Y * cos);
        }
        for (var i = 0; i < outline.Length; i++)
        {
            Vector3 a = At(i, 0), b = At(i + 1, 0), up = new(0, ShapeRise, 0);
            var normal = Vector3.Normalize(new(b.Z - a.Z, 0, a.X - b.X));
            if (Vector3.Dot(normal, a + b) < 0) normal = -normal;
            foreach (var p in new[] { a, a + up, b + up, a, b + up, b }) corners.Add((p, normal, .25f));
            foreach (var p in new[] { up, a + up, b + up }) corners.Add((p, Vector3.UnitY, .75f));
        }
        return new([.. corners], map, Convert.ToHexString(SHA1.HashData(map), 0, 6));
    }

    private static Func<Vector2, float, Vector3> ToyBench(ToddlerPlay play, XPerson sim)
    {
        var item = play.Item!;
        var (fx, fy) = (item[ObjectData.Direction] & 6) switch { 0 => (0, -1), 2 => (1, 0), 4 => (0, 1), _ => (-1, 0) };
        var heading = AvatarDirection.Toward(item.Position.X - sim.Position.X, item.Position.Y - sim.Position.Y);
        var facing = Quaternion.Conjugate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, AvatarDirection.LotFacingAngle(heading)));
        return (spot, height) =>
        {
            var x = (item.Position.X - sim.Position.X) / 16f + fy * spot.X - fx * spot.Y;
            var y = (item.Position.Y - sim.Position.Y) / 16f - fx * spot.X - fy * spot.Y;
            return Vector3.Transform(new Vector3(y, height, x), facing);
        };
    }

    private static (int Shape, float Step)? Sorting(ToddlerPlay play, float alpha)
    {
        if (play is not { Kind: ToddlerPlayKind.Sorter, Playing: true, PlayFrom: { } from, SpillFrom: null } || play.Frame < from) return null;
        return ToddlerPlay.ShapeAt(play.Frame - from + alpha) is var (shape, step, _) ? (shape, step) : null;
    }

    private static float Fumble(ToddlerPlay play, float alpha) =>
        play.PlayFrom is { } from && ToddlerPlay.ShapeAt(play.Frame - from + alpha) is { Fumbling: > 0 and var through }
            ? MathF.Sin(through * MathF.Tau * 2.5f) * MathF.Sin(through * MathF.PI) : 0;

    private static Vector3 ShapeSpot(int shape, float step, Func<Vector2, float, Vector3> at)
    {
        var (loose, hole, _) = SorterShapes[shape];
        var carried = Ease((step - ToddlerPlay.Grasp - 2) / (ToddlerPlay.OverHole - ToddlerPlay.Grasp - 2));
        var lift = Ease((step - ToddlerPlay.Grasp) / 9);
        var pushed = Ease((step - ToddlerPlay.OverHole) / (ToddlerPlay.Drop - ToddlerPlay.OverHole));
        return at(Vector2.Lerp(loose, hole, carried), float.Lerp(CarryHeight * lift, LidTop - ShapeRise * .6f, pushed)) + new Vector3(0, .02f, .115f) * MathF.Sin(MathF.PI * carried);
    }

    private void PlayReach(ToddlerPlay play, XPerson sim, Skeleton skeleton, BonePose[] bones, float alpha)
    {
        if (sim != play.Child)
        {
            PointAtHole(play, sim, skeleton, bones, alpha);
            return;
        }
        var child = play.Child;
        var time = play.Frame + alpha;
        switch (play.Kind)
        {
            case ToddlerPlayKind.Wagon when play.Holding(alpha) is > 0 and var grip:
                foreach (var left in new[] { true, false })
                    Hand(child, skeleton, bones, left, new(left ? -.095f : .095f, PushBarHeight, ToddlerPlay.BehindTiles - PushBarBack), grip);
                return;
            case ToddlerPlayKind.Sorter when Sorting(play, alpha) is var (shape, step):
                var at = ToyBench(play, child);
                var weight = Between(step, 0, ToddlerPlay.ShapeTicks - 2, 14);
                var near = at(SorterShapes[shape].Loose, 0).X < 0;
                var far = Ease((step - ToddlerPlay.Grasp) / 12) * (SorterShapes[shape].Hole.Y > -.05f ? .46f : .2f);
                var fumble = Fumble(play, alpha);
                var stretch = Ease((step - ToddlerPlay.Grasp) / 12) * (1 - Ease((step - ToddlerPlay.Drop - 3) / 11)) * (SorterShapes[shape].Hole.Y > -.05f ? 1 : .7f);
                Stoop(skeleton, bones, new Vector3(0, .30f, .84f) * stretch);
                Lean(skeleton, bones, (.36f + far - .05f * MathF.Abs(fumble)) * weight);
                Shake(skeleton, bones, .22f * fumble);
                Hand(child, skeleton, bones, !near, new(near ? .13f : -.13f, .03f, .20f), Between(step, ToddlerPlay.Grasp - 12, ToddlerPlay.Drop + 20, 8));
                Hand(child, skeleton, bones, near, ShapeSpot(shape, step, at) + new Vector3(.018f * fumble, ShapeRise + .012f + .02f * MathF.Abs(fumble), 0), weight);
                StateFor(child).ToyPalm = Palm(child, skeleton, bones, near);
                return;
            case ToddlerPlayKind.Sorter when play is { SpillFrom: { } spill }:
                var swept = time - spill;
                var held = Between(swept, 0, ToddlerPlay.SpillTicks, 12);
                var pull = Ease((swept - 22) / 13);
                var gather = Between(swept, 8, 26, 9);
                var tray = ToyBench(play, child);
                Lean(skeleton, bones, held * (.44f - .40f * gather - .22f * pull + .30f * Ease((swept - 44) / 10)));
                Nod(skeleton, bones, .28f * Between(swept, 40, ToddlerPlay.SpillTicks + 46, 9));
                var tickled = Between(swept, ToddlerPlay.SpillTicks - 6, ToddlerPlay.SpillTicks + 40, 9);
                Lean(skeleton, bones, tickled * (.12f + .07f * MathF.Sin(swept * .8f)));
                foreach (var left in new[] { true, false })
                    Hand(child, skeleton, bones, left, tray(new(left == tray(new(.1f, 0), 0).X < 0 ? .075f : -.075f, float.Lerp(-.06f, -.235f, pull)), float.Lerp(LidTop + .03f + .03f * gather, .075f, pull)), held);
                return;
            case ToddlerPlayKind.Blocks when play.PlayFrom is { } from && time >= from:
                BuildReach(play, child, skeleton, bones, time - from);
                return;
            case ToddlerPlayKind.Gym when play.PlayFrom is { } from && time >= from && time < from + 266:
                var bat = ToddlerPlay.BatAt(time - from);
                var admire = Between(time - from, 0, 266, 10) * (bat is { } moving ? 1 - Between(moving.Beat, 0, moving.Length, 8) : 1);
                var keen = Between(time - from, 50, 250, 12);
                var bob = MathF.Sin((time - from) * .33f);
                Nod(skeleton, bones, -.24f * admire);
                Shake(skeleton, bones, .20f * MathF.Sin((time - from) * .20f) * admire * keen);
                Lean(skeleton, bones, .05f * bob * keen * admire);
                foreach (var left in new[] { true, false })
                    Hand(child, skeleton, bones, left, new(left ? -.10f : .10f, .175f + .022f * (left ? bob : -bob), .19f), .92f * keen);
                Lean(skeleton, bones, -.07f * admire);
                if (bat is not var (swing, beat, contact, length)) return;
                var toy = ToyBench(play, child);
                var hung = new[] { new Vector2(-.146f, -.177f), new(.146f, .177f) }.Select(spot => toy(spot, ToyHeight)).MinBy(spot => spot.Z);
                var reach = Between(beat, 0, length - 5, 8);
                var strike = Ease((beat - contact * .55f) / (contact * .45f));
                var through = Ease((beat - contact) / 5);
                var swipe = Vector3.Lerp(new(0, swing == ToddlerPlay.LastBat ? .10f : .02f, -.25f), new(0, 0, -.03f), strike) + new Vector3(0, -.16f, -.02f) * through;
                Lean(skeleton, bones, reach * (-.04f + .38f * strike));
                if (swing is 0 or 3 or 4) Hand(child, skeleton, bones, hung.X < 0, hung + swipe, reach);
                if (swing is 1 or 2 or 4) Hand(child, skeleton, bones, hung.X >= 0, toy(new(0, 0), ToyHeight) + new Vector3(hung.X < 0 ? .03f : -.03f, 0, -.02f) + swipe, reach);
                return;
        }
    }

    private static void BuildReach(ToddlerPlay play, XPerson child, Skeleton skeleton, BonePose[] bones, float time)
    {
        var at = ToyBench(play, child);
        if (play.Toppling)
        {
            var hold = Between(time, 0, ToddlerPlay.ToppleTicks, 15);
            var swipe = Ease((time - ToddlerPlay.ToppleContact + 3) / 11);
            Lean(skeleton, bones, .6f * hold * (1 - .6f * swipe));
            foreach (var left in new[] { true, false })
                Hand(child, skeleton, bones, left, at(new(0, float.Lerp(.02f, -.2f, swipe)), float.Lerp(.25f, .1f, swipe)) + new Vector3(left ? -.075f : .075f, 0, 0), hold);
            return;
        }
        var step = time % ToddlerPlay.BlockTicks;
        var roof = play.Stage + (step >= ToddlerPlay.BlockLand ? -ToddlerPlay.BlockStep : 0) >= ToddlerPlay.BlockStep;
        var (from, to, low, high) = roof ? (new Vector2(-.077f, -.269f), new Vector2(0, .047f), .084f, .278f) : (new Vector2(.19f, -.198f), new Vector2(0, .047f), .096f, .194f);
        var moved = Math.Clamp((step - ToddlerPlay.BlockGrasp) / (ToddlerPlay.BlockLand - ToddlerPlay.BlockGrasp), 0, 1);
        var weight = Between(step, 0, ToddlerPlay.BlockTicks, 14);
        Lean(skeleton, bones, (.4f + .25f * moved) * weight);
        Hand(child, skeleton, bones, at(from, 0).X < 0, at(Vector2.Lerp(from, to, moved), float.Lerp(low, high, moved) + .085f * MathF.Sin(MathF.PI * moved) + .012f), weight);
    }

    private static Vector3 Palm(XPerson sim, Skeleton skeleton, BonePose[] bones, bool left)
    {
        var hand = bones[GetSkeletonInfo(skeleton).IndexByNameIgnoreCase[left ? "L_HAND" : "R_HAND"]];
        return (hand.WorldTranslation + Vector3.Transform(new Vector3(.195f, 0, 0), hand.WorldRotation)) * YouthSize(sim.Youth) * (sim.AnimatorBodyScale / 3);
    }

    private static void PointAtHole(ToddlerPlay play, XPerson sim, Skeleton skeleton, BonePose[] bones, float alpha)
    {
        if (play is { Kind: ToddlerPlayKind.Sorter, SpillFrom: { } spill })
        {
            var shock = play.Frame + alpha - spill - ToddlerPlay.SpillPour;
            Lean(skeleton, bones, .10f * Between(shock, -8, 3, 5) - .30f * Thrown(3) + .05f * MathF.Sin(shock * .5f) * Thrown(6));
            Nod(skeleton, bones, .22f * Between(shock, 14, 44, 9));
            Shake(skeleton, bones, .24f * MathF.Sin(shock * .5f) * Between(shock, 8, 34, 7));
            foreach (var left in new[] { true, false })
                Hand(sim, skeleton, bones, left, new(left ? -.42f : .42f, .78f + .05f * MathF.Sin(shock * .6f + (left ? 0 : 1.2f)), .28f), Thrown(left ? 4 : 0));
            return;

            float Thrown(float late) => Ease((shock - late) / 7) * (1 - Ease((shock - 24 - late) / 15));
        }
        if (Sorting(play, alpha) is not var (shape, step)) return;
        Nod(skeleton, bones, .30f * Between(step, ToddlerPlay.Drop, ToddlerPlay.ShapeTicks, 7));
        if (shape % 2 == 0) return;
        var at = ToyBench(play, sim);
        var hole = SorterShapes[shape].Hole;
        var weight = Between(step, 0, ToddlerPlay.ShapeTicks, 15);
        var tap = .5f + .5f * MathF.Cos(MathF.Tau * Math.Clamp((step - 12) / 17, 0, 2));
        Lean(skeleton, bones, (.62f - .34f * tap) * weight);
        Hand(sim, skeleton, bones, at(hole, 0).X < 0, at(hole, LidTop + .12f + .42f * tap), weight);
    }

    private void AddHeldShape(ToddlerPlay play, Matrix4x4 root, LotCamera camera, bool worldSpace, List<Part> parts,
        SceneExporter.VertexArena? arena, float alpha)
    {
        if (Sorting(play, alpha) is not var (shape, step) || step < ToddlerPlay.Grasp || step >= ToddlerPlay.Drop) return;
        var spot = ShapeSpot(shape, step, ToyBench(play, play.Child));
        if (StateFor(play.Child).ToyPalm is { } palm)
            spot = Vector3.Lerp(palm - new Vector3(0, ShapeRise + .012f, 0), spot, Ease((step - ToddlerPlay.Grasp - 4) / (ToddlerPlay.OverHole - ToddlerPlay.Grasp - 6)));
        var turn = Matrix4x4.CreateRotationY(MathF.Atan2(root.M31, root.M33));
        DrawProp(SorterShapes[shape].Block, Matrix4x4.CreateRotationY(.55f * Fumble(play, alpha)) * turn * Matrix4x4.CreateTranslation(root.Translation + Vector3.TransformNormal(spot, turn)), camera, worldSpace, parts, arena);
    }
}
