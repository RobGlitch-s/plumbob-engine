using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using SimsEngine.Content;
using SimsEngine.Formats;

namespace SimsSimulation;

internal static partial class SceneExporter
{
    private static readonly ConditionalWeakTable<IffFile, ConcurrentDictionary<long, Lazy<MaterialFinish.Palette>>> FinishPalettes = new();

    internal static Lazy<MaterialFinish.Palette> FinishPalette(ObjectEntry entry)
    {
        var file = entry.File;
        var definition = entry.Definition;
        int master = definition[ObjdField.MasterId];
        long key = master == 0 ? entry.Guid : -master;
        var cache = FinishPalettes.GetOrCreateValue(file);
        if (cache.TryGetValue(key, out var existing)) return existing;
        return cache.GetOrAdd(key, new Lazy<MaterialFinish.Palette>(() =>
        {
            uint guid = definition.Guid;
            var groups = new SortedSet<ushort>();
            if (master == 0) groups.Add(definition[ObjdField.BaseGraphic]);
            else
            {
                foreach (var chunk in file.OfType(ResourceType.Objd))
                {
                    Objd part;
                    try { part = Objd.Read(file, chunk); }
                    catch (ResourceFormatException) { continue; }
                    if (part[ObjdField.MasterId] != master) continue;
                    if (part[ObjdField.SubIndex] == ushort.MaxValue) guid = part.Guid;
                    else groups.Add(part[ObjdField.BaseGraphic]);
                }
            }
            return MaterialFinish.Palette.Known(guid) ?? MaterialFinish.Palette.Learn(ReferenceFrames(file, groups), guid);
        }));
    }

    private static IEnumerable<byte[]> ReferenceFrames(IffFile file, IEnumerable<ushort> groups)
    {
        var seen = new HashSet<(int, int)>();
        foreach (var id in groups)
        {
            if (file.Find(ResourceType.Dgrp, id) is not { } chunk) continue;
            DrawGroup group;
            try { group = CachedGroup(file, chunk); }
            catch (ResourceFormatException) { continue; }
            int zoom = group.Images.Select(i => i.Zoom).DefaultIfEmpty().Max();
            foreach (var image in group.Images.Where(i => i.Zoom == zoom))
                foreach (var sprite in image.Sprites)
                {
                    if (!seen.Add((sprite.SpriteId, sprite.Frame))) continue;
                    byte[]? pixels;
                    try
                    {
                        var (frame, legacy, w, h, palette) = ReadDgrpPart(file, sprite, 0, null);
                        if (frame is null && legacy is null) continue;
                        pixels = GetPartRgbaBytes(file, sprite, frame, legacy, w, h, palette);
                    }
                    catch (ResourceFormatException) { continue; }
                    if (pixels is not null) yield return pixels;
                    if (seen.Count >= 64) yield break;
                }
        }
    }
}
