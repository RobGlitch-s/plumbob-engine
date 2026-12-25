using System.Numerics;
using SimsNative.Plugins;

namespace Local.Generations;

internal sealed class FarewellPlan
{
    internal const float HalfGap = .56f, StartZ = .74f, DoorZ = -1.05f;
    internal const int Seats = 6;

    internal Vector2 Origin { get; private set; }
    internal int Heading { get; private set; }
    internal int Level { get; }

    internal FarewellPlan(IPluginSimulation lot, short elder, PluginPlace from)
    {
        Level = from.Level;
        ChooseGround(lot, elder, new(from.X, from.Y));
    }

    internal static (float X, float Z) Seat(int slot) => slot switch
    {
        0 => (2.12f, .18f),
        1 => (1.99f, .76f),
        2 => (-2.15f, -.1f),
        3 => (-1.54f, -1.71f),
        4 => (-2.47f, -.84f),
        5 => (1.46f, -1.58f),
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };

    internal static Vector2 Turn(int heading, Vector2 v) => heading switch
    {
        0 => v,
        1 => new(-v.Y, v.X),
        2 => -v,
        _ => new(v.Y, -v.X)
    };

    internal Vector2 ToLot(float x, float z) => Origin + Turn(Heading, new(z, x));

    internal Vector2 ToScene(Vector2 lot)
    {
        var v = Turn((4 - Heading) & 3, lot - Origin);
        return new(v.Y, v.X);
    }

    internal static Vector2 Tile(PluginPlace at) => new(at.X, at.Y);

    internal PluginPlace Place(Vector2 lot) => new(MathF.Round(lot.X * 16) / 16, MathF.Round(lot.Y * 16) / 16, Level);

    internal PluginPlace SeatPlace(int slot)
    {
        var (x, z) = Seat(slot);
        return Place(ToLot(x, z));
    }

    internal static Vector2 Middle(Vector2 lot) => new(MathF.Floor(lot.X) + .5f, MathF.Floor(lot.Y) + .5f);

    internal bool Obscured(int view, int slot) => ((Heading + view) & 3) == 1 ? slot == 5 : slot is 0 or 1 or 3;

    private void ChooseGround(IPluginSimulation lot, short elder, Vector2 start)
    {
        var room = lot.GetRoom(new(start.X, start.Y, Level));
        var view = lot.ViewRotation;
        var edge = lot.LotSize - 2;
        var checkedPlaces = new Dictionary<PluginPlace, bool>();
        bool Clear(Vector2 at)
        {
            var place = Place(at);
            if (checkedPlaces.TryGetValue(place, out var clear)) return clear;
            clear = place is { X: >= 2, Y: >= 2 } && place.X < edge && place.Y < edge && lot.GetRoom(place) == room && lot.CanPlace(elder, place);
            return checkedPlaces[place] = clear;
        }

        var headings = Enumerable.Range(0, 4).Where(heading =>
        {
            var normal = Turn((heading + view) & 3, Vector2.UnitX);
            return normal.X + normal.Y > 0;
        }).ToArray();
        var mark = new Vector2(StartZ, HalfGap);
        var choices = new List<(float Distance, Vector2 Origin, int Heading)>();
        for (var dx = -10; dx <= 10; dx++)
        for (var dy = -10; dy <= 10; dy++)
        {
            var step = new Vector2(dx, dy) / 2;
            if (step.LengthSquared() > 25) continue;
            foreach (var heading in headings)
            {
                var threshold = Turn(heading, new(DoorZ, 0));
                var door = start + step - Turn(heading, mark) + threshold;
                door = new(MathF.Round(door.X * 2) / 2, MathF.Round(door.Y * 2) / 2);
                var origin = door - threshold;
                choices.Add((Vector2.Distance(origin + Turn(heading, mark), start) + 1.5f * Vector2.Distance(door, Middle(door)) +
                    (((heading + view) & 3) == 1 ? 0 : 1.5f), origin, heading));
            }
        }
        choices.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        var best = float.MaxValue;
        foreach (var (distance, origin, heading) in choices)
        {
            if (distance >= best) break;
            var cost = distance;
            var steps = (int)(Vector2.Distance(origin + Turn(heading, mark), start) * 2);
            for (var i = 2; i <= steps && cost < best; i++)
                if (!Clear(start + (origin + Turn(heading, mark) - start) * i / steps)) cost += 6;
            foreach (var z in new[] { StartZ, 1f, .3f, -.15f, -.6f, -1.05f, -1.4f })
            foreach (var x in new[] { -HalfGap, HalfGap, 0, -1.1f, 1.1f })
            {
                if (cost >= best) break;
                if (!Clear(origin + Turn(heading, new(z, x)))) cost += z == StartZ && Math.Abs(x) == HalfGap ? 20 : 4;
            }
            if (cost >= best) continue;
            (best, Origin, Heading) = (cost, origin, heading);
        }
    }
}
