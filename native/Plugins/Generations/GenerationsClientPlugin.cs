using System.Text.Json;
using SimsNative.Plugins;

namespace Local.Generations;

public sealed class GenerationsClientPlugin : ISimsClientPlugin
{
    private const string WidgetId = "age-indicator";
    private const int Levels = 5;
    private const int IconLogicalSize = 10;
    private const int IconPixels = 40;
    private const int Supersample = 4;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static readonly byte[][] Icons = Enumerable.Range(0, Levels).Select(RenderHourglass).ToArray();

    private bool imagesRegistered;
    private int level;
    private bool birthday;
    private string? tooltip;
    private string? pendingBanner;
    private int lastGrownUp, lastNeglect;

    private IClientPluginContext context = null!;

    public void Initialize(IClientPluginContext context) => this.context = context;

    public PluginCreationAgeButton GetCreationAgeButton(int languageCode)
    {
        using var configuration = JsonDocument.Parse(context.ReadPluginData("generations.json"));
        var text = configuration.RootElement.GetProperty("text");
        var label = (text.TryGetProperty(languageCode.ToString(System.Globalization.CultureInfo.InvariantCulture), out var words)
            ? words : text.GetProperty("1")).GetProperty("elder").GetString()!;
        return new(GenerationsPlugin.ElderAge, label, ElderButton.Glyph) { ToddlerLabel = GenerationsPlugin.YouthWords.For(languageCode).Toddler };
    }

    public IPluginVoiceEffect? CreateVoiceEffect(string name) => name == ElderVoice.Name ? new ElderVoice() : null;

    public bool OnHudClick(string widgetId)
    {
        if (widgetId != WidgetId || tooltip is null) return false;
        context.SendServerCommand("show-tree");
        return true;
    }

    public void OnServerState(ReadOnlySpan<byte> data)
    {
        ClientState? state;
        try { state = JsonSerializer.Deserialize<ClientState>(data, Json); }
        catch (JsonException) { return; }
        if (state?.GrownUp is { } grownUp && grownUp.Sequence > lastGrownUp)
        {
            lastGrownUp = grownUp.Sequence;
            pendingBanner = grownUp.Text;
        }
        if (state is { Neglect: var neglect } && neglect > lastNeglect)
        {
            lastNeglect = neglect;
            context.SendServerCommand(GenerationsPlugin.NeglectPanel);
        }
        var sim = state?.Sims?.FirstOrDefault(candidate => candidate.ObjectId == state.SelectedSimId);
        if (sim is null || state?.Tooltip is null)
        {
            tooltip = null;
            return;
        }
        var length = Math.Max(1, sim.StageEnd - sim.StageStart);
        var lived = Math.Clamp(sim.Days - sim.StageStart, 0, length);
        level = Math.Min(Levels - 1, lived * (Levels - 1) / length);
        birthday = sim.Birthday;
        tooltip = state.Tooltip;
    }

    public void BuildHud(IPluginUiContext ui)
    {
        if (!imagesRegistered)
        {
            for (var index = 0; index < Levels; index++)
                ui.RegisterImage($"age-{index}", IconPixels, IconPixels, Icons[index], IconLogicalSize, IconLogicalSize);
            ui.RegisterImage("birthday", 12, 12, RenderCake(), IconLogicalSize, IconLogicalSize);
            imagesRegistered = true;
        }
        if (pendingBanner is { } banner && ui.InLiveMode)
        {
            ui.ShowToastBanner(banner);
            pendingBanner = null;
        }
        if (tooltip is null || !ui.InLiveMode || ui.ControlPanelMinimized) return;
        ui.DrawWidget(WidgetId, birthday ? "birthday" : $"age-{level}", PluginHudAnchor.ControlPanel,
            new PluginUiRect(86, 88, IconLogicalSize, IconLogicalSize), tooltip);
    }

    private static byte[] RenderCake()
    {
        const string pixels =
            "·····y······" +
            "··y··Y···y··" +
            "··Y··w···Y··" +
            "··w··p···w··" +
            "··pwwwwwwp··" +
            "·wwwwwwwwww·" +
            "·wwppwwppww·" +
            "·pwppppppwp·" +
            "·yyyyyyyyyy·" +
            "·pppppppppp·" +
            "wwwwwwwwwwww" +
            "··bbbbbbbb··";
        byte[] palette = [0,0,0,0, 255,173,39,255, 255,248,97,255, 255,252,239,255, 255,90,140,255, 109,192,255,255];
        var rgba = new byte[pixels.Length * 4];
        for (var i = 0; i < pixels.Length; i++)
            Array.Copy(palette, "·yYwpb".IndexOf(pixels[i]) * 4, rgba, i * 4, 4);
        return rgba;
    }

    private static byte[] RenderHourglass(int level)
    {
        const float neck = 0.1f, slope = 0.7f, wall = 0.17f, bulb = 0.76f, capInner = 0.76f, capOuter = 0.96f, capHalf = 0.8f;
        var fallen = level / (float)(Levels - 1);
        var size = IconPixels * Supersample;
        var rgba = new byte[IconPixels * IconPixels * 4];
        for (var py = 0; py < IconPixels; py++)
        for (var px = 0; px < IconPixels; px++)
        {
            var covered = 0;
            for (var sy = 0; sy < Supersample; sy++)
            for (var sx = 0; sx < Supersample; sx++)
            {
                var u = (px * Supersample + sx + 0.5f) / size * 2f - 1f;
                var v = (py * Supersample + sy + 0.5f) / size * 2f - 1f;
                var au = MathF.Abs(u);
                var av = MathF.Abs(v);
                var half = neck + av * slope;
                var cap = av >= capInner && av <= capOuter && au <= capHalf;
                var glass = av < capInner && au <= half && au >= half - wall;
                var inside = av < bulb && au < half - wall;
                var sand = inside && (v < 0 ? v > -bulb * (1f - fallen) : v > bulb * (1f - fallen));
                if (cap || glass || sand) covered++;
            }
            if (covered == 0) continue;
            var offset = (py * IconPixels + px) * 4;
            rgba[offset] = 0x29;
            rgba[offset + 1] = 0xE6;
            rgba[offset + 2] = 0x5E;
            rgba[offset + 3] = (byte)(covered * 255 / (Supersample * Supersample));
        }
        return rgba;
    }
}
