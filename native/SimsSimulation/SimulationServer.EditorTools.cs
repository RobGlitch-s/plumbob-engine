using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// Ferramentas de edição extras (Plumbob Engine – versão em português):
//  - "lightingPreview": hora usada só para a iluminação enquanto o jogador está nos modos Comprar/Construir.
internal sealed partial class SimulationServer
{
    private int? lightingPreviewMinutes;

    // A hora de visualização só vale nos modos Comprar/Construir; no modo Viver volta a hora real.
    private int? EffectiveLightingPreview => editingView ? lightingPreviewMinutes : null;

    private void SyncLightingPreview()
    {
        var previous = SceneLighting.PreviewMinutes;
        SceneLighting.PreviewMinutes = EffectiveLightingPreview;
        if (previous != SceneLighting.PreviewMinutes)
        {
            // Os Gráficos Aprimorados recebem a hora pelo plugin; avisa o plugin para republicar.
            plugins?.RefreshPack("local.lighting");
        }
    }

    private object LightingPreview(JsonElement request)
    {
        int? minutes = null;
        if (request.TryGetProperty("minutes", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed))
            minutes = Math.Clamp(parsed, 0, 24 * 60 - 1);

        lightingPreviewMinutes = minutes;
        SyncLightingPreview();
        if (world is not null && lot is not null)
            Export();

        return new { minutes = lightingPreviewMinutes, active = EffectiveLightingPreview is not null };
    }
}
