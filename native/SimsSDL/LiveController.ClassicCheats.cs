namespace SimsSDL;

internal sealed partial class LiveController
{
    private readonly Dictionary<string, float> _unmutedVolumes = [];
    private short _grassIncrement = 32;
    private bool _mapEdit;
    private bool _autoLevel = true;

    private bool TryClientCheat(string[] tokens)
    {
        string cmd = tokens[0].ToLowerInvariant();
        void NoArgs()
        {
            if (tokens.Length != 1) throw new ArgumentException($"Usage: {cmd}");
        }
        bool Toggle() => (tokens.Length == 2 ? tokens[1].ToLowerInvariant() : "") switch
        {
            "on" => true, "off" => false, _ => throw new ArgumentException($"Usage: {cmd} on|off")
        };
        int Number(int min, int max)
        {
            if (tokens.Length != 2 || !int.TryParse(tokens[1], out int value) || value < min || value > max)
                throw new ArgumentException($"Usage: {cmd} <{min}-{max}>");
            return value;
        }
        switch (cmd)
        {
            case "xyzzy":
            case "plugh":
            case "porntipsguzzardo":
                NoArgs();
                PresentLocalFeedback(cmd, cmd == "porntipsguzzardo" ? "This isn't SimCity!" : "Nothing happens here.");
                return true;
            case "quit":
                NoArgs();
                ConfirmQuit();
                return true;
            case "move_lots":
                NoArgs();
                if (Ui.Neighborhood is not { } map || FamilyPlacement != null || _rezoneMode || _evictMode)
                    throw new ArgumentException("Open a neighborhood map first.");
                map.MoveLots(true);
                return true;
            case "show_zones":
                if (Ui.Neighborhood is not { } zones) throw new ArgumentException("Open a neighborhood map first.");
                zones.ShowZones = Toggle();
                return true;
            case "show_filter":
                if (Ui.Neighborhood == null || !Ui.Neighborhood.SetTravelFilter(Number(0, 7)))
                    throw new ArgumentException("That filter is unavailable on this map.");
                return true;
            case "house":
            case "lot":
            case "load":
            {
                int house = Number(0, 99);
                if (Ui.Neighborhood is { } neighborhood)
                {
                    if (house == 0 || !neighborhood.HasLot(house)) throw new ArgumentException("Choose a lot on this map.");
                    OpenNeighborhoodHouse(house, false);
                }
                else
                {
                    if (house != 0 && (!File.Exists(Path.Combine(NeighborhoodUserData, "Houses", $"House{house:D2}.iff")) ||
                        house is >= 20 and < 90 or >= 93))
                        throw new ArgumentException("Choose a residential lot or open a community lot from its map.");
                    void Open()
                    {
                        if (house == 0) ReturnToNeighborhood(saving: false);
                        else
                        {
                            LotSaveDisabled = false;
                            OpenNeighborhoodHouse(house, false);
                        }
                    }
                    if (LotSaveDisabled) Open();
                    else PresentLocalConfirmation(Strings.SaveHouseTitle(), Strings.SaveConfirmationMessage(),
                        Strings.YesButton(), Strings.NoButton(), Strings.CancelButton(), response: code =>
                        {
                            if (code == 0) SendSaveRequest(saved => { if (saved) Open(); });
                            if (code == 1) Open();
                        });
                }
                return true;
            }
        }
        if (!Ui.ShowsLot) return false;
        switch (cmd)
        {
            case "transform_me":
                NoArgs();
                PresentLocalInput("Transform Sim", "Enter adult, child, dog or cat. This resets the Sim’s outfit, job and current actions.", "", text =>
                {
                    var command = text.Trim().ToLowerInvariant() switch
                    {
                        "adult" => "person_me", "child" => "kid_me", "dog" => "dog_me", "cat" => "cat_me", _ => null
                    };
                    if (command == null) PresentLocalFeedback(Strings.SorryTitle(), "Choose adult, child, dog or cat.");
                    else
                    {
                        _pendingCheatQueue.Enqueue(command);
                        DispatchNextCheatCommand();
                    }
                });
                break;
            case "rotation":
                RotateCamera(Number(0, 3) - (_pendingCameraOrientation ?? (int)Renderer.CameraOrientation));
                break;
            case "set_level": SelectStory(Number(1, Renderer.StoryCount)); break;
            case "auto_level": _autoLevel = Toggle(); break;
            case "grid":
            case "draw_floorable": Renderer.BuildGridEnabled = Toggle(); break;
            case "shadows": Renderer.ShadowsEnabled = Toggle(); break;
            case "cam_mode":
                if (Toggle() != Ui.Camera.Visible) EnterCameraMode();
                break;
            case "save":
                NoArgs();
                if (LotSaveDisabled) throw new ArgumentException("Cannot save this lot.");
                SaveGame();
                break;
            case "music":
            case "sound":
            {
                bool on = Toggle();
                string[] groups = cmd == "music" ? ["MUSIC"] : ["FX", "VOX", "AMBIENCE"];
                foreach (var group in groups)
                {
                    float old = Ui.SoundOptions.Volumes[group];
                    if (on == (old > 0)) continue;
                    if (!on) _unmutedVolumes[group] = old;
                    float volume = on ? _unmutedVolumes.GetValueOrDefault(group, 0.8f) : 0;
                    Ui.SoundOptions.UpdateVolumes(new Dictionary<string, float> { [group] = volume });
                    SendAudioVolume(new(group, volume, old));
                }
                break;
            }
            case "sev":
            case "soundevent":
            case "sound_good":
            case "sound_bad":
                if (tokens.Length != 2) throw new ArgumentException($"Usage: {cmd} <event>");
                PlayUISound(tokens[1]);
                break;
            case "interests":
            {
                NoArgs();
                if (Ui.Gameplay.State?.Selected is not { Interests: { Count: >= 19 } scores } sim || sim.Gender >= 2)
                    throw new ArgumentException("Select a Sim first.");
                var lines = OriginalGameplayLayout.InterestIndices(sim.Career?.Age ?? 27)
                    .Select(i => $"{Strings.InterestTip(i, OriginalGameplayLayout.Interests[i])}  {scores[i]}");
                PresentLocalFeedback(sim.Name, string.Join("\n", lines));
                break;
            }
            case "edit_grass":
            case "water_tool":
                if (BuyBuildLocked) throw new ArgumentException("Build mode is unavailable.");
                if (cmd == "water_tool") NoArgs();
                else _grassIncrement = (short)Number(-255, 255);
                if (!Ui.BuildMode) ActivateBuildMode(requestPage: false);
                if (cmd == "water_tool") ChooseCatalogSample(new("Water", 0, Category: 14, Pattern: 65534, Kind: "water"));
                else
                {
                    Ui.Build.ChangeTerrainMode(TerrainBrushMode.Grass);
                    SelectStory(1, doorWindowTool: false);
                }
                break;
            default: return false;
        }
        return true;
    }
}
