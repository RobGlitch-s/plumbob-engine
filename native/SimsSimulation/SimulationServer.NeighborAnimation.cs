using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// Open World: an open neighbor moves as smoothly as the open lot. With every frame of the open lot, each open
// neighbor sends a frame of its own (its people and objects as they are now), built against its last whole scene
// the way the open lot's frames are; the client puts them into the open lot's frame where the neighbor stands.
internal sealed partial class SimulationServer
{
    internal Action<short, SceneExporter.DirectAnimationFrame>? NeighborAnimationSink { get; set; }
    private int neighborAnimationErrors;

    private string NeighborViewKey() => $"{viewLevel}|{wallMode}|{cameraOrientation}|{roofsVisible}";

    // The open lot seen another way (a floor up or down, walls, camera, roofs), even paused: so are its neighbors.
    private void RefreshNeighborScenesForView()
    {
        if (neighborWorlds.Count == 0 || editingView) return;
        string view = NeighborViewKey();
        foreach (var neighbor in neighborWorlds.Values.ToList())
            if (neighbor.ExportedView is not null && neighbor.ExportedView != view)
                ExportNeighborScene(neighbor);
    }

    private void EmitNeighborAnimations(float subTickAlpha)
    {
        if (NeighborAnimationSink is not { } sink || registry is null || neighborWorlds.Count == 0 || editingView) return;
        string view = NeighborViewKey();
        foreach (var neighbor in neighborWorlds.Values.ToList())
        {
            try
            {
                // Seen another way now (another floor, walls, camera turn): a whole scene first.
                if (neighbor.ExportedView != view)
                {
                    ExportNeighborScene(neighbor);
                    continue;
                }
                SceneExporter.DirectAnimationFrame? frame;
                using (LotGrid.UseFileGrid())
                try
                {
                    SceneExporter.GroundFloorDepth = true;
                    int stories = Math.Clamp(SceneExporter.Stories(neighbor.Lot, neighbor.World), 1, LotGeometry.MaxSupportedStories);
                    int level = Math.Clamp(viewLevel, 1, stories);
                    frame = SceneExporter.AnimationDirect(neighbor.Lot, neighbor.World, registry, game,
                        Path.Combine(SceneDirectory, "neighbors"), neighbor.House, neighbor.ExportRevision, neighbor.Animation,
                        ++neighbor.AnimationSequence, neighbor.Ticks, viewLevel: level, wallMode: wallMode,
                        cameraOrientation: cameraOrientation, roofsVisible: roofsVisible, subTickAlpha: subTickAlpha,
                        allowPlumbbob: false, includeVoxelMap: false);
                }
                finally
                {
                    SceneExporter.GroundFloorDepth = false;
                }
                if (frame is not null)
                    sink(neighbor.House, frame);
            }
            catch (Exception ex)
            {
                if (neighborAnimationErrors++ % 100 == 0)
                    NeighborLog($"lot {neighbor.House}: frame not built: {ex.Message}");
            }
        }
    }
}
