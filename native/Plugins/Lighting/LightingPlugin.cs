using System.Text.Json;
using SimsNative.Plugins;

namespace Local.Lighting;

public sealed class LightingPlugin : ISimsPlugin
{
    private const string PanelId = "lighting-settings";

    private const string LightingKey = "enabled";
    private const string ShadowsKey = "shadows";
    private const string AoKey = "ao";
    private const string AtmosphereKey = "atmosphere";
    private const string CycleKey = "cycle";
    private const string ChoicePrefix = "optIn.";

    private IPluginContext _context = null!;
    private string? _publishedPanelSignature;
    private string? _publishedClientSignature;

    public void Initialize(IPluginContext context)
    {
        _context = context;
        PublishPanel();
    }

    public byte[] SaveState() => [];

    public void LoadState(int savedStateVersion, byte[] data)
    {
        _publishedPanelSignature = null;
        _publishedClientSignature = null;
    }

    public void OnWorldLoaded() => SyncState();

    public void OnTick(long update) => SyncState();

    private bool Flag(string key) =>
        (!_context.NeighborhoodValues.TryGetValue(ChoicePrefix + key, out var choice)
            && !_context.NeighborhoodValues.TryGetValue(key, out choice))
        || !string.Equals(choice, "off", StringComparison.OrdinalIgnoreCase);

    private void Toggle(string key) =>
        _context.NeighborhoodValues[ChoicePrefix + key] = Flag(key) ? "off" : "on";

    public void OnPanelAction(string panelId, string action)
    {
        if (panelId != PanelId) return;
        switch (action)
        {
            case "toggle-enabled": Toggle(LightingKey); break;
            case "toggle-shadows": Toggle(ShadowsKey); break;
            case "toggle-ao": Toggle(AoKey); break;
            case "toggle-atmosphere": Toggle(AtmosphereKey); break;
            case "toggle-cycle": Toggle(CycleKey); break;
            default: return;
        }

        _publishedPanelSignature = null;
        _publishedClientSignature = null;
        SyncState();
    }

    private void SyncState()
    {
        PublishPanel();
        PublishClientState();
    }

    private void PublishPanel()
    {
        var enabled = Flag(LightingKey);
        var shadows = Flag(ShadowsKey);
        var ao = Flag(AoKey);
        var cycle = Flag(CycleKey);
        var atmosphere = Flag(AtmosphereKey);
        var sig = $"{enabled}|{shadows}|{ao}|{cycle}|{atmosphere}";
        if (_publishedPanelSignature == sig) return;
        _publishedPanelSignature = sig;
        _context.SetPanelValue(PanelId, "enabled", enabled ? "on" : "off");
        _context.SetPanelValue(PanelId, "shadows", shadows ? "on" : "off");
        _context.SetPanelValue(PanelId, "ao", ao ? "on" : "off");
        _context.SetPanelValue(PanelId, AtmosphereKey, atmosphere ? "on" : "off");
        _context.SetPanelValue(PanelId, "cycle", cycle ? "on" : "off");
    }

    private void PublishClientState()
    {
        int house = 0;
        int minutes = 720;
        try
        {
            var sim = _context.Simulation;
            house = sim.House;
            minutes = sim.Hours * 60 + sim.Minutes;
        }
        catch
        {
        }

        bool enabled = Flag(LightingKey);
        bool shadows = Flag(ShadowsKey);
        bool ao = Flag(AoKey);
        bool cycle = Flag(CycleKey);
        var atmosphere = Flag(AtmosphereKey);
        string sig = $"{house}|{minutes}|{enabled}|{shadows}|{ao}|{cycle}|{atmosphere}";
        if (string.Equals(_publishedClientSignature, sig, StringComparison.Ordinal))
            return;
        _publishedClientSignature = sig;

        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            house,
            minutes,
            enabled,
            shadows,
            ao,
            cycle,
            atmosphere,
        });
        _context.PublishClientState(payload);
    }
}
