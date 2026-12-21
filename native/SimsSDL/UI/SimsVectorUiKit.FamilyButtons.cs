namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    private static float PersonPlus(float x, float y) =>
        Math.Max(Math.Min(3.625f - Math.Abs(x - 72.375f), 16 - Math.Abs(y - 51.375f)),
            Math.Min(16 - Math.Abs(x - 72.25f), 3.5f - Math.Abs(y - 51.5f)));

    private static float PersonPencil(float x, float y)
    {
        float dx = x - 47.1f, dy = y - 48.02f;
        float along = .78087f * dx - .624695f * dy;
        float across = Math.Abs(.624695f * dx + .78087f * dy);
        float shaft = Math.Min(Math.Min(along - 9.2f, 53.8f - along),
            Math.Max(.62f - across, .54f - Math.Abs(across - 2.45f)));
        float end = along - 53.8f;
        float cap = .53f - Math.Abs(MathF.Sqrt(end * end + across * across) - 2.45f);
        float wood = Math.Min(Math.Min(along, 10.25f - along), .53f - Math.Abs(across - along * .245f));
        float point = Math.Min(3.7f - along, along * .245f - across);
        float collar = Math.Min(.65f - Math.Abs(along - 9.85f), 2.7f - across);
        return Math.Max(Math.Max(shaft, Math.Min(end, cap)), Math.Max(wood, Math.Max(point, collar)));
    }

    private static float PersonBin(float x, float y)
    {
        float dx = Math.Abs(x - 98.85f);
        float handle = Math.Min(2.6f - dx, 1 - Math.Abs(y - 43));
        float lid = Math.Min(47.75f - y, y - 44.15f - .018f * dx * dx);
        float rim = Math.Min(16.5f - dx, 1.25f - Math.Abs(y - 50.2f));
        float top = Math.Max(Math.Max(handle, lid), rim);
        if (y < 50 || y > 86 || dx > 15) return top;
        float v = (y - 51) / 34;
        float u = (x - 98.85f) / (1 - .2f * v);
        float ribs = Math.Max(.58f - Math.Abs(u + 13.45f), .55f - Math.Abs(u + 11.25f));
        ribs = Math.Max(ribs, 1.55f - Math.Abs(u + 8.55f));
        ribs = Math.Max(ribs, 2.06f - Math.Abs(u + 2.95f));
        ribs = Math.Max(ribs, 2.1f - Math.Abs(u - 3.05f));
        ribs = Math.Max(ribs, .96f - Math.Abs(u - 7.85f));
        ribs = Math.Max(ribs, .6f - Math.Abs(u - 11));
        ribs = Math.Max(ribs, .52f - Math.Abs(u - 13.7f));
        float wall = Math.Min(ribs, Math.Min(85 - y, y - 53.2f - .093f * u));
        float baseRim = Math.Min(10.85f - dx, .48f - Math.Abs(y - 84.55f));
        return Math.Max(top, Math.Max(wall, baseRim));
    }

    private static float FamilyReflection(string shape, SelectorFace face, float x, float y)
    {
        if (shape == "addPerson")
        {
            float u = x - 9.18f, v = y - 6.42f;
            float radius = Vector2.Distance(new(x, y), new(face.Arc.X, face.Arc.Y));
            float arc = 40 * Bell((radius - face.Arc.Z + 4.12f) / .62f) * SmoothStep(18, 27, x) * Bell((x - 24) / 19);
            return 250 * Bell(u / 1.25f) * Bell((v + .47f * u) / .91f)
                + 72 * Bell((v + .6f) / .6f) * SmoothStep(-2, 1, u) * (1 - SmoothStep(17, 25, x)) + arc;
        }
        float sx = shape == "editPerson" ? 7.21f : 7.88f;
        float sy = shape == "editPerson" ? 6.2f : 6.83f;
        float line = 88 * Bell((y - 6.28f) / .59f) * SmoothStep(4, 9, x) * SmoothStep(7, 16, face.Width - x);
        return line + 202 * Bell((x - sx) / 1.24f) * Bell((y - sy + .32f * (x - sx)) / .89f);
    }
}
