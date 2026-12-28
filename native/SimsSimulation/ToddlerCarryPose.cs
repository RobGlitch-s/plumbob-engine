using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private IReadOnlyList<BonePose> MovingPose(XPerson person, Skeleton skeleton, float alpha, Func<float, float, float> elevation)
    {
        var pose = Pose.ApplyHeadAdjustment(skeleton, AnimationPose(person, skeleton, alpha), person.AnimatorHeadAdjustment,
            PoseScratch(skeleton.Bones.Count), person.AnimatorWalkingLean, person.Manner?.Move(person, alpha) ?? default);
        if (person.SceneMember?.Pose is { } staged) return staged(skeleton, pose, alpha * PluginScene.TickSeconds);
        if (person.ReachAnimationActive && person.AnimationPlayback?.FloorPickup is { } item && pose is BonePose[] reaching)
            ReachFloorObject(person, skeleton, reaching, item, alpha, elevation);
        if (person.CribReleaseTime is { } released && person.ToddlerCarry == null && person.NativeRoute == null &&
            unchecked((uint)(person.AnimatorMilliseconds - released)) < 12 * 42 && pose is BonePose[] recovery &&
            StepIntoStance(skeleton, recovery, 63 + (person.AnimatorMilliseconds - released) / 42f + alpha))
            Pose.ApplyHeadAdjustment(skeleton, recovery, 0, recovery);
        if (person.Huggle is { Frame: > 0 } hug && pose is BonePose[] hugging)
            CloseHuggle(hug, person, skeleton, hugging, alpha);
        if (person.ToddlerCarry is { Action: ToddlerAction.Toss, Refusing: false, ActionFrame: > 0 } tossed && pose is BonePose[] tossing)
            Toss(tossed, person == tossed.Actor, skeleton, tossing, tossed.ActionFrame + alpha);
        UpdateCradle(person, skeleton, pose, alpha);
        if (person.ToddlerCarry is { Frame: > 57, FloorCare: false } held && held.Child == person && person.Crib is not ({ Moving: true } or { Inside: true }) &&
            pose is BonePose[] resting && RestHands(held, person, skeleton, resting, alpha))
            Pose.ApplyHeadAdjustment(skeleton, resting, 0, resting);
        if (person.ToddlerCarry is { Child.Crib: { Fetching: true } readying } early && early.Actor == person && pose is BonePose[] fetching)
            PrepareReach(early, readying, skeleton, fetching, alpha);
        if (person.Play is { Playing: true, Item: not null } toy && pose is BonePose[] playing)
            PlayReach(toy, person, skeleton, playing, alpha);
        if (person.Youth == YouthStage.Toddler && ToddlerCrawl.IsDown(person) && pose is BonePose[] seat && ClearHands(skeleton, seat))
            Pose.ApplyHeadAdjustment(skeleton, seat, 0, seat);
        if (person.ToddlerFacing is { } turning && turning.Turn(person, alpha) is { Phase: > 0 } turn &&
            Math.Abs(turn.Delta) > .01f && pose is BonePose[] pivot)
        {
            if (TurnStep(skeleton, pivot, turn.Phase, turn.Delta, ToddlerCrawl.IsDown(person), person.Crawl is { OnFloor: true, Sit: > .5f }))
                return Pose.ApplyHeadAdjustment(skeleton, pivot, 0, pivot);
            return pose;
        }
        if (person.Crawl is { Sit: > .5f, Weight: 0 } && ScootOf(person, alpha) is { Delta: not 0 } scoot && pose is BonePose[] shuffling)
            return SeatedScoot(skeleton, shuffling, scoot.Phase, scoot.Delta) ? Pose.ApplyHeadAdjustment(skeleton, shuffling, 0, shuffling) : pose;
        if (person.ToddlerCarry is { Child.Crib.Fetching: true }) return pose;
        if (person.ToddlerCarry is not { FloorCare: false, ActionFrame: 0, Frame: > 0 } pair ||
            pair.Actor != person || pose is not BonePose[] bones) return pose;
        if (pair.Child.Crib is { } bed && (bed.Moving || bed.Easing))
        {
            ReachIntoCrib(pair, bed, skeleton, bones, alpha);
            if (bed.Moving) return pose;
        }
        if (pair.Child.Crib is { Kind: not CribKind.Crib, Inside: true } place)
        {
            TendReach(pair, place, skeleton, bones, alpha);
            return pose;
        }
        var frame = CarryFrame(pair, alpha);
        var routed = pair.FromRoute && !pair.Lowering;
        var step = frame;
        if (routed && frame > 63) step = pair.Walking ? 63 + pair.HoldTicks + alpha : 63;
        var adjusted = StepIntoStance(skeleton, bones, step);
        var weight = Ease((frame - 18) / 12) * (1 - Ease((frame - 58) / 14));
        if (weight > 0 && StateFor(person).Cradle is { } contact)
        {
            var ground = new Vector3(0, GroundRise(pair, elevation), ReachDistance(pair));
            var origin = LiftPath(pair, frame, ground, contact.Seat);
            var rise = Ease((frame - ToddlerCarry.LiftOff) / 33);
            var (height, away) = SitsForPickup(pair) ? (.23f, .03f) : pair.Kneeling ? (.35f, .118f) : (.545f, -.018f);
            var ribs = origin + new Vector3(0, float.Lerp(height, pair.Kneeling ? .547f : .545f, rise), away * (1 - rise));
            var support = Ease((frame - 43) / 13);
            var scoop = Ease((frame - 55) / 11);
            var back = Ease((frame - 45) / 14);
            var spread = .131f + .117f * (1 - Ease((frame - 26) / 6));
            var clear = (pair.Kneeling ? .029f : .008f) * support * (1 - scoop);
            var left = ribs + new Vector3(-spread - clear - .025f * support + .105f * scoop,
                -.29f * support - .012f * scoop, .01f + .047f * support * (1 - scoop));
            var right = ribs + new Vector3(spread - .084f * back * back, .014f * back, .014f + .112f * back + .035f * Ease((frame - 60) / 6));
            var scale = YouthSize(person.Youth) * (person.AnimatorBodyScale / 3);
            var extension = .98f + .02f * Ease((frame - 30) / 5);
            adjusted |= ReachPalm(skeleton, bones, true, left / scale, weight, .225f, extension: extension);
            adjusted |= ReachPalm(skeleton, bones, false, right / scale, weight, .225f, extension: extension);
        }
        return adjusted ? Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones) : pose;
    }

    private static void Toss(ToddlerCarry pair, bool parent, Skeleton skeleton, BonePose[] bones, float t)
    {
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        var laughing = Between(t, 47, pair.ActionLength - 4, 10);
        var shake = MathF.Sin(t * .62f) * laughing;
        if (parent)
        {
            Stoop(skeleton, bones, new(0, -.34f * Ease((t - 9) / 12) * (1 - Ease((t - 24) / 7)) - .30f * Between(t, 38, 56, 7) - .035f * (shake + laughing), 0));
            Lean(skeleton, bones, -.07f * laughing + .03f * shake);
            Nod(skeleton, bones, .16f * laughing + .06f * shake);
            return;
        }
        Lean(skeleton, bones, -.09f * laughing + .07f * shake);
        Nod(skeleton, bones, -.26f * laughing - .08f * shake);
    }

    private static float Airborne(ToddlerCarry pair, float alpha) => pair is { Action: ToddlerAction.Toss, Refusing: false }
        ? .25f - MathF.Pow(Math.Clamp((pair.ActionFrame + alpha - 31) / 10f, 0, 1) - .5f, 2) : 0;

    private static bool SitsForPickup(ToddlerCarry pair) =>
        pair is { Kneeling: true, FloorCare: false, Seat: null, Child.Crawl.Rest: not null };

    private static float GroundRise(ToddlerCarry pair, Func<float, float, float> elevation) =>
        (elevation(pair.Ground.X / 16f, pair.Ground.Y / 16f) -
         elevation(pair.Actor.Position.X / 16f, pair.Actor.Position.Y / 16f)) / 40;

    private static float ReachDistance(ToddlerCarry pair) =>
        new Vector2(pair.Spot.X - (pair.Actor.AnimatorRootX ?? pair.Actor.Position.X), pair.Spot.Y - (pair.Actor.AnimatorRootY ?? pair.Actor.Position.Y)).Length() / 16;

    private static Vector3 LiftPath(ToddlerCarry pair, float frame, Vector3 ground, Vector3 seat)
    {
        if (frame <= ToddlerCarry.LiftOff) return ground;
        if (frame >= 70) return seat;
        float height = Ease((frame - ToddlerCarry.LiftOff) / 28);
        height += height * (1 - height) * (1 - height) * (1 - height);
        var draw = Ease((frame - ToddlerCarry.LiftOff) / 27);
        var body = Ease((frame - ToddlerCarry.LiftOff) / 33);
        var teen = pair.Actor.Youth == YouthStage.Teen;
        var end = new Vector3(-.053f, teen ? .608f : .805f, teen ? .37f : .435f);
        var path = Vector3.Lerp(ground, end, draw);
        path.Y = float.Lerp(ground.Y, end.Y, height) + (SitsForPickup(pair) ? .331f : pair.Kneeling ? .201f : 0) * (height - body);
        return Vector3.Lerp(path, seat, Ease((frame - 57) / 13));
    }

    private void UpdateCradle(XPerson person, Skeleton skeleton, IReadOnlyList<BonePose> pose, float alpha)
    {
        var state = StateFor(person);
        state.CarrierRig = skeleton;
        state.Cradle = null;
        if (person.ToddlerCarry is not { Frame: >= 19 } pair || pair.Actor != person) return;
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        if (!index.TryGetValue("L_HAND", out var left) || !index.TryGetValue("R_HAND", out var right) ||
            !index.TryGetValue("L_ARM1", out var l) || !index.TryGetValue("R_ARM1", out var r)) return;
        var across = pose[r].WorldTranslation - pose[l].WorldTranslation;
        var angle = MathF.Atan2(-across.Z, across.X);
        var scale = YouthSize(person.Youth) * (person.AnimatorBodyScale / 3f);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
        var seat = pose[left].WorldTranslation * scale + Vector3.Transform(new Vector3(-.043f, -.395f, -.018f), turn);
        var grip = Ease((CarryFrame(pair, alpha) - 58) / 13);
        var tickling = pair is { Action: ToddlerAction.Tickle, ActionFrame: > 0, Refusing: false };
        if (pair is { Action: ToddlerAction.Toss, ActionFrame: > 0, Refusing: false })
            grip *= 1 - Between(pair.ActionFrame + alpha, 22, 49, 7);
        else if (pair.ActionFrame > 0 && !tickling)
            grip *= 1 - Ease(Math.Min(pair.ActionFrame + alpha, pair.ActionLength - pair.ActionFrame - alpha) / 12);
        if (pair.Child.Crib is { } bed) grip *= 1 - Ease(CribTime(bed, alpha) / 10);
        if (grip > 0 && pose is BonePose[] bones)
        {
            var chest = (pose[l].WorldTranslation + pose[r].WorldTranslation) * scale * .5f;
            var local = Vector3.Transform(seat - chest, Quaternion.Conjugate(turn));
            var teen = person.Youth == YouthStage.Teen;
            var target = new Vector3(Math.Clamp(local.X, -.06f, .015f),
                Math.Max(local.Y + .025f, teen ? -.645f : -.684f),
                teen ? Math.Clamp(local.Z, .344f, .36f) : Math.Clamp(local.Z, .37f, .403f));
            if (tickling)
            {
                var time = pair.ActionFrame + alpha;
                target.Z += (teen ? .036f : .024f) * Ease(time / 13) * Ease((pair.ActionLength - time) / 9);
            }
            seat += Vector3.Transform(target - local, turn) * grip;
            var under = seat + Vector3.Transform(new Vector3(-.097f, .284f, .012f), turn);
            var back = seat + Vector3.Transform(new Vector3(.054f, .494f, .098f), turn);
            if (index.TryGetValue("L_ARM2", out var lower) && index.TryGetValue(pose[l].Parent, out var parent))
            {
                var acrossSeat = Vector3.Transform(Vector3.Normalize(new Vector3(1, .14f, -.15f)), turn);
                var palm = Swing(Vector3.Transform(Vector3.UnitX, pose[left].WorldRotation), acrossSeat);
                AimLimb(bones, parent, l, lower, left, under / scale, grip, new(-3.7f, -.5f, .2f),
                    Quaternion.Slerp(Quaternion.Identity, palm, grip));
            }
            if (tickling)
                TickleReach(index, bones, r, right, seat, turn, scale, pair.ActionFrame + alpha, teen);
            else ReachPalm(skeleton, bones, false, back / scale, grip, .195f);
            Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        }
        var middle = (pose[l].WorldTranslation + pose[r].WorldTranslation) * scale * .5f;
        if (pair.ActionFrame > 0 && !tickling && pose is BonePose[] arms)
        {
            var near = .285f - Vector3.Transform(seat - middle, Quaternion.Conjugate(turn)).Z;
            var push = near <= 0 ? 0 : near < .08f ? near * near / .16f : near - .04f;
            if (push > 0)
            {
                var away = Vector3.Transform(new Vector3(0, 0, push), turn);
                seat += away;
                foreach (var side in "LR")
                    if (index.TryGetValue($"{side}_ARM1", out var upper) && index.TryGetValue($"{side}_ARM2", out var lower) &&
                        index.TryGetValue($"{side}_HAND", out var hand) && index.TryGetValue(pose[upper].Parent, out var parent))
                        AimLimb(arms, parent, upper, lower, hand, pose[hand].WorldTranslation + away / scale, 1, Vector3.Zero);
                Pose.ApplyHeadAdjustment(skeleton, arms, 0, arms);
            }
        }
        state.Cradle = (pair, person.AnimatorMilliseconds, alpha, seat, angle * (4 / MathF.PI), middle);
    }

    private static bool SeatedScoot(Skeleton skeleton, BonePose[] pose, float phase, float delta)
    {
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var left = delta < 0;
        var side = left ? "L" : "R";
        if (!index.TryGetValue("PELVIS", out var pelvis) || !index.TryGetValue("SPINE", out var spine) || !index.TryGetValue("HEAD", out var head) ||
            !index.TryGetValue(side + "_ARM1", out var upper) || !index.TryGetValue(side + "_ARM2", out var lower) ||
            !index.TryGetValue(side + "_HAND", out var hand) || !index.TryGetValue(pose[upper].Parent, out var parent)) return false;
        var plant = Ease(phase / .22f) * (1 - Ease((phase - .8f) / .2f));
        var outward = left ? -1 : 1;
        Bend(spine, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -outward * .3f * plant));
        Bend(head, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, outward * .16f * plant));
        TurnStep(skeleton, pose, phase, delta, true, true);
        Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
        var hip = pose[pelvis].WorldTranslation;
        var held = Quaternion.CreateFromAxisAngle(Vector3.UnitY, delta * (MathF.PI / 4) * (Ease(.5f) - Ease(Math.Clamp(phase, .22f, .8f))));
        var spot = Vector3.Transform(new Vector3(outward * .66f, .13f, hip.Z + .12f), held);
        var lift = MathF.Sin(Math.Clamp(phase / .22f, 0, 1) * MathF.PI) + MathF.Sin(Math.Clamp((phase - .8f) / .2f, 0, 1) * MathF.PI);
        AimLimb(pose, parent, upper, lower, hand, Vector3.Lerp(pose[hand].WorldTranslation, spot, plant) + Vector3.UnitY * (.14f * lift), 1,
            new Vector3(outward, .1f, -.6f) * plant);
        var free = left ? "R" : "L";
        if (index.TryGetValue(free + "_ARM1", out var shoulder) && index.TryGetValue(free + "_ARM2", out var elbow) && index.TryGetValue(free + "_HAND", out var palm) &&
            index.TryGetValue(free + "_LEG", out var thigh) && index.TryGetValue(free + "_LEG1", out var knee) && index.TryGetValue(pose[shoulder].Parent, out var root))
        {
            var rest = Vector3.Lerp(pose[thigh].WorldTranslation, pose[knee].WorldTranslation, .7f) + new Vector3(0, .24f, 0);
            AimLimb(pose, root, shoulder, elbow, palm, Vector3.Lerp(pose[palm].WorldTranslation, rest, plant), 1, new Vector3(-outward, -.2f, -.4f) * plant);
            Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
            Bend(palm, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -1.15f * plant));
        }
        return true;

        void Bend(int bone, Quaternion by)
        {
            var world = by * pose[bone].WorldRotation;
            pose[bone] = pose[bone] with { LocalRotation = Quaternion.Conjugate(world) * pose[index[pose[bone].Parent]].WorldRotation };
            Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
        }
    }

    private static bool ClearHands(Skeleton skeleton, BonePose[] pose)
    {
        const float floor = .06f, belly = .38f, chest = .25f, back = .08f;
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        if (!index.TryGetValue("PELVIS", out var pelvis) || !index.TryGetValue("NECK", out var neck) ||
            !index.TryGetValue("HEAD", out var crown)) return false;
        var skull = pose[crown].WorldTranslation + Vector3.Transform(new Vector3(.29f, 0, 0), pose[crown].WorldRotation);
        var jaw = pose[crown].WorldTranslation + Vector3.Transform(new Vector3(.08f, 0, .16f), pose[crown].WorldRotation);
        var hip = pose[pelvis].WorldTranslation;
        var trunk = pose[neck].WorldTranslation - hip;
        var height = trunk.Length();
        var up = trunk / height;
        var weight = Ease((.62f - hip.Y) / .25f) * Ease((up.Y + Math.Max(0, up.Z) - .45f) / .2f);
        if (weight <= 0) return false;
        var right = Vector3.Transform(-Vector3.UnitY, pose[pelvis].WorldRotation);
        right = Vector3.Normalize(right - up * Vector3.Dot(right, up));
        var front = Vector3.Cross(right, up);
        var moved = false;
        foreach (var arm in "LR")
        {
            if (!index.TryGetValue($"{arm}_ARM1", out var upper) || !index.TryGetValue($"{arm}_ARM2", out var lower) ||
                !index.TryGetValue($"{arm}_HAND", out var hand) || !index.TryGetValue(pose[upper].Parent, out var parent)) continue;
            var wrist = pose[hand].WorldTranslation;
            var push = Vector3.Zero;
            var away = MathF.Sign(Vector3.Dot(pose[upper].WorldTranslation - hip, right));
            foreach (var along in new[] { 0, .15f, .28f })
            {
                var point = wrist + Vector3.Transform(new Vector3(along, 0, 0), pose[hand].WorldRotation) + push;
                var from = point - hip;
                var level = Vector3.Dot(from, up) / height;
                var (across, ahead) = (Vector3.Dot(from, right), Vector3.Dot(from, front) + back);
                var depth = float.Lerp(belly, chest, Math.Clamp(level, 0, 1)) + back + (arm == 'L' ? .07f : 0);
                var side = float.Lerp(.5f, .29f, Ease(level / .4f));
                var (aside, forth) = (Math.Clamp(Math.Abs(across) / side, 0, 1), Math.Clamp(Math.Abs(ahead) / depth, 0, 1));
                var before = Ease((MathF.Sign(ahead) * forth - aside) * 1.2f + .5f);
                var (outward, beyond) = (depth * (1 - aside * aside * aside) - ahead, side * (1 - forth * forth * forth) - away * across);
                var inside = Ease((level + .25f) / .2f) * (1 - Ease((level - .9f) / .15f));
                push += (front * (Math.Max(0, outward) * before) + right * (away * Math.Max(0, beyond) * (1 - before))) * inside;
                var toward = wrist + Vector3.Transform(new Vector3(along, 0, 0), pose[hand].WorldRotation) + push - skull;
                if (toward.Length() is > .01f and < .4f and var near) push += toward * (.4f / near - 1);
                point = wrist + Vector3.Transform(new Vector3(along, 0, 0), pose[hand].WorldRotation) + push;
                push.Y += Math.Max(0, Math.Max(floor, Math.Max(Lap("L", point), Lap("R", point))) - point.Y);
            }
            foreach (var along in new[] { .75f, .5f })
            {
                var toward = Vector3.Lerp(pose[lower].WorldTranslation, wrist + push, along) - skull;
                if (toward.Length() is > .01f and < .45f and var near) push += toward * ((.45f / near - 1) / along);
                var forearm = Vector3.Lerp(pose[lower].WorldTranslation, wrist + push, along);
                push.Y += Math.Max(0, Math.Max(Lap("L", forearm), Lap("R", forearm)) - forearm.Y) / along;
            }
            var shoulder = pose[upper].WorldTranslation;
            var length = Vector3.Distance(shoulder, pose[lower].WorldTranslation) + Vector3.Distance(pose[lower].WorldTranslation, wrist);
            var raised = wrist + push - shoulder;
            var spare = raised.Length() / length - .8f;
            if (spare > 0) push -= Vector3.Normalize(raised) * (length * (spare - .08f * (1 - MathF.Exp(-spare / .08f))) * Ease(raised.Y / (.2f * length)));
            foreach (var along in new[] { 0, .15f, .28f })
            foreach (var (centre, radius) in new[] { (skull, .44f), (jaw, .34f) })
            {
                var toward = wrist + Vector3.Transform(new Vector3(along, 0, 0), pose[hand].WorldRotation) + push - centre;
                if (toward.Length() is > .01f and var near && near < radius) push += Vector3.Normalize(toward / near + front * .8f) * (radius - near);
            }
            if (push == Vector3.Zero) continue;
            moved |= AimLimb(pose, parent, upper, lower, hand, wrist + push * weight, 1,
                Vector3.Lerp(new(arm == 'L' ? -1 : 1, -.3f, -.5f), new(arm == 'L' ? -1 : 1, .4f, .2f), Ease((wrist.Y - pose[upper].WorldTranslation.Y) / .3f)) * Math.Min(1, push.Length() * 8) * weight);
        }
        return moved;

        float Lap(string leg, Vector3 point)
        {
            if (!index.TryGetValue(leg + "_LEG", out var thigh) || !index.TryGetValue(leg + "_LEG1", out var knee)) return 0;
            var (start, end) = (pose[thigh].WorldTranslation, pose[knee].WorldTranslation);
            var (run, offset) = (new Vector2(end.X - start.X, end.Z - start.Z), new Vector2(point.X - start.X, point.Z - start.Z));
            var along = Math.Clamp(Vector2.Dot(offset, run) / Math.Max(.01f, run.LengthSquared()), 0, 1);
            var beside = Vector2.Distance(offset, run * along) / .32f;
            return beside >= 1 ? 0 : (float.Lerp(start.Y, end.Y, along) + .19f) * Ease((1 - beside) * 1.6f) * Ease(along / .35f);
        }
    }

    private bool RestHands(ToddlerCarry pair, XPerson child, Skeleton skeleton, BonePose[] pose, float alpha)
    {
        if (TryStateFor(pair.Actor)?.Cradle is not { } cradle || cradle.Owner != pair) return false;
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var weight = Ease((CarryFrame(pair, alpha) - 57) / 14);
        var scale = YouthSize(child.Youth) * (child.AnimatorBodyScale / 3f);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (cradle.Turn + 3.45f) * (MathF.PI / 4));
        var chest = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -cradle.Turn * (MathF.PI / 4));
        var back = Quaternion.Conjugate(chest * turn);
        var origin = Vector3.Transform(cradle.Seat - cradle.Chest, chest);
        origin += new Vector3(0, .852f, .44f) * Airborne(pair, alpha);
        var moved = false;
        foreach (var side in "LR")
        {
            if (!index.TryGetValue($"{side}_ARM1", out var upper) || !index.TryGetValue($"{side}_ARM2", out var lower) ||
                !index.TryGetValue($"{side}_HAND", out var hand) || !index.TryGetValue(pose[upper].Parent, out var parent)) continue;
            var wrist = OnChest(pose[hand].WorldTranslation);
            var palm = OnChest(pose[hand].WorldTranslation + Vector3.Transform(new Vector3(.3f, 0, 0), pose[hand].WorldRotation));
            var inside = Math.Max(Depth(wrist), Depth(palm)) * weight;
            if (inside <= 0) continue;
            var target = Vector3.Transform(wrist + new Vector3(0, .3f * inside, inside) - origin, back) / scale;
            moved |= AimLimb(pose, parent, upper, lower, hand, target, 1,
                Vector3.Transform(new Vector3(side == 'L' ? .5f : -.5f, -1, .5f), back) * Math.Min(1, inside * 12));
        }
        return moved;

        Vector3 OnChest(Vector3 point) => origin + Vector3.Transform(Vector3.Transform(point * scale, turn), chest);

        static float Depth(Vector3 point) => Math.Max(0, .135f - point.Z) *
            (1 - Ease((Math.Abs(point.X) - .27f) / .07f)) * (1 - Ease((point.Y - .03f) / .06f));
    }

    private static void TickleReach(IReadOnlyDictionary<string, int> index, BonePose[] bones, int arm, int hand,
        Vector3 seat, Quaternion turn, Vector3 scale, float time, bool teen)
    {
        float Touch(float start, float contact, float end) =>
            Ease((time - start) / (contact - start)) * (1 - Ease((time - contact) / (end - contact)));
        var around = Ease((time - 2) / 12) * (1 - Ease((time - 57) / 15));
        var tap = Touch(13, 21, 26) + Touch(26, 31, 39) + Touch(39, 44, 50) + Touch(50, 55, 62);
        var path = Vector3.Lerp(new(.054f, .494f, .098f), new(.176f, .495f, -.043f), around);
        path += new Vector3(teen ? -.052f : -.042f, .032f, .012f) * tap;
        path.Z += .154f * around * (1 - around);
        var axis = Vector3.Transform(Vector3.UnitX, bones[hand].WorldRotation);
        var forward = Vector3.Transform(Vector3.Normalize(new Vector3(-.23f, .21f, 1)), turn);
        var rotate = Quaternion.Slerp(Quaternion.Identity, Swing(axis, forward), around);
        var wrist = (seat + Vector3.Transform(path, turn)) / scale - Vector3.Transform(axis, rotate) * (.195f + .085f * around);
        var pole = Vector3.Lerp(new(1, -.55f, -.3f), Vector3.Transform(new Vector3(1.3f, -2.35f, -1.75f), turn), around);
        AimLimb(bones, index[bones[arm].Parent], arm, index["R_ARM2"], hand, wrist, 1, pole, rotate);
    }

    private static float CarryFrame(ToddlerCarry pair, float alpha) =>
        pair.Frame + (pair.ActionFrame > 0 ? 0 : pair.Lowering ? -alpha : alpha);

    private static float Ease(float value)
    {
        value = Math.Clamp(value, 0f, 1f);
        return value * value * (3 - 2 * value);
    }

    private (float, float, float, float) CarryOrigin(ToddlerCarry pair, float x, float y, float altitude,
        float direction, float alpha, Func<float, float, float> elevation)
    {
        var frame = CarryFrame(pair, alpha);
        var lift = Ease((frame - ToddlerCarry.LiftOff) / 33);
        var ground = new Vector3(pair.Spot.Y / 16f - y, frame >= 70 ? 0 : GroundRise(pair, elevation), pair.Spot.X / 16f - x);
        var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, AvatarDirection.LotFacingAngle(direction));
        var offset = ground;
        if (TryStateFor(pair.Actor)?.Cradle is { } cradle && cradle.Owner == pair)
        {
            var seated = Ease((frame - 50) / 22);
            var local = Vector3.Transform(ground, Quaternion.Conjugate(facing));
            if (pair.Child.Crib is { Moving: true } bed)
            {
                var t = CribTime(bed, alpha);
                var center = new Vector3(bed.Center.Y / 16f - y, elevation(bed.Center.X / 16f, bed.Center.Y / 16f) / 40 -
                    elevation(x, y) / 40 + SeatBase(bed), bed.Center.X / 16f - x);
                offset = Vector3.Transform(CribPath(bed.Kind, t, cradle.Seat, Vector3.Transform(center, Quaternion.Conjugate(facing))), facing);
                var look = direction + 4f + (cradle.Turn - .55f) * (1 - Ease(t / 20));
                return (x + offset.Z, y + offset.X, altitude + offset.Y,
                    look + AvatarDirection.ShortestDelta(look, bed.Facing) * Ease((t - 17) / 27));
            }
            offset = Vector3.Transform(LiftPath(pair, frame, local, cradle.Seat), facing);
            direction += seated * cradle.Turn;
        }
        offset += Vector3.Transform(new Vector3(0, .852f, .44f), facing) * Airborne(pair, alpha);
        return (x + offset.Z, y + offset.X, altitude + offset.Y, direction + 4f - .55f * lift);
    }

    private static Quaternion CareRotation(Quaternion basis, int[][] keys, float time)
    {
        for (var i = 1; i < keys.Length; i++)
        {
            var b = keys[i];
            if (time > b[0]) continue;
            var a = keys[i - 1];
            return Quaternion.Slerp(Rotation(a), Rotation(b), Ease((time - a[0]) / (b[0] - a[0])));
        }
        return basis;

        Quaternion Rotation(int[] q) => q.Length < 5 ? basis : Quaternion.Normalize(new(q[1], q[2], q[3], q[4]));
    }

    private static IReadOnlyList<BonePose> CarryPose(ToddlerCarry pair, XPerson person, Skeleton skeleton,
        IReadOnlyList<BonePose> basis, float alpha)
    {
        if (!YouthClothing.TryGetValue(pair.Child, out var outfit) || outfit.Shape.Lift is not { Length: >= 8 } keys) return basis;
        var bind = Pose.BindPose(skeleton);
        var indices = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var result = PoseScratch(basis.Count);
        var frame = CarryFrame(pair, alpha);
        var tick = alpha;
        if (PottyWait(pair.Child) > 0) alpha = 0;
        var guiding = pair.Seat != null && person == pair.Actor;
        var care = pair.ActionFrame > 0 && pair.Action is { } action ?
            outfit.Shape.Care?.GetValueOrDefault(guiding ? "TrainerA" : (pair.Refusing ? "Decline" : action.ToString()) + (person == pair.Child ? "T" : "A")) : null;
        var reach = Ease((frame - 10) / 22);
        var rise = Ease((frame - 11) / 21);
        var lift = Ease((frame - ToddlerCarry.LiftOff) / 33);
        var young = person == pair.Child;
        if (young && pair is { Lowering: true, Kneeling: true, Seat: not null }) rise = Ease((frame - 21) / 11);
        var pickup = !pair.FloorCare && pair.Seat == null;
        var landing = pickup && pair.HoldTicks > 0;
        var teen = pair.Actor.Youth == YouthStage.Teen;
        var scale = pair.Actor.AnimatorBodyScale * (teen ? 1.14f : 1f);
        var gap = ReachDistance(pair) * 16;
        if (pair.Seat != null && pair.Kneeling) gap += 1.5f;
        var approach = gap * 3 / (16 * Math.Max(.1f, scale)) - (teen ? 1.24f : pair.Kneeling ? 1.6f : 1.8f);
        var depth = (pair.Kneeling ? pair.FloorCare ? 1.16f : 1.205f : 1.0f) * reach * (1 - lift);
        if (pickup)
            depth += .027f * Ease((frame - 29) / 8) * (1 - Ease((frame - 37) / 6));
        if (pair.Action == ToddlerAction.Diaper)
            depth += .093f * Ease(pair.ActionFrame / 13f) * (1 - Ease((pair.ActionFrame - 57) / 15f));
        var length = teen ? 2.04f : 2.77f;
        var advance = approach * reach * (1 - lift);
        if (guiding)
        {
            var t = pair.ActionFrame + alpha;
            var coaching = Ease((t - 25) / 12) * (1 - Ease((t - 63) / 12));
            var lowering = SeatedWeight(pair.Child, t) * (1 - coaching);
            advance += (pair.Kneeling ? 1.36f : .47f) * lowering - .22f * coaching;
            if (!pair.Kneeling) advance += .84f * BackStep(t) * (1 - coaching);
            depth += (pair.Kneeling ? -.074f : .086f) * lowering;
        }
        else if (pair.Action == ToddlerAction.Potty)
            advance -= .53f * Ease((pair.ActionFrame - 7) / 17f) * (1 - Ease((pair.ActionFrame - 75) / 17f));
        var support = Ease((frame - 9) / 15) * (1 - Ease((frame - 47) / 17));
        var clock = pair.HoldTicks % 147 + (pair.Lowering ? 0f : alpha);
        var settle = Ease((frame - 64) / 12) * (1 - Ease((clock - 13) / 18)) * (1 - Ease((pair.HoldTicks - 40) / 4f));
        var free = Ease((frame - 57) / 16);
        var resume = pair.FromRoute && !pair.Lowering ? Ease((pair.HoldTicks + alpha) / 12) : 1;
        var plant = Ease((frame - 4) / 6) * (1 - Ease((frame - 63) / 11) * resume);
        var relax = free * Ease((clock - 85) / 16) * (1 - Ease((clock - 116) / 19));
        for (int i = 0; i < basis.Count; i++)
        {
            var bone = basis[i];
            var rotation = bone.LocalRotation;
            var translation = bone.LocalTranslation;
            void Move(int index, float amount)
            {
                if (amount > 0 && index < keys.Length && keys[index].TryGetValue(bone.Name, out var q))
                    rotation = Quaternion.Slerp(rotation, Quaternion.Normalize(new Quaternion(q[0], q[1], q[2], q[3])), amount);
            }
            if (young)
            {
                var sitting = SitsForPickup(pair);
                var lower = bone.Name is "ROOT" or "PELVIS" || bone.Name.Contains("LEG", StringComparison.Ordinal) ||
                    bone.Name.Contains("FOOT", StringComparison.Ordinal) || bone.Name.Contains("TOE", StringComparison.Ordinal);
                if (sitting && lower)
                {
                    rotation = Quaternion.Slerp(rotation, bind[i].LocalRotation, lift);
                    if (bone.Name == "ROOT") translation = Vector3.Lerp(translation, new Vector3(0, 1.77f, 0), lift);
                }
                else if (pair.Kneeling)
                {
                    if (!keys[7].ContainsKey(bone.Name))
                        rotation = Quaternion.Slerp(rotation, bind[i].LocalRotation, rise);
                    if (bone.Name == "ROOT")
                    {
                        var level = pair.FloorCare ? 1.117f : .885f;
                        translation = Vector3.Lerp(translation, new Vector3(0, float.Lerp(level, 1.77f, lift),
                            pair.Seat != null ? -.855f : -.5f + .5f * lift), rise);
                    }
                }
                var reachUp = bone.Name switch
                {
                    "HEAD" => Ease((frame - 7) / 19),
                    "L_ARM1" or "L_ARM2" or "L_HAND" => Ease((frame - 15) / 18),
                    "R_ARM1" or "R_ARM2" or "R_HAND" => Ease((frame - 13) / 17),
                    _ => rise
                };
                if (!sitting || !lower) Move(pair.Kneeling ? 7 : 3, reachUp);
                if (pair.Kneeling && !pair.FloorCare && !sitting) Move(11, rise);
                var legLift = pickup && !pair.Kneeling ? bone.Name switch
                {
                    "R_LEG" => Ease((frame - 47) / 25),
                    "R_LEG1" or "R_FOOT" => Ease((frame - 41) / 30),
                    "L_LEG" or "L_LEG1" or "L_FOOT" => Ease((frame - 43) / 29),
                    _ => lift
                } : lift;
                Move(4, legLift);
                if (pickup)
                {
                    var lead = bone.Name switch
                    {
                        "HEAD" or "NECK" => 5,
                        "R_ARM1" or "R_ARM2" or "R_HAND" => 2,
                        "L_ARM2" or "L_HAND" => -2,
                        _ => 0
                    };
                    var response = frame + (landing ? -lead : lead);
                    if (landing)
                    {
                        var gaze = bone.Name is "HEAD" or "NECK";
                        var balance = gaze ? Ease((response - 42) / 24) : Ease((response - 36) / 14);
                        Move(pair.Kneeling ? 17 : 18, Ease((response - 13) / 16) * (1 - balance));
                    }
                    else
                        Move(19, Ease((response - 28) / 14) * (1 - Ease((response - 42) / 11)));
                    if (!landing || bone.Name is not ("HEAD" or "NECK"))
                        Move(16, Ease((frame - 42) / 12) * (1 - Ease((frame - 61) / 11)));
                }
                var delay = bone.Name switch
                {
                    "HEAD" or "NECK" => -5,
                    "SPINE1" => -2,
                    "R_ARM2" or "R_HAND" => 3,
                    "L_ARM2" or "L_HAND" => 5,
                    "R_LEG1" or "R_FOOT" => 7,
                    "L_LEG1" or "L_FOOT" => 10,
                    _ => 0
                };
                var beat = clock - delay;
                var glance = free * Ease((beat - 28) / 17) * (1 - Ease((beat - 61) / 21));
                Move(8, settle + free * .72f * Ease((beat - 86) / 16) * (1 - Ease((beat - 114) / 19)));
                Move(9, glance);
                if (bone.Name is "L_LEG1" or "R_LEG1" or "HEAD")
                {
                    var kick = bone.Name == "HEAD" ? .115f * MathF.Sin(clock * (MathF.Tau * 3 / 147)) :
                        .22f * MathF.Sin(clock * .32f + (bone.Name == "L_LEG1" ? 0 : 2.2f)) * (glance + relax);
                    rotation = Quaternion.CreateFromAxisAngle(bone.Name == "HEAD" ? Vector3.UnitX : Vector3.UnitY, kick * lift) * rotation;
                }
            }
            else
            {
                var lowerBody = bone.Name is "L_LEG" or "R_LEG" or "L_LEG1" or "R_LEG1" or "L_FOOT" or "R_FOOT";
                if (lowerBody && resume < 1)
                    rotation = Quaternion.Slerp(rotation, bind[i].LocalRotation, (1 - resume) * free);
                if (bone.Name is "ROOT" or "PELVIS" or "SPINE" or "SPINE2")
                {
                    rotation = Quaternion.Slerp(rotation, bind[i].LocalRotation, plant);
                    translation = Vector3.Lerp(translation, bind[i].LocalTranslation, plant);
                }
                Move(0, Ease((frame - 6) / 9));
                if (lowerBody)
                {
                    var step = bone.Name[0] == 'L' ? support : 0;
                    var dz = advance - step * approach;
                    var height = length * MathF.Cos(depth) - .76f * step * (1 - step);
                    var distance = MathF.Sqrt(height * height + dz * dz);
                    var upper = length * .524f;
                    var lower = length - upper;
                    var tilt = MathF.Atan2(dz, height);
                    var thigh = tilt - Bend(upper, lower) + .047f;
                    var shin = tilt + Bend(lower, upper) - .025f;
                    var open = (bone.Name[0] == 'L' ? .44f : -1.04f) * Ease((depth - .56f) / .56f);
                    var spread = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0, -height, -dz)), open);
                    var delta = bone.Name switch
                    {
                        "L_LEG" or "R_LEG" => Quaternion.CreateFromAxisAngle(Vector3.UnitX, -thigh) * Quaternion.Conjugate(spread),
                        "L_LEG1" or "R_LEG1" => Quaternion.CreateFromAxisAngle(Vector3.UnitX, thigh - shin),
                        _ => spread * Quaternion.CreateFromAxisAngle(Vector3.UnitX, shin)
                    };
                    var target = Quaternion.Conjugate(bind[i].WorldRotation) * delta * bind[indices[bone.Parent]].WorldRotation;
                    float Bend(float a, float b) => MathF.Acos(Math.Clamp((a*a + distance*distance - b*b) / (2*a*distance), -1, 1));
                    rotation = Quaternion.Slerp(rotation, target, Ease((frame - 5) / 5) * (1 - Ease((frame - 66) / 6)));
                }
                else Move(pair.Kneeling ? 6 : 1, reach);
                Move(2, lift);
                var arch = lift * (1 - lift);
                Move(5, 60f * arch * arch * (1 - lift) * (1 - lift) * (1 - lift));
                Move(10, settle + relax * .65f);
                if (bone.Name == "ROOT")
                {
                    translation.Y -= length * (1 - MathF.Cos(depth));
                    translation.Z += advance;
                }
            }
            if (care != null && care.TryGetValue(bone.Name, out var track))
                rotation = CareRotation(rotation, track, pair.ActionFrame + alpha);
            if (young && !pair.Refusing && pair.ActionFrame > 0 && bone.Name is "L_LEG1" or "R_LEG1")
            {
                var t = pair.ActionFrame + alpha - (bone.Name == "L_LEG1" ? 4 : 0);
                var swing = pair.Action switch
                {
                    ToddlerAction.Tickle => Ease((t - 21) / 6) * (1 - Ease((t - 55) / 9)) * .42f * MathF.Sin(t * .55f),
                    ToddlerAction.Toss => .47f * Ease((t - 27) / 8) * (1 - Ease((t - 42) / 11)),
                    ToddlerAction.Snuggle => .16f * Ease((t - 24) / 9) * (1 - Ease((t - 35) / 10)),
                    _ => 0
                };
                rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, swing) * rotation;
            }
            result[i] = bone with { LocalTranslation = translation, LocalRotation = rotation };
        }
        if (guiding && PottyWait(pair.Child) is > 0 and var waited) Encourage(skeleton, result, waited + tick);
        return result;
    }

    private static void Encourage(Skeleton skeleton, BonePose[] bones, float w)
    {
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        Nod(skeleton, bones, .20f * MathF.Sin(w * .42f) * Between(w, 12, 50, 8) + .16f * Between(w, 60, 90, 8));
        Lean(skeleton, bones, .14f * Between(w, 12, 90, 12) + .16f * (Between(w, 16, 46, 9) + Between(w, 62, 88, 8)));
        var praise = Between(w, ToddlerPotty.Praised - 6, ToddlerPotty.SitTicks, 10);
        if (praise <= 0) return;
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var chest = (bones[index["L_ARM1"]].WorldTranslation + bones[index["R_ARM1"]].WorldTranslation) * .5f;
        var apart = .09f + .42f * (.5f + .5f * MathF.Cos((w - ToddlerPotty.Praised) * .84f));
        foreach (var left in new[] { true, false })
            ReachPalm(skeleton, bones, left, chest + new Vector3(left ? -apart : apart, -.62f, 1.02f), praise, .195f, -.3f, .985f);
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }
}
