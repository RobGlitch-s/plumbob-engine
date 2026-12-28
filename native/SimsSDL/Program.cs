using System.Globalization;
using System.Numerics;

namespace SimsSDL;

internal sealed class Options
{
    public string? Scene { get; set; }
    public string? Png { get; set; }
    public string? RecordManifest { get; set; }
    public string? Video { get; set; }
    public int Fps { get; set; } = 30;
    public int Width { get; set; } = 1160;
    public int Height { get; set; } = 820;
    public LotZoom Zoom { get; set; } = LotZoom.Medium;

    public float? Scale { get; set; }

    public bool Lighting { get; set; } = true;

    public bool Ambient { get; set; } = true;

    public bool Audio { get; set; } = true;
    public int? House { get; set; }
    public string? Game { get; set; }
    public bool ChooseGame { get; set; }
    public string? Workspace { get; set; }
    public string? DataRoot { get; set; }
    public string Profile { get; set; } = "player";
    public string? Language { get; set; }
    public bool ExplicitProfile { get; set; }
    public int Neighborhood { get; set; } = 1;
    public bool ExplicitNeighborhood { get; set; }

    public int? Speed { get; set; } = 1;

    public bool AnswerDialogs { get; set; }

    public string? Packs { get; set; }

    public PackTool.Command? PackCommand { get; set; }

    public string? Script { get; set; }

    public string? LogFile { get; set; }

    public string? GpuDriver { get; set; }

    public bool? EdgeScroll { get; set; }
    public bool? AutoCenter { get; set; }
    public bool? ShaderHotReload { get; set; }
    public bool MuteCapture { get; set; }

    public bool UiStudio { get; set; }
    public bool HelpRequested { get; set; }

    public Options()
    {
    }

    public Options(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        (string Name, bool Reserve)? guidName = null;
        string? packId = null;
        string? buildPackDir = null;
        string? packSourceDir = null;
        int index = 0;

        string ReadValue(string name)
        {
            if (index >= args.Length)
            {
                throw new ContentError($"{name} needs a value");
            }

            return args[index++];
        }

        while (index < args.Length)
        {
            string argument = args[index++];
            switch (argument)
            {
                case "--ui-studio":
                    UiStudio = true;
                    break;
                case "--scene":
                    Scene = Path.GetFullPath(ReadValue(argument));
                    break;
                case "--png":
                    Png = Path.GetFullPath(ReadValue(argument));
                    break;
                case "--record-manifest":
                    RecordManifest = Path.GetFullPath(ReadValue(argument));
                    break;
                case "--video":
                    Video = Path.GetFullPath(ReadValue(argument));
                    break;
                case "--fps":
                    if (int.TryParse(ReadValue(argument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int fps) && fps is >= 1 and <= 120)
                    {
                        Fps = fps;
                    }
                    break;
                case "--width":
                    if (int.TryParse(ReadValue(argument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int width))
                    {
                        Width = width;
                    }
                    break;
                case "--height":
                    if (int.TryParse(ReadValue(argument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int height))
                    {
                        Height = height;
                    }
                    break;
                case "--scale":
                    Scale = float.TryParse(ReadValue(argument), NumberStyles.Float, CultureInfo.InvariantCulture, out float scale)
                        ? scale
                        : null;
                    break;
                case "--no-lighting":
                    Lighting = false;
                    break;
                case "--no-ambient":
                    Ambient = false;
                    break;
                case "--no-audio":
                    Audio = false;
                    break;
                case "--language":
                    Language = ReadValue(argument);
                    if (SimsSDL.Core.InstalledGameLanguage.FromSetting(Language) is null)
                    {
                        throw new ContentError($"--language precisa ser um código de 1 a 20 ou um nome como pt-BR (recebido: {Language})");
                    }
                    break;
                case "--house":
                    House = int.TryParse(ReadValue(argument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int house)
                        ? house
                        : null;
                    break;
                case "--game":
                    Game = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ReadValue(argument)));
                    break;
                case "--choose-game":
                    ChooseGame = true;
                    break;
                case "--workspace":
                    Workspace = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ReadValue(argument)));
                    break;
                case "--data-root":
                    DataRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ReadValue(argument)));
                    break;
                case "--profile":
                    Profile = ReadValue(argument);
                    ExplicitProfile = true;
                    break;
                case "--neighborhood":
                    if (int.TryParse(ReadValue(argument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int neighborhood))
                    {
                        Neighborhood = neighborhood;
                        ExplicitNeighborhood = true;
                    }
                    break;
                case "--speed":
                    Speed = int.TryParse(ReadValue(argument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int speed)
                        ? speed
                        : null;
                    break;
                case "--answer-dialogs":
                    AnswerDialogs = true;
                    break;
                case "--script":
                    Script = Path.GetFullPath(ReadValue(argument));
                    break;
                case "--log":
                    LogFile = Path.GetFullPath(ReadValue(argument));
                    break;
                case "--gpu-driver":
                    GpuDriver = ReadValue(argument);
                    break;
                case "--packs":
                    Packs = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ReadValue(argument)));
                    break;
                case "--pack-report":
                    PackCommand = new PackTool.Command.Report();
                    break;
                case "--validate-packs":
                    PackCommand = new PackTool.Command.Validate();
                    break;
                case "--list-plugins":
                    PackCommand = new PackTool.Command.ListPlugins();
                    break;
                case "--mount":
                    PackCommand = new PackTool.Command.Mount(ReadValue(argument));
                    break;
                case "--trust-plugin":
                    PackCommand = new PackTool.Command.TrustPlugin(ReadValue(argument));
                    break;
                case "--revoke-plugin":
                    PackCommand = new PackTool.Command.RevokePlugin(ReadValue(argument));
                    break;
                case "--seal-pack":
                    PackCommand = new PackTool.Command.Seal(ReadValue(argument));
                    break;
                case "--build-pack":
                    buildPackDir = ReadValue(argument);
                    break;
                case "--pack-source":
                    packSourceDir = ReadValue(argument);
                    break;
                case "--allocate-object-guid":
                    guidName = (ReadValue(argument), false);
                    break;
                case "--reserve-object-guid":
                    guidName = (ReadValue(argument), true);
                    break;
                case "--pack-id":
                    packId = ReadValue(argument);
                    break;
                case "--zoom":
                    Zoom = ReadValue(argument) switch
                    {
                        "farthest" => LotZoom.Farthest,
                        "far" => LotZoom.Far,
                        "medium" => LotZoom.Medium,
                        "closer" or "3x" => LotZoom.Closer,
                        "closest" or "4x" => LotZoom.Closest,
                        _ => LotZoom.Near,
                    };
                    break;
                case "--edgescroll":
                    EdgeScroll = true;
                    break;
                case "--no-edgescroll":
                    EdgeScroll = false;
                    break;
                case "-edgescroll":
                    EdgeScroll = !string.Equals(ReadValue(argument), "off", StringComparison.OrdinalIgnoreCase);
                    break;
                case "--autocenter":
                    AutoCenter = true;
                    break;
                case "--no-autocenter":
                    AutoCenter = false;
                    break;
                case "-autocenter":
                    AutoCenter = !string.Equals(ReadValue(argument), "off", StringComparison.OrdinalIgnoreCase);
                    break;
                case "--live":
                    break;
                case "--hot-reload-shaders":
                    ShaderHotReload = true;
                    break;
                case "--no-hot-reload-shaders":
                    ShaderHotReload = false;
                    break;
                case "--mute-capture":
                    MuteCapture = true;
                    break;
                case "--help":
                case "-h":
                    HelpRequested = true;
                    break;
                case var arg when arg.StartsWith("-psn_", StringComparison.Ordinal):
                    break;
                default:
                    throw new ContentError($"Unknown argument {argument}");
            }
        }

        if (HelpRequested)
        {
            return;
        }

        if (buildPackDir is not null)
        {
            PackCommand = new PackTool.Command.Build(buildPackDir, packSourceDir);
        }

        if (guidName is { } guidRequest)
        {
            if (packId is null)
            {
                throw new ContentError("Object allocation requires --pack-id");
            }

            PackCommand = guidRequest.Reserve
                ? new PackTool.Command.ReserveObjectGuid(packId, guidRequest.Name)
                : new PackTool.Command.AllocateObjectGuid(packId, guidRequest.Name);
        }
    }
}

internal sealed class RenderTargets : IDisposable
{
    public GPUTexture Color { get; }
    public GPUTexture Depth { get; }
    public GPUTexture? MsaaColor { get; }
    public GPUTexture? MsaaDepth { get; }

    public RenderTargets(GPUContext gpu, int width, int height)
    {
        Color = gpu.MakeTexture(
            width,
            height,
            GPUContext.ColorFormat,
            SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        try
        {
            Depth = gpu.MakeTexture(
                width,
                height,
                GPUContext.DepthFormat,
                SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
            if (gpu.PreferredSampleCount > SDL_GPU_SAMPLECOUNT_1)
            {
                MsaaColor = gpu.MakeTexture(
                    width,
                    height,
                    GPUContext.ColorFormat,
                    SDL_GPU_TEXTUREUSAGE_COLOR_TARGET,
                    sampleCount: gpu.PreferredSampleCount);
                MsaaDepth = gpu.MakeTexture(
                    width,
                    height,
                    GPUContext.DepthFormat,
                    SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET,
                    sampleCount: gpu.PreferredSampleCount);
            }
        }
        catch
        {
            MsaaDepth?.Dispose();
            MsaaColor?.Dispose();
            Color.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        MsaaDepth?.Dispose();
        MsaaColor?.Dispose();
        Color.Dispose();
        Depth.Dispose();
    }
}

internal static unsafe partial class Program
{
    [LibraryImport("SDL3")]
    private static partial void SDL_PumpEvents();

    [LibraryImport("SDL3")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool SDL_SetWindowIcon(nint window, SDL_Surface* icon);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(uint dwProcessId);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(nint hWnd, string text, string caption, uint type);

    private static nint _defaultSdlLogFunction;
    private static volatile bool _interactiveCrashDialogEnabled;
    private static int _crashDialogShown;
    private static int _exceptionHandlersInstalled;

    private readonly record struct StartupPreScan(
        bool HelpRequested,
        bool HasPackCommand,
        bool IsAutomated,
        string? Workspace,
        string? DataRoot,
        string? LogFile);

    private sealed class FolderPickerResult
    {
        private readonly object _lock = new();
        private bool _done;
        private string? _path;

        public void Complete(string? selectedPath)
        {
            lock (_lock)
            {
                _path = selectedPath;
                _done = true;
            }
        }

        public (bool Done, string? Path) Snapshot()
        {
            lock (_lock)
            {
                return (_done, _path);
            }
        }
    }

    private const string UsageText = """
        SimsSDL: the cross-platform front end on SDL3 and SDL_GPU. It plays the game through the simulation host from the
        original neighborhood screen, opens one lot directly with --house, or shows an exported lot scene.

            SimsSDL --scene <dir/scene.json> [--png out.png] [--width 1280] [--height 960] [--zoom far|medium|near|closer|closest]
                    [--scale 2] [--no-lighting] [--no-ambient]
            SimsSDL [--house <1-100>] [--game <game dir> | --choose-game] [--workspace <repo>] [--data-root <dir>] [--profile player]
                    [--neighborhood 1] [--speed 0|1|3|10] [--answer-dialogs] [--no-audio] [--packs <dir>] [--script <file>]
                    [--log <file>] [--gpu-driver <direct3d12|vulkan|direct3d11|metal>] [--hot-reload-shaders | --no-hot-reload-shaders]
                    [--language <1-20|pt-BR|en>]
            SimsSDL --ui-studio [--game <game dir>]
            SimsSDL [--packs <dir>] --pack-report | --validate-packs | --list-plugins | --trust-plugin <pack> | --revoke-plugin <pack>
                    | --allocate-object-guid <name> --pack-id <pack> | --reserve-object-guid <name> --pack-id <pack> | --mount <dir>

        With --png it renders one frame offscreen and writes it out; otherwise it opens a window where the mouse wheel
        zooms, the arrow keys or a right drag pan, and a left click prints the object and wall under the cursor. A live lot
        plays with the original control panel, pie menus, dialogs and buy and build tools and the macOS client's keys
        (P pause, space next Sim, 1-3 speeds, W walls, B buy, F build, R rotate, [ ] camera, S save, E eyedropper, L view lighting);
        --answer-dialogs answers each game dialog with its first choice. --script drives the window from a file of clicks, keys
        and screenshots (`InputScript`) and exits with status 2 when a step fails.
        """;

    public static int Main(string[] args)
    {
        if (OperatingSystem.IsWindows() && args.Length > 0)
        {
            _ = AttachConsole(unchecked((uint)-1));
        }

        if (OperatingSystem.IsWindows() && args is ["--compile-dxbc", var input, var output])
            return DxbcCompiler.CompileDirectory(input, output);

        MainThreadDispatcher.InitializeMainThread();

        StartupPreScan preScan = PreScanStartupFlags(args);
        bool enableFileLog = !preScan.HelpRequested && (!preScan.HasPackCommand || preScan.LogFile is not null);
        _interactiveCrashDialogEnabled = !preScan.HelpRequested
            && !preScan.IsAutomated
            && !string.Equals(Environment.GetEnvironmentVariable("SIMS_NO_CRASH_DIALOG"), "1", StringComparison.Ordinal);

        if (enableFileLog)
        {
            string earlyWorkspace = preScan.Workspace ?? DefaultWorkspace();
            string earlyDataRoot = preScan.DataRoot ?? InstallLocator.DefaultDataRoot(earlyWorkspace);
            AppLog.Initialize(
                earlyDataRoot,
                preScan.LogFile,
                attachConsoleError: true,
                enableWatchdog: !preScan.IsAutomated);
            AppLog.WriteStartupHeader(earlyWorkspace, earlyDataRoot, args);
            InstallProcessExceptionHandlers();
        }

        bool sdlLogHooked = false;
        try
        {
            var options = new Options(args);
            if (options.HelpRequested)
            {
                Console.WriteLine(UsageText);
                return 0;
            }

            _interactiveCrashDialogEnabled = options.Script is null
                && options.Png is null
                && options.RecordManifest is null
                && options.PackCommand is null
                && !string.Equals(Environment.GetEnvironmentVariable("SIMS_NO_CRASH_DIALOG"), "1", StringComparison.Ordinal);

            string workspace = options.Workspace ?? DefaultWorkspace();
            string dataRoot = options.DataRoot ?? InstallLocator.DefaultDataRoot(workspace);
            options.Workspace = workspace;
            options.DataRoot = dataRoot;

            // Idioma: --language tem prioridade; senão, o arquivo language.txt na pasta de dados do Plumbob Engine.
            SimsSDL.Core.InstalledGameLanguage.Override =
                SimsSDL.Core.InstalledGameLanguage.FromSetting(options.Language)
                ?? SimsSDL.Core.InstalledGameLanguage.FromSettingFile(Path.Combine(dataRoot, "language.txt"));

            if (options.UiStudio)
            {
                _interactiveCrashDialogEnabled = false;
                string game = InstallLocator.ResolveGameDirectory(options.Game, workspace, dataRoot)
                    ?? Path.Combine(workspace, "runtime", "game");
                return UiStudio.Run(new GameContent(game));
            }

            if (options.PackCommand is { } command)
            {
                string packGame = InstallLocator.ResolveGameDirectory(options.Game, workspace, dataRoot)
                    ?? Path.Combine(workspace, "runtime", "game");
                if (command is PackTool.Command.Validate)
                {
                    (byte[] report, bool valid) = PackTool.Validate(packGame, options.Packs);
                    WriteStdoutLine(report);
                    return valid ? 0 : 1;
                }
                if (command is PackTool.Command.Seal(var sealDir))
                {
                    WriteStdoutLine(PackTool.SealPack(sealDir));
                    return 0;
                }
                if (command is PackTool.Command.Build(var buildDir, var srcDir))
                {
                    WriteStdoutLine(PackTool.BuildPack(buildDir, srcDir, packGame));
                    return 0;
                }

                GameContent content = PackTool.LoadContent(packGame, options.Packs);
                WriteStdoutLine(PackTool.Run(command, content, dataRoot));
                return 0;
            }

            string sweepRoot = dataRoot;
            _ = Task.Run(() =>
            {
                foreach (string session in SessionSweeper.Sweep(sweepRoot))
                {
                    Log($"reclaimed stale session {Path.GetFileName(Path.TrimEndingDirectorySeparator(session))}");
                }
            });

            sdlLogHooked = TryInstallSdlLogHook();
            AppLog.SetStage("Initializing SDL video subsystem");
            if (!SDL_Init(SDL_INIT_VIDEO))
            {
                throw new SDLError("SDL_Init");
            }
            LogSdlVideoDiagnostics();

            try
            {
                bool needsGameInstall = options.House is not null || (options.Scene is null && options.Png is null && options.RecordManifest is null);
                if (needsGameInstall && options.Game is null)
                {
                    AppLog.SetStage("Locating The Sims 1 installation");
                    SDL_PumpEvents();
                    bool holdAltToPick = options.Script is null
                        && !options.AnswerDialogs
                        && (SDL_GetModState() & SDL_KMOD_ALT) != 0;
                    bool forcePicker = options.ChooseGame || holdAltToPick;
                    if (!forcePicker && InstallLocator.ResolveGameDirectory(explicitPath: null, workspace: workspace, dataRoot: dataRoot) is { } discovered)
                    {
                        AppLog.Info($"Resolved game directory automatically: {discovered}");
                        options.Game = discovered;
                    }
                    else if (options.Script is not null)
                    {
                        throw new ContentError("The Sims 1 game folder could not be found. Pass --game <path>.");
                    }
                    else
                    {
                        AppLog.Info(forcePicker
                            ? $"Explicit game folder picker requested (chooseGameFlag={options.ChooseGame}, altHeld={holdAltToPick})."
                            : "No saved or auto-detected game folder; prompting user to select game folder.");
                        if (ChooseGameDirectoryWithDialog(dataRoot) is not { } picked)
                        {
                            AppLog.Info("Game folder picker cancelled; exiting.");
                            return 0;
                        }

                        options.Game = picked;
                    }
                }
                else if (needsGameInstall && options.Game is { } explicitGame)
                {
                    AppLog.Info($"Using explicit --game directory: {explicitGame}");
                }

                if (needsGameInstall)
                {
                    AppLog.WriteGameDirectorySummary(options.Game);
                }

                AppLog.WriteShaderDirectorySummary(GPUContext.ResolvedShaderDirectory);
                AppLog.SetStage("Creating SDL GPU device");
                using var gpu = new GPUContext(options.GpuDriver, dataRoot);
                AppLog.Info(FormattableString.Invariant(
                    $"SDL GPU device initialized (driver: {gpu.DriverName}, shaderFormats: 0x{SDL_GetGPUShaderFormats(gpu.Device):X}, preferredMsaa: {gpu.PreferredSampleCount})"));

                gpu.LogAdapter();
                AppLog.SetStage("Creating LotRenderer");
                using var renderer = new LotRenderer(gpu)
                {
                    UIScale = options.Scale ?? 2f,
                    Zoom = options.Zoom,
                    LightingEnabled = options.Lighting,
                    AmbientEnabled = options.Ambient,
                };
                AppLog.Info("LotRenderer initialized.");

                ApplyEnvironmentTuning(renderer, options);

                if (options.Scene is { } scene)
                {
                    AppLog.SetStage($"Loading scene: {scene}");
                    renderer.LoadScene(scene);
                }

                if (options.RecordManifest is { } recordManifestPath)
                {
                    string videoPath = options.Video ?? throw new ContentError("--record-manifest requires --video <output.mp4>.");
                    RenderVideoFromManifest(options, renderer, recordManifestPath, videoPath);
                }
                else if (options.House is not null || (options.Scene is null && options.Png is null))
                {
                    SDLAudioPlayer.LockstepCaptureEnabled = options.MuteCapture;
                    AppLog.SetStage($"Initializing LiveController (house={options.House?.ToString(CultureInfo.InvariantCulture) ?? "neighborhood"}, audio={options.Audio}, profile={options.Profile}, neighborhood={options.Neighborhood})");
                    var live = new LiveController(options, options.House, renderer);
                    AppLog.Info("LiveController constructed; entering window loop.");
                    bool stopped = false;
                    try
                    {
                        live.LoadPlayOptions();
                        InputScript? script = options.Script is { } scriptPath ? new InputScript(scriptPath) : null;
                        if (script is not null)
                        {
                            live.ScriptUISounds = [];
                            live.SuppressEdgeScrollForScript = true;
                        }

                        RunWindow(options, renderer, live, script);
                        if (script?.Failed is { } failed)
                        {
                            live.Stop();
                            stopped = true;
                            Log($"script failed: {failed}");
                            return 2;
                        }
                    }
                    finally
                    {
                        if (!stopped)
                        {
                            live.Stop();
                        }
                    }
                }
                else if (options.Png is { } pngPath)
                {
                    RenderPNG(options, renderer, pngPath);
                }
                else
                {
                    RunWindow(options, renderer);
                }

                AppLog.Info("SimsSDL exiting normally (code 0).");
                return 0;
            }
            finally
            {
                if (sdlLogHooked)
                {
                    RestoreSdlLogHook();
                    sdlLogHooked = false;
                }

                SDL_Quit();
            }
        }
        catch (Exception ex)
        {
            if (sdlLogHooked)
            {
                RestoreSdlLogHook();
            }

            AppLog.Fatal("Unhandled startup/runtime exception", ex);
            Log(ex.Message);
            if (AppLog.CurrentLogPath is { Length: > 0 } logFile)
            {
                Log($"log written to {logFile}");
            }

            ShowFatalCrashDialogIfInteractive(ex);
            return 1;
        }
        finally
        {
            AppLog.Shutdown();
        }
    }

    private sealed record RecordFrameSpec(string? Scene, string? Environment, Dictionary<string, string>? PluginStates, float TimeSeconds);
    private sealed record RecordManifestSpec(int? Width, int? Height, int? Fps, string? GameDir, string? PacksDir, string? DataRoot, List<RecordFrameSpec>? Frames);

    private static string ResolveFfmpegPath()
    {
        foreach (string candidate in new[] { "/opt/homebrew/bin/ffmpeg", "/usr/local/bin/ffmpeg", "/usr/bin/ffmpeg" })
        {
            if (File.Exists(candidate)) return candidate;
        }
        return "ffmpeg";
    }

    private static void RenderVideoFromManifest(Options options, LotRenderer renderer, string manifestPath, string videoPath)
    {
        var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        RecordManifestSpec manifest = JsonSerializer.Deserialize<RecordManifestSpec>(File.ReadAllBytes(manifestPath), jsonOpts)
            ?? throw new ContentError($"Invalid record manifest: {manifestPath}");
        List<RecordFrameSpec> frames = manifest.Frames ?? [];
        if (frames.Count == 0)
        {
            throw new ContentError($"Record manifest has no frames: {manifestPath}");
        }

        int width = manifest.Width is > 0 ? manifest.Width.Value : options.Width;
        int height = manifest.Height is > 0 ? manifest.Height.Value : options.Height;
        int fps = manifest.Fps is > 0 ? manifest.Fps.Value : options.Fps;

        string? parentDir = Path.GetDirectoryName(videoPath);
        if (!string.IsNullOrEmpty(parentDir))
        {
            Directory.CreateDirectory(parentDir);
        }

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = ResolveFfmpegPath(),
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
        };
        psi.ArgumentList.Add("-y");
        psi.ArgumentList.Add("-f");
        psi.ArgumentList.Add("rawvideo");
        psi.ArgumentList.Add("-pix_fmt");
        psi.ArgumentList.Add("rgba");
        psi.ArgumentList.Add("-s");
        psi.ArgumentList.Add($"{width}x{height}");
        psi.ArgumentList.Add("-r");
        psi.ArgumentList.Add(fps.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("-i");
        psi.ArgumentList.Add("-");
        psi.ArgumentList.Add("-c:v");
        psi.ArgumentList.Add("libx264");
        psi.ArgumentList.Add("-crf");
        psi.ArgumentList.Add("17");
        psi.ArgumentList.Add("-preset");
        psi.ArgumentList.Add("medium");
        psi.ArgumentList.Add("-pix_fmt");
        psi.ArgumentList.Add("yuv420p");
        psi.ArgumentList.Add(videoPath);

        using System.Diagnostics.Process ffmpeg = System.Diagnostics.Process.Start(psi)
            ?? throw new ContentError("Could not start ffmpeg.");
        Task<string> stderrTask = ffmpeg.StandardError.ReadToEndAsync();

        ClientPluginHost? clientPlugins = null;
        if (!string.IsNullOrEmpty(manifest.GameDir) && !string.IsNullOrEmpty(manifest.PacksDir))
        {
            string dataRoot = !string.IsNullOrEmpty(manifest.DataRoot) ? manifest.DataRoot : Path.GetDirectoryName(manifestPath) ?? ".";
            List<string> packDirs = Directory.GetDirectories(manifest.PacksDir)
                .Where(static d => File.Exists(Path.Combine(d, "pack.json")))
                .OrderBy(static d => d, StringComparer.Ordinal)
                .ToList();
            GameContent content = new GameContent(manifest.GameDir, packDirs, preserveOrderAndAllowOverrides: true);
            clientPlugins = new ClientPluginHost(content, dataRoot, static (_, _, _) => { });
            renderer.SetClientPlugins(clientPlugins);
        }

        try
        {
            using var targets = new RenderTargets(renderer.GPU, width, height);
            string? loadedScene = null;
            var loadedPluginStates = new Dictionary<string, string>(StringComparer.Ordinal);
            Stream stdin = ffmpeg.StandardInput.BaseStream;

            for (int i = 0; i < frames.Count; i++)
            {
                RecordFrameSpec frame = frames[i];
                if (!string.IsNullOrEmpty(frame.Scene) && !string.Equals(loadedScene, frame.Scene, StringComparison.Ordinal))
                {
                    renderer.LoadScene(frame.Scene);
                    loadedScene = frame.Scene;
                }

                if (clientPlugins is not null && frame.PluginStates is { Count: > 0 } states)
                {
                    foreach (var (packId, statePath) in states)
                    {
                        if (!string.IsNullOrEmpty(statePath) &&
                            (!loadedPluginStates.TryGetValue(packId, out string? prev) || !string.Equals(prev, statePath, StringComparison.Ordinal)))
                        {
                            clientPlugins.DeliverServerState(packId, File.ReadAllBytes(statePath));
                            loadedPluginStates[packId] = statePath;
                        }
                    }
                }

                renderer.TimeOverrideSeconds = frame.TimeSeconds;

                nint command = SDL_AcquireGPUCommandBuffer(renderer.GPU.Device);
                if (command == nint.Zero)
                {
                    throw new SDLError("SDL_AcquireGPUCommandBuffer");
                }

                renderer.Encode(command, targets.Color, targets.Depth, targets.MsaaColor, targets.MsaaDepth);
                if (!SDL_SubmitGPUCommandBuffer(command))
                {
                    throw new SDLError("SDL_SubmitGPUCommandBuffer");
                }

                byte[] pixels = renderer.GPU.ReadPixels(targets.Color);
                stdin.Write(pixels, 0, pixels.Length);

                if ((i + 1) % 60 == 0 || i + 1 == frames.Count)
                {
                    Console.Error.WriteLine($"SimsSDL: recorded {i + 1}/{frames.Count} frames");
                }
            }

            stdin.Flush();
            ffmpeg.StandardInput.Close();
            ffmpeg.WaitForExit();
            string stderr = stderrTask.GetAwaiter().GetResult();
            if (ffmpeg.ExitCode != 0)
            {
                throw new ContentError($"ffmpeg exited with code {ffmpeg.ExitCode}: {stderr}");
            }
        }
        catch
        {
            try
            {
                if (!ffmpeg.HasExited) ffmpeg.Kill(entireProcessTree: true);
            }
            catch
            {
            }
            throw;
        }
        finally
        {
            if (clientPlugins is not null)
            {
                renderer.SetClientPlugins(null);
                clientPlugins.Dispose();
            }
        }
    }

    private static void RenderPNG(Options options, LotRenderer renderer, string outputPath)
    {
        using var targets = new RenderTargets(renderer.GPU, options.Width, options.Height);
        nint command = SDL_AcquireGPUCommandBuffer(renderer.GPU.Device);
        if (command == nint.Zero)
        {
            throw new SDLError("SDL_AcquireGPUCommandBuffer");
        }

        renderer.Encode(command, targets.Color, targets.Depth, targets.MsaaColor, targets.MsaaDepth);
        if (!SDL_SubmitGPUCommandBuffer(command))
        {
            throw new SDLError("SDL_SubmitGPUCommandBuffer");
        }

        byte[] pixels = renderer.GPU.ReadPixels(targets.Color);
        byte[] png = PNGEncoder.Encode(pixels, options.Width, options.Height);
        File.WriteAllBytes(outputPath, png);
    }

    private static string DefaultWorkspace() => InstallLocator.DefaultWorkspace();

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void FolderDialogCallback(nint userdata, nint* filelist, int filter)
    {
        if (userdata == nint.Zero)
        {
            return;
        }

        GCHandle handle = GCHandle.FromIntPtr(userdata);
        try
        {
            if (handle.Target is FolderPickerResult box)
            {
                string? selected = filelist != null && filelist[0] != nint.Zero
                    ? Marshal.PtrToStringUTF8(filelist[0])
                    : null;
                box.Complete(selected);
            }
            else if (handle.Target is Action<string?> asyncCallback)
            {
                string? selected = filelist != null && filelist[0] != nint.Zero
                    ? Marshal.PtrToStringUTF8(filelist[0])
                    : null;
                AppLog.EndModalWait();
                MainThreadDispatcher.Post(() => asyncCallback(selected));
            }
        }
        catch
        {
        }
        finally
        {
            if (handle.IsAllocated)
            {
                handle.Free();
            }
        }
    }

    private static string? ChooseGameDirectoryWithDialog(string dataRoot)
    {
        while (true)
        {
            AppLog.BeginModalWait("Select The Sims 1 Folder prompt");
            try
            {
                _ = SDL_ShowSimpleMessageBox(
                    SDL_MESSAGEBOX_INFORMATION,
                    "Select The Sims 1 Folder",
                    "Please select your installed The Sims 1 game folder (containing GameData and UIGraphics).",
                    nint.Zero);
            }
            finally
            {
                AppLog.EndModalWait();
            }

            var box = new FolderPickerResult();
            GCHandle handle = GCHandle.Alloc(box, GCHandleType.Normal);
            bool handedToCallback = false;
            AppLog.BeginModalWait("SDL_ShowOpenFolderDialog (game directory)");
            string? pickedPath;
            try
            {
                try
                {
                    SDL_ShowOpenFolderDialog(
                        &FolderDialogCallback,
                        GCHandle.ToIntPtr(handle),
                        nint.Zero,
                        default_location: null,
                        allow_many: false);
                    handedToCallback = true;
                }
                finally
                {
                    if (!handedToCallback && handle.IsAllocated)
                    {
                        handle.Free();
                    }
                }

                while (true)
                {
                    (bool done, pickedPath) = box.Snapshot();
                    if (done)
                    {
                        break;
                    }

                    SDL_PumpEvents();
                    while (SDL_PollEvent(out _))
                    {
                    }

                    MainThreadDispatcher.Drain();
                    SDL_Delay(16u);
                }
            }
            finally
            {
                AppLog.EndModalWait();
            }

            if (string.IsNullOrEmpty(pickedPath))
            {
                AppLog.Info("Folder picker returned empty/null selection (cancelled).");
                return null;
            }

            string chosen = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pickedPath));
            AppLog.Info($"User selected folder in picker: {chosen}");
            if (ResolvePickedGameDirectory(chosen) is { } validChosen)
            {
                if (!string.Equals(validChosen, chosen, StringComparison.Ordinal))
                {
                    AppLog.Info($"Auto-resolved nested game directory inside selected folder: {validChosen}");
                }

                try
                {
                    InstallLocator.SaveInstallRoot(validChosen, dataRoot);
                    AppLog.Info($"Saved install root to Settings/install.json: {validChosen}");
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"Failed to save install root: {ex.Message}");
                }

                return validChosen;
            }

            LogInvalidPickedDirectory(chosen);
            AppLog.BeginModalWait("Invalid Game Folder error dialog");
            try
            {
                _ = SDL_ShowSimpleMessageBox(
                    SDL_MESSAGEBOX_ERROR,
                    "Invalid Game Folder",
                    "The selected folder does not contain GameData and UIGraphics. Please try again or cancel to quit.",
                    nint.Zero);
            }
            finally
            {
                AppLog.EndModalWait();
            }
        }
    }

    private static string? ResolvePickedGameDirectory(string chosen)
    {
        if (InstallLocator.IsValidGameDirectory(chosen))
        {
            return chosen;
        }

        if (!Directory.Exists(chosen))
        {
            return null;
        }

        try
        {
            var children = Directory.EnumerateDirectories(chosen).ToList();
            var validChildren = children.Where(InstallLocator.IsValidGameDirectory).ToList();
            if (validChildren.Count == 1)
            {
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(validChildren[0]));
            }
            if (validChildren.Count == 0)
            {
                var validGrandchildren = new List<string>();
                foreach (string child in children)
                {
                    try
                    {
                        validGrandchildren.AddRange(Directory.EnumerateDirectories(child).Where(InstallLocator.IsValidGameDirectory));
                    }
                    catch
                    {
                    }
                }
                if (validGrandchildren.Count == 1)
                {
                    return Path.TrimEndingDirectorySeparator(Path.GetFullPath(validGrandchildren[0]));
                }
            }
        }
        catch
        {
        }

        return null;
    }

    private static void LogInvalidPickedDirectory(string chosen)
    {
        try
        {
            if (!Directory.Exists(chosen))
            {
                AppLog.Warn($"Selected game directory does not exist: {chosen}");
                return;
            }

            var topEntries = Directory.EnumerateFileSystemEntries(chosen)
                .Select(Path.GetFileName)
                .Where(static n => !string.IsNullOrEmpty(n))
                .Take(20)
                .ToArray();
            AppLog.Warn($"Selected folder failed GameData+UIGraphics validation: {chosen}; topEntries=[{string.Join(", ", topEntries)}]");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Selected folder failed validation ({chosen}): {ex.Message}");
        }
    }

    private static void LogSdlVideoDiagnostics()
    {
        try
        {
            int numDrivers = SDL_GetNumVideoDrivers();
            var drivers = new List<string>(Math.Max(0, numDrivers));
            for (int i = 0; i < numDrivers; i++)
            {
                string d = SDL_GetVideoDriver(i);
                if (!string.IsNullOrEmpty(d))
                {
                    drivers.Add(d);
                }
            }

            uint primaryDisplay = SDL_GetPrimaryDisplay();
            float displayScale = primaryDisplay != 0 ? SDL_GetDisplayContentScale(primaryDisplay) : 1f;
            AppLog.Info(FormattableString.Invariant(
                $"SDL video initialized (activeDriver: {SDL_GetCurrentVideoDriver()}, availableDrivers: [{string.Join(", ", drivers)}], primaryDisplay: {primaryDisplay}, displayScale: {displayScale:0.##})"));
        }
        catch (Exception ex)
        {
            AppLog.Info($"SDL video initialized (driver: {SDL_GetCurrentVideoDriver()}, diagWarn: {ex.Message})");
        }
    }

    private static void RunWindow(Options options, LotRenderer renderer, LiveController? live = null, InputScript? script = null)
    {
        nint window = SDL_CreateWindow(
            "Plumbob Engine",
            options.Width,
            options.Height,
            SDL_WINDOW_RESIZABLE | SDL_WINDOW_HIGH_PIXEL_DENSITY);
        if (window == nint.Zero)
        {
            throw new SDLError("SDL_CreateWindow");
        }

        if (options.MuteCapture)
        {
            float initialDensity = SDL_GetWindowPixelDensity(window);
            if (initialDensity > 1.01f)
            {
                int logicalW = Math.Max(320, (int)MathF.Round(options.Width / initialDensity));
                int logicalH = Math.Max(240, (int)MathF.Round(options.Height / initialDensity));
                _ = SDL_SetWindowSize(window, logicalW, logicalH);
            }
        }

        RenderTargets? targets = null;
        var framesInFlight = new List<nint>();
        nint device = renderer.GPU.Device;
        bool claimed = false;
        ShaderHotReloader? hotReloader = null;
        LiveVideoRecorder? activeRecorder = null;

        uint profiledWidth = 0;
        uint profiledHeight = 0;
        long frameNumber = 0;
        bool gpuFailed = false;

        SDLError FrameFailure(string operation)
        {
            string detail = SDL_GetError();
            gpuFailed = true;
            activeRecorder?.DiscardPendingFrames();
            return renderer.GPU.RuntimeFailure(operation, detail,
                $"frame={frameNumber}, screen={live?.ScriptScreen ?? "viewer"}, size={profiledWidth}x{profiledHeight}, zoom={renderer.Zoom}, inFlight={framesInFlight.Count}, recording={activeRecorder is not null}, windowFlags=0x{SDL_GetWindowFlags(window):X}");
        }

        void DrainFramesInFlight()
        {
            if (framesInFlight.Count == 0)
            {
                return;
            }

            Span<nint> fences = CollectionsMarshal.AsSpan(framesInFlight);
            try
            {
                if (gpuFailed) return;
                fixed (nint* fencesPtr = fences)
                {
                    if (!SDL_WaitForGPUFences(device, true, fencesPtr, (uint)fences.Length))
                        throw FrameFailure("SDL_WaitForGPUFences");
                }
                foreach (nint fence in framesInFlight)
                    activeRecorder?.OnFenceSignaled(fence);
            }
            finally
            {
                foreach (nint fence in framesInFlight)
                    SDL_ReleaseGPUFence(device, fence);
                framesInFlight.Clear();
            }
        }

        try
        {
            string activeWorkspace = options.Workspace ?? DefaultWorkspace();
            string activeDataRoot = options.DataRoot ?? InstallLocator.DefaultDataRoot(activeWorkspace);
            TryLoadWindowIcon(window, activeWorkspace);

            if (!SDL_ClaimWindowForGPUDevice(device, window))
            {
                throw new SDLError("SDL_ClaimWindowForGPUDevice");
            }
            claimed = true;
            if (ShouldEnableShaderHotReload(options, activeWorkspace, script))
            {
                hotReloader = new ShaderHotReloader(activeWorkspace, activeDataRoot, renderer, live);
            }
            AppLog.Info(FormattableString.Invariant(
                $"Window created and claimed for GPU ({options.Width}x{options.Height}, pixelDensity: {SDL_GetWindowPixelDensity(window):0.##})"));

            bool sdrLinear = SDL_WindowSupportsGPUSwapchainComposition(device, window, SDL_GPU_SWAPCHAINCOMPOSITION_SDR_LINEAR);
            int swapComp = sdrLinear ? SDL_GPU_SWAPCHAINCOMPOSITION_SDR_LINEAR : 0;
            if (options.MuteCapture)
            {
                if (!SDL_SetGPUSwapchainParameters(device, window, swapComp, SDL_GPU_PRESENTMODE_IMMEDIATE) && sdrLinear)
                {
                    _ = SDL_SetGPUSwapchainParameters(device, window, swapComp, SDL_GPU_PRESENTMODE_VSYNC);
                }
            }
            else if (sdrLinear)
            {
                _ = SDL_SetGPUSwapchainParameters(device, window, swapComp, SDL_GPU_PRESENTMODE_VSYNC);
            }

            bool dragging = false;
            bool middleDragging = false;
            bool leftDown = false;
            int debugFrame = 0;
            bool running = true;
            string? pendingShot = null;
            var profiler = new FrameProfiler
            {
                Context = () => FormattableString.Invariant(
                    $"screen {live?.ScriptScreen ?? "viewer"}, {profiledWidth}x{profiledHeight}, zoom {renderer.Zoom}"),
            };
            OriginalCursors? cursors = live is not null ? new OriginalCursors(live.Content) : null;
            LotZoom[] sortedZoomLevels = [.. Enum.GetValues<LotZoom>().OrderBy(static z => (int)z)];

            if (live is not null)
            {
                _ = SDL_StartTextInput(window);
                live.WarpPointer = point =>
                {
                    float density = SDL_GetWindowPixelDensity(window);
                    if (density <= 0f)
                    {
                        density = 1f;
                    }

                    SDL_WarpMouseInWindow(window, (float)point.X / density, (float)point.Y / density);
                };
            }

            CGSize CanvasSize() => new(targets?.Color.Width ?? 1, targets?.Color.Height ?? 1);

            bool windowCloseRequested = false;
            bool firstFrameLogged = false;
            bool swapchainInactiveLogged = false;
            bool toggleFullscreenRequested = false;
            bool? explicitFullscreenRequested = null;
            bool allowPersistedWindowOptions = script is null && options.Png is null && !options.MuteCapture;

            if (live is not null)
            {
                if (options.Scale is null && live.Ui.OptionsPanel.PlayOptions.UIScale is float savedScale and > 0f)
                {
                    options.Scale = Math.Clamp(savedScale, 0.75f, 3.5f);
                    renderer.UIScale = options.Scale.Value;
                }

                if (allowPersistedWindowOptions && live.Ui.OptionsPanel.PlayOptions.Fullscreen)
                {
                    explicitFullscreenRequested = true;
                }
                else
                {
                    live.SyncFullscreenFromWindow((SDL_GetWindowFlags(window) & SDL_WINDOW_FULLSCREEN) != 0, persist: false);
                }

                live.FullscreenChangeRequested = wantFullscreen =>
                {
                    explicitFullscreenRequested = wantFullscreen;
                };
                live.UIScaleChangeRequested = customScale =>
                {
                    options.Scale = customScale is float s and > 0f ? Math.Clamp(s, 0.75f, 3.5f) : null;
                    if (options.Scale is float fixedScale)
                    {
                        renderer.UIScale = fixedScale;
                    }
                    else
                    {
                        var cs = CanvasSize();
                        renderer.UIScale = LiveUI.AutomaticUIScale((int)cs.Width, (int)cs.Height, EffectiveDisplayScale(window));
                    }
                };
                live.FolderPickerRequested = onSelected =>
                {
                    GCHandle cbHandle = GCHandle.Alloc(onSelected, GCHandleType.Normal);
                    bool handed = false;
                    AppLog.BeginModalWait("SDL_ShowOpenFolderDialog (import save)");
                    try
                    {
                        SDL_ShowOpenFolderDialog(
                            &FolderDialogCallback,
                            GCHandle.ToIntPtr(cbHandle),
                            window,
                            default_location: null,
                            allow_many: false);
                        handed = true;
                    }
                    finally
                    {
                        if (!handed)
                        {
                            AppLog.EndModalWait();
                            if (cbHandle.IsAllocated)
                                cbHandle.Free();
                        }
                    }
                };
            }

            long lastLoopStamp = System.Diagnostics.Stopwatch.GetTimestamp();
            bool throttlesInBackground = script is null && options.Png is null;
            AppLog.SetWindowLoopActive(true);
            while (running && live?.QuitRequested != true)
            {
                if (throttlesInBackground && IsBackgroundWindow(window))
                {
                    double remaining = BackgroundFrameSeconds - System.Diagnostics.Stopwatch.GetElapsedTime(lastLoopStamp).TotalSeconds;
                    if (remaining >= 0.001)
                    {
                        SDL_Delay((uint)(remaining * 1000.0));
                        profiler.Idle();
                    }
                }

                if (toggleFullscreenRequested || explicitFullscreenRequested.HasValue)
                {
                    bool targetFs = explicitFullscreenRequested ?? ((SDL_GetWindowFlags(window) & SDL_WINDOW_FULLSCREEN) == 0);
                    bool fromShortcut = toggleFullscreenRequested && !explicitFullscreenRequested.HasValue;
                    toggleFullscreenRequested = false;
                    explicitFullscreenRequested = null;
                    DrainFramesInFlight();
                    SetBorderlessFullscreen(window, targetFs);
                    bool actualFs = (SDL_GetWindowFlags(window) & SDL_WINDOW_FULLSCREEN) != 0;
                    live?.SyncFullscreenFromWindow(actualFs, persist: fromShortcut && allowPersistedWindowOptions);
                }

                frameNumber++;
                profiler.Begin();
                renderer.BeginFrame();
                if (renderer.Scene is null || renderer.IsLoadingScene)
                    renderer.GPU.PrewarmPipelines(TimeSpan.FromMilliseconds(4));
                profiler.Mark("prepare");
                nint command = SDL_AcquireGPUCommandBuffer(device);
                if (command == nint.Zero)
                {
                    throw FrameFailure("SDL_AcquireGPUCommandBuffer");
                }

                bool commandSubmitted = false;
                try
                {
                    profiler.Mark("command");
                    if (!SDL_WaitAndAcquireGPUSwapchainTexture(command, window, out nint swapchain, out uint width, out uint height))
                    {
                        throw FrameFailure("SDL_WaitAndAcquireGPUSwapchainTexture");
                    }

                    long loopStamp = System.Diagnostics.Stopwatch.GetTimestamp();
                    double dtSeconds = Math.Clamp(System.Diagnostics.Stopwatch.GetElapsedTime(lastLoopStamp, loopStamp).TotalSeconds, 0.0, 0.1);
                    lastLoopStamp = loopStamp;

                    profiler.Mark("swapchain");
                    profiledWidth = width;
                    profiledHeight = height;
                    if (swapchain == nint.Zero || width == 0 || height == 0)
                    {
                        commandSubmitted = true;
                        if (!SDL_SubmitGPUCommandBuffer(command))
                            throw FrameFailure("SDL_SubmitGPUCommandBuffer");
                        if (!swapchainInactiveLogged)
                        {
                            swapchainInactiveLogged = true;
                            AppLog.Info(FormattableString.Invariant(
                                $"Window swapchain inactive/minimized (swapchain=0x{swapchain:X}, size={width}x{height}); pumping events while paused."));
                        }

                        while (SDL_PollEvent(out SDL_Event inactiveEv))
                        {
                            switch (inactiveEv.type)
                            {
                                case SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                                    AppLog.Info("Window close requested while swapchain inactive.");
                                    if (live is not null)
                                    {
                                        windowCloseRequested = true;
                                        live.ConfirmQuit();
                                    }
                                    else
                                    {
                                        running = false;
                                    }
                                    break;
                                case SDL_EVENT_QUIT:
                                    AppLog.Info("SDL_EVENT_QUIT received while swapchain inactive.");
                                    if (windowCloseRequested)
                                    {
                                        windowCloseRequested = false;
                                    }
                                    else
                                    {
                                        running = false;
                                    }
                                    break;
                                case SDL_EVENT_WINDOW_FOCUS_LOST:
                                    middleDragging = false;
                                    live?.SetWindowActive(false);
                                    break;
                                case SDL_EVENT_WINDOW_FOCUS_GAINED:
                                    live?.SetWindowActive(true);
                                    break;
                                case SDL_EVENT_KEY_DOWN:
                                {
                                    if (IsToggleFullscreenShortcut(inactiveEv.key_key, inactiveEv.key_mod))
                                    {
                                        if (inactiveEv.key_repeat == 0)
                                        {
                                            toggleFullscreenRequested = true;
                                        }
                                        break;
                                    }

                                    ushort inactiveMods = SDL_GetModState();
                                    if (IsRevealLogsShortcut(inactiveEv.key_key, inactiveMods))
                                    {
                                        RevealLogsFromShortcut();
                                    }
                                    else if (hotReloader is not null && IsReloadShadersShortcut(inactiveEv.key_key, inactiveMods))
                                    {
                                        hotReloader.TriggerManualReload();
                                    }
                                    break;
                                }
                            }
                        }

                        MainThreadDispatcher.Drain();
                        hotReloader?.TickMainThread(DrainFramesInFlight, swapchainActive: false, out _);
                        AppLog.RecordMainThreadFrame();
                        profiler.Idle();
                        SDL_Delay(16u);
                        continue;
                    }

                    if (swapchainInactiveLogged)
                    {
                        swapchainInactiveLogged = false;
                        AppLog.Info(FormattableString.Invariant($"Window swapchain restored ({width}x{height})."));
                    }

                    if (options.Scale is null)
                    {
                        renderer.UIScale = LiveUI.AutomaticUIScale((int)width, (int)height, EffectiveDisplayScale(window));
                    }

                    if (targets is null || targets.Color.Width != (int)width || targets.Color.Height != (int)height)
                    {
                        bool wasInitialTarget = targets is null;
                        targets?.Dispose();
                        targets = null;
                        targets = new RenderTargets(renderer.GPU, (int)width, (int)height);
                        if (!wasInitialTarget)
                        {
                            AppLog.Info(FormattableString.Invariant(
                                $"Window render targets resized to {width}x{height} (pixelDensity={SDL_GetWindowPixelDensity(window):0.##}, uiScale={renderer.UIScale:0.##})."));
                        }
                    }

                    CGPoint? pendingMotionLocation = null;
                    Vector2 pendingPanDelta = Vector2.Zero;

                    void FlushPendingMotion()
                    {
                        if (pendingMotionLocation is { } location)
                        {
                            pendingMotionLocation = null;
                            Vector2 delta = pendingPanDelta;
                            pendingPanDelta = Vector2.Zero;
                            if (live is not null)
                            {
                                if (middleDragging)
                                {
                                    if (delta != Vector2.Zero)
                                    {
                                        live.Pan(delta);
                                    }
                                }
                                else if (leftDown && live.PrimaryGesture)
                                {
                                    live.Drag(location);
                                }
                                else if (live.RightButtonHeld)
                                {
                                    live.RightMove(location);
                                }
                                else
                                {
                                    live.RightMove(location);
                                    live.Hover(location, CanvasSize());
                                }
                            }
                            else if (dragging || middleDragging)
                            {
                                renderer.Pan += delta;
                            }
                        }
                        else if (pendingPanDelta != Vector2.Zero)
                        {
                            if (live is not null && middleDragging)
                            {
                                live.Pan(pendingPanDelta);
                            }
                            else if (dragging || middleDragging)
                            {
                                renderer.Pan += pendingPanDelta;
                            }

                            pendingPanDelta = Vector2.Zero;
                        }
                    }

                    while (SDL_PollEvent(out SDL_Event ev))
                    {
                        float density = SDL_GetWindowPixelDensity(window);
                        switch (ev.type)
                        {
                            case SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                                if (live is not null)
                                {
                                    windowCloseRequested = true;
                                    live.ConfirmQuit();
                                }
                                else
                                {
                                    running = false;
                                }
                                break;

                            case SDL_EVENT_QUIT:
                                if (windowCloseRequested)
                                {
                                    windowCloseRequested = false;
                                }
                                else
                                {
                                    running = false;
                                }
                                break;

                            case SDL_EVENT_MOUSE_WHEEL:
                                if (script is not null)
                                {
                                    break;
                                }

                                if (live is not null)
                                {
                                    live.Wheel(ev.wheel_y);
                                    break;
                                }

                                int currentZoomIndex = Array.IndexOf(sortedZoomLevels, renderer.Zoom);
                                if (currentZoomIndex >= 0)
                                {
                                    int deltaZoom = ev.wheel_y > 0 ? 1 : ev.wheel_y < 0 ? -1 : 0;
                                    int nextZoomIndex = Math.Clamp(currentZoomIndex + deltaZoom, 0, sortedZoomLevels.Length - 1);
                                    renderer.SetZoom(sortedZoomLevels[nextZoomIndex]);
                                }
                                break;

                            case SDL_EVENT_KEY_DOWN:
                            {
                                if (IsToggleFullscreenShortcut(ev.key_key, ev.key_mod))
                                {
                                    if (ev.key_repeat == 0)
                                    {
                                        toggleFullscreenRequested = true;
                                    }
                                    break;
                                }

                                ushort mods = SDL_GetModState();
                                if (IsRevealLogsShortcut(ev.key_key, mods))
                                {
                                    RevealLogsFromShortcut();
                                    break;
                                }
                                if (hotReloader is not null && IsReloadShadersShortcut(ev.key_key, mods))
                                {
                                    hotReloader.TriggerManualReload();
                                    break;
                                }
                                if ((mods & (SDL_KMOD_GUI | SDL_KMOD_CTRL)) != 0)
                                {
                                    if (ev.key_key is 0x2Du or SDLK_KP_MINUS)
                                    {
                                        float nextScale = MathF.Round(Math.Clamp(renderer.UIScale - 0.15f, 0.75f, 3.5f), 2);
                                        options.Scale = nextScale;
                                        renderer.UIScale = nextScale;
                                        if (allowPersistedWindowOptions)
                                            live?.SyncUIScaleFromShortcut(nextScale, nextScale);
                                        break;
                                    }
                                    if (ev.key_key is 0x3Du or 0x2Bu or SDLK_KP_PLUS)
                                    {
                                        float nextScale = MathF.Round(Math.Clamp(renderer.UIScale + 0.15f, 0.75f, 3.5f), 2);
                                        options.Scale = nextScale;
                                        renderer.UIScale = nextScale;
                                        if (allowPersistedWindowOptions)
                                            live?.SyncUIScaleFromShortcut(nextScale, nextScale);
                                        break;
                                    }
                                    if (ev.key_key is 0x30u or SDLK_KP_0)
                                    {
                                        options.Scale = null;
                                        float autoScale = LiveUI.AutomaticUIScale((int)width, (int)height, EffectiveDisplayScale(window));
                                        renderer.UIScale = autoScale;
                                        if (allowPersistedWindowOptions)
                                            live?.SyncUIScaleFromShortcut(null, autoScale);
                                        break;
                                    }
                                }
                                if (live is not null)
                                {
                                    live.DeleteModifier = (mods & (SDL_KMOD_CTRL | SDL_KMOD_ALT)) != 0;
                                    if (MapLiveKey(ev.key_key, ev.key_mod) is { } key && live.HandleKeyDown(key, ev.key_mod))
                                    {
                                        break;
                                    }

                                    const float livePanStep = 64f;
                                    bool shift = (mods & SDL_KMOD_SHIFT) != 0;
                                    bool continuousArrow = script is null && !shift && live.AllowsContinuousArrowPan;
                                    switch (ev.key_key)
                                    {
                                        case SDLK_LEFT:
                                            if (shift)
                                            {
                                                if (live.Ui.ShowsLot)
                                                {
                                                    live.RotateCamera(-1);
                                                }
                                            }
                                            else if (!continuousArrow)
                                            {
                                                live.Pan(new Vector2(livePanStep, 0f));
                                            }
                                            break;
                                        case SDLK_RIGHT:
                                            if (shift)
                                            {
                                                if (live.Ui.ShowsLot)
                                                {
                                                    live.RotateCamera(1);
                                                }
                                            }
                                            else if (!continuousArrow)
                                            {
                                                live.Pan(new Vector2(-livePanStep, 0f));
                                            }
                                            break;
                                        case SDLK_UP:
                                            if (!continuousArrow)
                                            {
                                                live.Pan(new Vector2(0f, livePanStep));
                                            }
                                            break;
                                        case SDLK_DOWN:
                                            if (!continuousArrow)
                                            {
                                                live.Pan(new Vector2(0f, -livePanStep));
                                            }
                                            break;
                                    }
                                    break;
                                }

                                if (script is not null)
                                {
                                    const float scenePanStep = 64f;
                                    switch (ev.key_key)
                                    {
                                        case SDLK_LEFT:
                                            renderer.Pan += new Vector2(scenePanStep, 0f);
                                            break;
                                        case SDLK_RIGHT:
                                            renderer.Pan += new Vector2(-scenePanStep, 0f);
                                            break;
                                        case SDLK_UP:
                                            renderer.Pan += new Vector2(0f, scenePanStep);
                                            break;
                                        case SDLK_DOWN:
                                            renderer.Pan += new Vector2(0f, -scenePanStep);
                                            break;
                                        case SDLK_ESCAPE:
                                            running = false;
                                            break;
                                    }
                                }
                                else if (ev.key_key == SDLK_ESCAPE)
                                {
                                    running = false;
                                }
                                break;
                            }

                            case SDL_EVENT_TEXT_INPUT:
                                if (live is not null && ev.text_text != nint.Zero)
                                {
                                    if (Marshal.PtrToStringUTF8(ev.text_text) is { } text)
                                    {
                                        live.Text(text);
                                    }
                                }
                                break;

                            case SDL_EVENT_MOUSE_BUTTON_DOWN:
                                if (script is not null)
                                {
                                    break;
                                }

                                FlushPendingMotion();
                                Vector2 downPoint = new Vector2(ev.button_x, ev.button_y) * density;
                                if (ev.button_button == SDL_BUTTON_MIDDLE)
                                {
                                    middleDragging = true;
                                }

                                if (ev.button_button == SDL_BUTTON_RIGHT)
                                {
                                    var location = new CGPoint(downPoint.X, downPoint.Y);
                                    if (live is not null)
                                    {
                                        if (!live.ConsumesTutorialRightClick(location))
                                        {
                                            live.RightDown(location);
                                        }
                                    }
                                    else
                                    {
                                        dragging = true;
                                    }
                                }

                                if (ev.button_button == SDL_BUTTON_LEFT)
                                {
                                    if (live is not null)
                                    {
                                        ushort mods = SDL_GetModState();
                                        leftDown = true;
                                        live.Press(
                                            new CGPoint(downPoint.X, downPoint.Y),
                                            CanvasSize(),
                                            shift: (mods & SDL_KMOD_SHIFT) != 0,
                                            alt: (mods & SDL_KMOD_ALT) != 0,
                                            ctrl: (mods & SDL_KMOD_CTRL) != 0);
                                    }
                                    else if (targets is not null)
                                    {
                                        var canvas = new Vector2(targets.Color.Width, targets.Color.Height);
                                        int? obj = renderer.ObjectAt(downPoint, canvas);
                                        LotScene.WallSide? wall = renderer.WallAt(downPoint, canvas);
                                        string objText = obj is { } objectId
                                            ? objectId.ToString(CultureInfo.InvariantCulture)
                                            : "none";
                                        string wallText = wall is { } wallSide
                                            ? wallSide.ToString()
                                            : "none";
                                        Console.WriteLine(FormattableString.Invariant(
                                            $"click {downPoint}: object {objText}, wall {wallText}"));
                                    }
                                }
                                break;

                            case SDL_EVENT_MOUSE_BUTTON_UP:
                                if (script is not null)
                                {
                                    break;
                                }

                                FlushPendingMotion();
                                if (ev.button_button == SDL_BUTTON_MIDDLE)
                                {
                                    middleDragging = false;
                                    var location = new CGPoint(ev.button_x * density, ev.button_y * density);
                                    live?.Hover(location, CanvasSize());
                                }

                                if (ev.button_button == SDL_BUTTON_RIGHT)
                                {
                                    dragging = false;
                                    var location = new CGPoint(ev.button_x * density, ev.button_y * density);
                                    live?.RightUp(location);
                                    live?.Hover(location, CanvasSize());
                                }

                                if (ev.button_button == SDL_BUTTON_LEFT)
                                {
                                    leftDown = false;
                                    Vector2 upPoint = new Vector2(ev.button_x, ev.button_y) * density;
                                    live?.Release(new CGPoint(upPoint.X, upPoint.Y));
                                }
                                break;

                            case SDL_EVENT_MOUSE_MOTION:
                                if (script is null)
                                {
                                    Vector2 motionPoint = new Vector2(ev.motion_x, ev.motion_y) * density;
                                    pendingPanDelta += new Vector2(ev.motion_xrel, ev.motion_yrel) * density;
                                    pendingMotionLocation = new CGPoint(motionPoint.X, motionPoint.Y);
                                }
                                break;

                            case SDL_EVENT_WINDOW_MOUSE_LEAVE:
                                if (script is null)
                                {
                                    FlushPendingMotion();
                                    live?.Leave();
                                }
                                break;

                            case SDL_EVENT_WINDOW_FOCUS_LOST:
                                if (script is null)
                                {
                                    middleDragging = false;
                                    live?.SetWindowActive(false);
                                }
                                break;

                            case SDL_EVENT_WINDOW_FOCUS_GAINED:
                                live?.SetWindowActive(true);
                                break;

                            case SDL_EVENT_DROP_FILE:
                            {
                                string? droppedPath = Marshal.PtrToStringUTF8(ev.drop_data);
                                if (!string.IsNullOrWhiteSpace(droppedPath))
                                {
                                    live?.FileDropped(droppedPath);
                                }
                                break;
                            }
                        }
                    }

                    FlushPendingMotion();

                    if (script is null && dtSeconds > 0.0 && (SDL_GetModState() & SDL_KMOD_SHIFT) == 0 && (live is null || live.AllowsContinuousArrowPan))
                    {
                        byte* keyState = SDL_GetKeyboardState(out int numKeys);
                        if (keyState != null)
                        {
                            float kx = 0f;
                            float ky = 0f;
                            if (SDL_SCANCODE_LEFT < numKeys && keyState[SDL_SCANCODE_LEFT] != 0) kx += 1f;
                            if (SDL_SCANCODE_RIGHT < numKeys && keyState[SDL_SCANCODE_RIGHT] != 0) kx -= 1f;
                            if (SDL_SCANCODE_UP < numKeys && keyState[SDL_SCANCODE_UP] != 0) ky += 1f;
                            if (SDL_SCANCODE_DOWN < numKeys && keyState[SDL_SCANCODE_DOWN] != 0) ky -= 1f;
                            if (kx != 0f || ky != 0f)
                            {
                                var dir = new Vector2(kx, ky);
                                if (dir.LengthSquared() > 1f)
                                {
                                    dir = Vector2.Normalize(dir);
                                }

                                Vector2 panDelta = dir * (520f * MathF.Max(1f, renderer.UIScale) * (float)Math.Clamp(dtSeconds, 0.0, 0.05));
                                if (live is not null)
                                {
                                    live.Pan(panDelta);
                                }
                                else
                                {
                                    renderer.Pan += panDelta;
                                }
                            }
                        }
                    }

                    bool wasZoomInterpolating = renderer.IsZoomInterpolating;
                    renderer.StepSmoothZoom(dtSeconds, instant: (script is not null && !script.SmoothZoom) || options.Png is not null);
                    if (wasZoomInterpolating && !renderer.IsZoomInterpolating)
                    {
                        live?.OnSmoothZoomSettled();
                    }

                    profiler.Mark("events");
                    MainThreadDispatcher.Drain();

                    string activeCursorName = "Arrow";
                    if (live is not null && cursors is not null)
                    {
                        live.DeleteModifier = (SDL_GetModState() & (SDL_KMOD_CTRL | SDL_KMOD_ALT)) != 0;
                        activeCursorName = (dragging || middleDragging)
                            ? "Pan"
                            : live.RightScrollActive
                                ? live.RightScrollCursor
                                : live.CursorName;
                        cursors.Show(activeCursorName);
                    }

                    profiler.Mark("host");
                    try
                    {
                        renderer.ApplyPendingAnimation(command);
                    }
                    catch (Exception ex)
                    {
                        AppLog.WriteExceptionOnce("ApplyPendingAnimation", ex);
                        Log(ex.Message);
                    }

                    profiler.Mark("animation");
                    if (targets is null)
                    {
                        commandSubmitted = true;
                        if (!SDL_SubmitGPUCommandBuffer(command))
                            throw FrameFailure("SDL_SubmitGPUCommandBuffer");
                        continue;
                    }

                    if (live is not null)
                    {
                        live.ScriptPixelDensity = SDL_GetWindowPixelDensity(window);
                        debugFrame += 1;
                        if (debugFrame % 120 == 0 && Environment.GetEnvironmentVariable("SIMS_DEBUG") is not null)
                        {
                            Log(FormattableString.Invariant(
                                $"frame {debugFrame}: pan {renderer.Pan} zoom {renderer.Zoom} scene {renderer.SceneRoot ?? "none"}"));
                        }

                        live.Tick(new CGSize(width, height));
                        if (script is not null)
                        {
                            switch (script.Step(live))
                            {
                                case InputScript.Action.Shot shot:
                                    pendingShot = shot.Path;
                                    break;
                                case InputScript.Action.RecordStart recStart:
                                    DrainFramesInFlight();
                                    activeRecorder?.Dispose();
                                    activeRecorder = new LiveVideoRecorder(
                                        renderer.GPU,
                                        recStart.Path,
                                        options.Width,
                                        options.Height,
                                        options.Fps,
                                        captureAudio: options.Audio && options.MuteCapture,
                                        ffmpegPath: ResolveFfmpegPath(),
                                        exactFrameStep: recStart.ExactFrameStep);
                                    break;
                                case InputScript.Action.RecordStop:
                                    if (activeRecorder is not null)
                                    {
                                        DrainFramesInFlight();
                                        activeRecorder.Dispose();
                                        activeRecorder = null;
                                    }
                                    break;
                            }
                        }

                        if (options.MuteCapture && activeRecorder is null && dtSeconds > 0.0)
                        {
                            SDLAudioPlayer.AdvanceCaptureDiscard((int)Math.Round(dtSeconds * SDLAudioPlayer.SampleRate));
                        }

                        LotCurtainStep curtainStep = live.AdvanceLotCurtain();
                        profiler.Mark("curtain");
                        live.PrepareFrame();
                        profiler.Mark("prepare");
                        live.PumpLotThumbnails(waitForAllPending: pendingShot is not null);
                        profiler.Mark("thumbnails");
                        live.UpdateAudio();
                        profiler.Mark("tick");
                        live.Ui.RoofsVisible = renderer.RoofsVisible;
                        live.Ui.ViewLevel = renderer.ViewLevel;
                        live.Ui.StoryCount = renderer.StoryCount;
                        renderer.AmbientPaused = live.Ui.IsModalDialogBlocking || !live.Ui.ShowsLot;
                        renderer.AdvanceFoliage(dtSeconds);
                        bool turntableActive = options.Png is null
                            && !live.Ui.IsModalDialogBlocking
                            && (live.Ui.HouseholdCreation is { ShowsFamilyPage: false }
                                || live.Ui.OutfitPicker is not null);
                        renderer.AdvancePreviewTurntable((float)dtSeconds, turntableActive);
                        try
                        {
                            if (curtainStep == LotCurtainStep.WarmScene)
                                live.WarmLotSceneBehindCurtain(command, targets.Color, targets.Depth, targets.MsaaColor, targets.MsaaDepth);
                            else if (curtainStep == LotCurtainStep.WarmInterface)
                                live.WarmLotInterfaceBehindCurtain(command, new Vector2(width, height));
                        }
                        catch (Exception ex)
                        {
                            AppLog.WriteExceptionOnce("LotCurtainWarmup", ex);
                        }

                        try
                        {
                            var renderCanvas = new Vector2(width, height);
                            live.Ui.ActiveOverheadFeedback = renderer.DrawsLot ? renderer.Scene?.OverheadFeedback : null;
                            renderer.Overlay = script?.HideUi == true
                                ? []
                                : live.Ui.Draws(
                                    renderCanvas,
                                    renderer.UIScale,
                                    renderer.Speed,
                                    renderer.DrawsLot ? renderer.SceneViewport(renderCanvas) : null,
                                    renderer.EffectiveVisualZoom);
                            renderer.PreviewPlacement = live.Ui.PreviewPlacement is { } preview
                                ? (preview.Index, preview.Rects as Dictionary<int, Vector4> ?? new Dictionary<int, Vector4>(preview.Rects))
                                : null;
                            if (renderer.Overlay.Count > 0)
                            {
                                renderer.GPU.BatchingUploads(command, renderer.UploadOverlay);
                            }
                        }
                        catch (Exception ex)
                        {
                            AppLog.WriteExceptionOnce("UiDraws", ex);
                            Log(ex.Message);
                        }

                        profiler.Mark("ui");
                    }

                    ShaderHotReloader.LiveCaptureRequest? liveCapture = null;
                    hotReloader?.TickMainThread(DrainFramesInFlight, swapchainActive: true, out liveCapture);

                    RenderTargets? photoTarget = null;
                    RenderTargets? cleanCaptureTarget = null;
                    try
                    {
                        if (live?.PrepareFrameCapture() == true)
                        {
                            photoTarget = new RenderTargets(renderer.GPU, (int)width, (int)height);
                            var overlay = renderer.Overlay;
                            renderer.Overlay = [];
                            try
                            {
                                renderer.Encode(command, photoTarget.Color, photoTarget.Depth, photoTarget.MsaaColor, photoTarget.MsaaDepth);
                            }
                            finally
                            {
                                renderer.Overlay = overlay;
                            }
                        }

                        if (liveCapture is { HideUi: true })
                        {
                            cleanCaptureTarget = new RenderTargets(renderer.GPU, (int)width, (int)height);
                            var overlay = renderer.Overlay;
                            renderer.Overlay = [];
                            try
                            {
                                renderer.Encode(command, cleanCaptureTarget.Color, cleanCaptureTarget.Depth, cleanCaptureTarget.MsaaColor, cleanCaptureTarget.MsaaDepth);
                            }
                            finally
                            {
                                renderer.Overlay = overlay;
                            }
                        }

                        renderer.Encode(command, targets.Color, targets.Depth, targets.MsaaColor, targets.MsaaDepth);
                        profiler.Mark("encode");

                        var blit = new SDL_GPUBlitInfo
                        {
                            source = new SDL_GPUBlitRegion
                            {
                                texture = targets.Color.Handle,
                                w = width,
                                h = height,
                            },
                            destination = new SDL_GPUBlitRegion
                            {
                                texture = swapchain,
                                w = width,
                                h = height,
                            },
                            load_op = SDL_GPU_LOADOP_DONT_CARE,
                            filter = SDL_GPU_FILTER_NEAREST,
                        };
                        SDL_BlitGPUTexture(command, in blit);

                        int? recorderSlot = null;
                        if (activeRecorder is not null)
                        {
                            LiveVideoRecorder.CursorOverlay? cursorOverlay = null;
                            if (script?.ShowCursor == true &&
                                live?.Pointer is { } ptr &&
                                cursors is not null &&
                                cursors.TryGetSprite(activeCursorName, out var cursorSprite))
                            {
                                int cursorScale = Math.Max(1, (int)MathF.Round(SDL_GetWindowPixelDensity(window)));
                                cursorOverlay = new LiveVideoRecorder.CursorOverlay(
                                    cursorSprite,
                                    (int)Math.Round(ptr.X),
                                    (int)Math.Round(ptr.Y),
                                    cursorScale);
                            }
                            recorderSlot = activeRecorder.EncodeBeforeSubmit(command, targets.Color, cursorOverlay);
                        }

                        commandSubmitted = true;
                        SDL_ClearError();
                        nint fence = SDL_SubmitGPUCommandBufferAndAcquireFence(command);
                        if (fence == nint.Zero)
                        {
                            throw FrameFailure("SDL_SubmitGPUCommandBufferAndAcquireFence");
                        }

                        if (recorderSlot is { } recSlot && activeRecorder is not null)
                        {
                            activeRecorder.AttachFence(recSlot, fence);
                        }

                        framesInFlight.Add(fence);
                        if (framesInFlight.Count > (profiler.SyncGpu ? 0 : 2))
                        {
                            nint oldest = framesInFlight[0];
                            framesInFlight.RemoveAt(0);
                            try
                            {
                                if (!SDL_WaitForGPUFences(device, true, &oldest, 1))
                                    throw FrameFailure("SDL_WaitForGPUFences");
                                activeRecorder?.OnFenceSignaled(oldest);
                            }
                            finally
                            {
                                SDL_ReleaseGPUFence(device, oldest);
                            }
                        }

                        live?.CapturePendingPictureInPicture();
                        if (photoTarget is not null)
                        {
                            live?.CapturePhoto(
                                renderer.GPU.ReadPixels(photoTarget.Color),
                                photoTarget.Color.Width,
                                photoTarget.Color.Height);
                        }

                        if (liveCapture is not null && hotReloader is not null)
                        {
                            hotReloader.CompletePendingCapture(cleanCaptureTarget?.Color ?? targets.Color);
                        }

                        if (pendingShot is { } shotPath)
                        {
                            pendingShot = null;
                            try
                            {
                                byte[] rgba = renderer.GPU.ReadPixels(targets.Color);
                                byte[] png = PNGEncoder.Encode(rgba, targets.Color.Width, targets.Color.Height);
                                File.WriteAllBytes(shotPath, png);
                                Log($"script: wrote {shotPath}");
                            }
                            catch (Exception ex)
                            {
                                Log($"screenshot {shotPath}: {ex.Message}");
                            }
                        }
                    }
                    finally
                    {
                        photoTarget?.Dispose();
                        cleanCaptureTarget?.Dispose();
                    }

                    profiler.Mark("gpu wait");
                    profiler.EndFrame();
                    AppLog.RecordMainThreadFrame();
                    if (!firstFrameLogged)
                    {
                        firstFrameLogged = true;
                        AppLog.Info(FormattableString.Invariant(
                            $"First frame presented ({width}x{height}, pixelDensity={SDL_GetWindowPixelDensity(window):0.##}, uiScale={renderer.UIScale:0.##})."));
                    }

                    if (options.MuteCapture && options.Fps > 0)
                    {
                        long frameTicks = Math.Max(1L, (long)Math.Round(System.Diagnostics.Stopwatch.Frequency / (double)options.Fps));
                        long targetStamp = loopStamp + frameTicks;
                        while (true)
                        {
                            long now = System.Diagnostics.Stopwatch.GetTimestamp();
                            long rem = targetStamp - now;
                            if (rem <= 0)
                                break;
                            double remMs = rem * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                            if (remMs > 2.2)
                                Thread.Sleep(1);
                            else
                                Thread.SpinWait(64);
                        }
                    }
                }
                catch
                {
                    if (!commandSubmitted)
                    {
                        _ = SDL_SubmitGPUCommandBuffer(command);
                    }

                    throw;
                }
            }
        }
        finally
        {
            hotReloader?.Dispose();
            AppLog.SetWindowLoopActive(false);
            if (live is not null)
            {
                live.WarpPointer = null;
            }

            try
            {
                DrainFramesInFlight();
            }
            finally
            {
                try { activeRecorder?.Dispose(); }
                catch (Exception ex) when (gpuFailed) { AppLog.Warn($"Recorder cleanup after GPU failure: {ex.Message}"); }
                targets?.Dispose();
                if (claimed)
                    SDL_ReleaseWindowFromGPUDevice(device, window);
                SDL_DestroyWindow(window);
            }
        }
    }

    private static void ApplyEnvironmentTuning(LotRenderer renderer, Options options)
    {
        if (ParseFloatList(Environment.GetEnvironmentVariable("SIMS_SDL_AMBIENT")) is { Count: >= 8 } ambientValues)
        {
            renderer.SunOverride = new Vector3(ambientValues[5], ambientValues[6], ambientValues[7]);
        }

        renderer.AmbientDebug = int.TryParse(
            Environment.GetEnvironmentVariable("SIMS_SDL_AMBIENT_DEBUG"),
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out int ambientDebug)
            ? ambientDebug
            : 0;

        if (options.Png is not null)
        {
            renderer.TimeOverrideSeconds = 0f;
        }
    }

    private static List<float>? ParseFloatList(string? raw)
    {
        if (raw is null)
        {
            return null;
        }

        var values = new List<float>();
        foreach (string part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                values.Add(parsed);
            }
        }

        return values;
    }

    private static void TryLoadWindowIcon(nint window, string workspace)
    {
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "sims1-icon.png"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources", "sims1-icon.png")),
            Path.Combine(workspace, "sims1-icon.png"),
            Path.Combine(workspace, "dist", "sims1-icon.png"),
        ];

        string? iconPath = candidates.FirstOrDefault(File.Exists);
        if (iconPath is null)
        {
            return;
        }

        try
        {
            byte[] pngBytes = File.ReadAllBytes(iconPath);
            StbImageSharp.ImageResult decoded = StbImageSharp.ImageResult.FromMemory(
                pngBytes,
                StbImageSharp.ColorComponents.RedGreenBlueAlpha);
            if (decoded.Width <= 0 || decoded.Height <= 0)
            {
                return;
            }

            int srcRowBytes = decoded.Width * 4;
            if (decoded.Data.Length < srcRowBytes * decoded.Height)
            {
                return;
            }

            (byte[] iconRgba, int iconWidth, int iconHeight) = PrepareWindowIconPixels(
                decoded.Data,
                decoded.Width,
                decoded.Height,
                OperatingSystem.IsMacOS());
            int rowBytes = iconWidth * 4;

            SDL_Surface* surface = SDL_CreateSurface(iconWidth, iconHeight, SDL_PIXELFORMAT_RGBA32);
            if (surface == null)
            {
                return;
            }

            try
            {
                if (surface->pixels == nint.Zero || surface->pitch < rowBytes)
                {
                    return;
                }

                byte* dstBase = (byte*)surface->pixels;
                for (int row = 0; row < iconHeight; row++)
                {
                    iconRgba.AsSpan(row * rowBytes, rowBytes)
                        .CopyTo(new Span<byte>(dstBase + row * surface->pitch, rowBytes));
                }

                _ = SDL_SetWindowIcon(window, surface);
            }
            finally
            {
                SDL_DestroySurface(surface);
            }
        }
        catch (Exception ex)
        {
            Log($"window icon: {ex.Message}");
        }
    }

    internal static (byte[] Pixels, int Width, int Height) PrepareWindowIconPixels(
        byte[] rgba,
        int width,
        int height,
        bool isMacOs)
    {
        if (!isMacOs || width <= 0 || height <= 0 || rgba.Length < width * height * 4)
        {
            return (rgba, width, height);
        }

        const double MacOsDockContentRatio = 824.0 / 1024.0;
        (int minX, int minY, int maxX, int maxY) = MeasureAlphaBounds(rgba, width, height, minAlpha: 128);
        if (maxX < minX || maxY < minY)
        {
            (minX, minY, maxX, maxY) = MeasureAlphaBounds(rgba, width, height, minAlpha: 9);
        }

        if (maxX < minX || maxY < minY)
        {
            return (rgba, width, height);
        }

        int contentWidth = maxX - minX + 1;
        int contentHeight = maxY - minY + 1;
        int contentSpan = Math.Max(contentWidth, contentHeight);
        int sourceSpan = Math.Max(width, height);
        if (contentSpan <= sourceSpan * (MacOsDockContentRatio + 0.02))
        {
            return (rgba, width, height);
        }

        int canvasSize = Math.Max(sourceSpan, (int)Math.Round(contentSpan / MacOsDockContentRatio));
        if ((canvasSize & 1) != (contentSpan & 1))
        {
            canvasSize++;
        }

        int dstOriginX = ((canvasSize - contentWidth) / 2) - minX;
        int dstOriginY = ((canvasSize - contentHeight) / 2) - minY;
        int shadowOffsetY = Math.Max(1, (int)Math.Round(canvasSize * (6.0 / 512.0)));
        int blurRadius = Math.Max(1, (int)Math.Round(canvasSize * (10.0 / 512.0)));

        float[] shadow = new float[canvasSize * canvasSize];
        float[] scratch = new float[canvasSize * canvasSize];
        for (int sy = 0; sy < height; sy++)
        {
            int dy = sy + dstOriginY + shadowOffsetY;
            if ((uint)dy >= (uint)canvasSize)
            {
                continue;
            }

            int srcRow = sy * width * 4;
            int dstRow = dy * canvasSize;
            for (int sx = 0; sx < width; sx++)
            {
                int dx = sx + dstOriginX;
                if ((uint)dx < (uint)canvasSize)
                {
                    shadow[dstRow + dx] = rgba[srcRow + (sx * 4) + 3] / 255f;
                }
            }
        }

        for (int pass = 0; pass < 3; pass++)
        {
            BoxBlur1D(shadow, scratch, canvasSize, blurRadius, horizontal: true);
            BoxBlur1D(scratch, shadow, canvasSize, blurRadius, horizontal: false);
        }

        byte[] output = new byte[canvasSize * canvasSize * 4];
        const float ShadowOpacity = 0.30f;
        for (int y = 0; y < canvasSize; y++)
        {
            int sy = y - dstOriginY;
            for (int x = 0; x < canvasSize; x++)
            {
                int sx = x - dstOriginX;
                byte sr = 0;
                byte sg = 0;
                byte sb = 0;
                float srcA = 0f;
                if ((uint)sx < (uint)width && (uint)sy < (uint)height)
                {
                    int si = ((sy * width) + sx) * 4;
                    sr = rgba[si];
                    sg = rgba[si + 1];
                    sb = rgba[si + 2];
                    srcA = rgba[si + 3] / 255f;
                }

                float shadowA = shadow[(y * canvasSize) + x] * ShadowOpacity;
                float outA = srcA + (shadowA * (1f - srcA));
                int di = ((y * canvasSize) + x) * 4;
                if (outA <= (0.5f / 255f))
                {
                    continue;
                }

                if (srcA >= 1f)
                {
                    output[di] = sr;
                    output[di + 1] = sg;
                    output[di + 2] = sb;
                    output[di + 3] = 255;
                    continue;
                }

                float fgScale = srcA / outA;
                output[di] = (byte)Math.Clamp((int)MathF.Round(sr * fgScale), 0, 255);
                output[di + 1] = (byte)Math.Clamp((int)MathF.Round(sg * fgScale), 0, 255);
                output[di + 2] = (byte)Math.Clamp((int)MathF.Round(sb * fgScale), 0, 255);
                output[di + 3] = (byte)Math.Clamp((int)MathF.Round(outA * 255f), 0, 255);
            }
        }

        return (output, canvasSize, canvasSize);
    }

    private static (int MinX, int MinY, int MaxX, int MaxY) MeasureAlphaBounds(
        byte[] rgba,
        int width,
        int height,
        byte minAlpha)
    {
        int minX = width;
        int minY = height;
        int maxX = -1;
        int maxY = -1;
        for (int y = 0; y < height; y++)
        {
            int rowOffset = y * width * 4;
            for (int x = 0; x < width; x++)
            {
                if (rgba[rowOffset + (x * 4) + 3] >= minAlpha)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        return (minX, minY, maxX, maxY);
    }

    private static void BoxBlur1D(float[] src, float[] dst, int size, int radius, bool horizontal)
    {
        float invDiameter = 1f / ((radius * 2) + 1);
        for (int outer = 0; outer < size; outer++)
        {
            float sum = 0f;
            for (int k = -radius; k <= radius; k++)
            {
                int clamped = Math.Clamp(k, 0, size - 1);
                sum += horizontal ? src[(outer * size) + clamped] : src[(clamped * size) + outer];
            }

            for (int inner = 0; inner < size; inner++)
            {
                if (horizontal)
                {
                    dst[(outer * size) + inner] = sum * invDiameter;
                }
                else
                {
                    dst[(inner * size) + outer] = sum * invDiameter;
                }

                int removeIdx = Math.Clamp(inner - radius, 0, size - 1);
                int addIdx = Math.Clamp(inner + radius + 1, 0, size - 1);
                sum += horizontal
                    ? src[(outer * size) + addIdx] - src[(outer * size) + removeIdx]
                    : src[(addIdx * size) + outer] - src[(removeIdx * size) + outer];
            }
        }
    }

    private static void WriteStdoutLine(ReadOnlySpan<byte> payload)
    {
        Stream stdout = Console.OpenStandardOutput();
        stdout.Write(payload);
        stdout.WriteByte(10);
        stdout.Flush();
    }

    private static StartupPreScan PreScanStartupFlags(string[]? args)
    {
        bool help = false;
        bool packCommand = false;
        bool automated = false;
        string? workspace = null;
        string? dataRoot = null;
        string? logFile = Environment.GetEnvironmentVariable("SIMS_LOG_FILE");
        if (string.IsNullOrWhiteSpace(logFile))
        {
            logFile = null;
        }

        if (args is null)
        {
            return new StartupPreScan(help, packCommand, automated, workspace, dataRoot, logFile);
        }

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--help":
                case "-h":
                    help = true;
                    break;
                case "--script":
                case "--png":
                case "--record-manifest":
                    automated = true;
                    i++;
                    break;
                case "--pack-report":
                case "--validate-packs":
                case "--list-plugins":
                case "--ui-studio":
                    packCommand = true;
                    automated = true;
                    break;
                case "--mount":
                case "--trust-plugin":
                case "--revoke-plugin":
                case "--allocate-object-guid":
                case "--reserve-object-guid":
                    packCommand = true;
                    automated = true;
                    i++;
                    break;
                case "--workspace":
                    if (i + 1 < args.Length)
                    {
                        try
                        {
                            workspace = Path.TrimEndingDirectorySeparator(Path.GetFullPath(args[++i]));
                        }
                        catch
                        {
                        }
                    }
                    break;
                case "--data-root":
                    if (i + 1 < args.Length)
                    {
                        try
                        {
                            dataRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(args[++i]));
                        }
                        catch
                        {
                        }
                    }
                    break;
                case "--log":
                    if (i + 1 < args.Length)
                    {
                        try
                        {
                            logFile = Path.GetFullPath(args[++i]);
                        }
                        catch
                        {
                        }
                    }
                    break;
                case "--scene":
                case "--width":
                case "--height":
                case "--scale":
                case "--house":
                case "--game":
                case "--profile":
                case "--neighborhood":
                case "--speed":
                case "--packs":
                case "--pack-id":
                case "--zoom":
                case "--gpu-driver":
                case "--language":
                case "--video":
                case "--fps":
                    i++;
                    break;
            }
        }

        return new StartupPreScan(help, packCommand, automated, workspace, dataRoot, logFile);
    }

    internal static LiveController.Key? MapLiveKey(uint key, ushort mods = 0) => key switch
    {
        SDLK_ESCAPE => new LiveController.Key.Escape(),
        SDLK_RETURN or SDLK_KP_ENTER => new LiveController.Key.Enter(),
        SDLK_BACKSPACE => new LiveController.Key.Backspace(),
        SDLK_DELETE => new LiveController.Key.Delete(),
        SDLK_KP_PERIOD when (mods & SDL_KMOD_NUM) == 0 => new LiveController.Key.Delete(),
        SDLK_TAB => new LiveController.Key.Tab(),
        SDLK_LEFT => new LiveController.Key.Left(),
        SDLK_RIGHT => new LiveController.Key.Right(),
        SDLK_UP => new LiveController.Key.Up(),
        SDLK_DOWN => new LiveController.Key.Down(),
        SDLK_PAGEUP => new LiveController.Key.PageUp(),
        SDLK_PAGEDOWN => new LiveController.Key.PageDown(),
        SDLK_HOME => new LiveController.Key.Home(),
        SDLK_END => new LiveController.Key.End(),
        SDLK_F1 => new LiveController.Key.Function(1),
        SDLK_F2 => new LiveController.Key.Function(2),
        SDLK_F3 => new LiveController.Key.Function(3),
        SDLK_F4 => new LiveController.Key.Function(4),
        SDLK_F5 => new LiveController.Key.Function(5),
        SDLK_KP_0 => new LiveController.Key.Character("0"),
        SDLK_KP_1 => new LiveController.Key.Character("1"),
        SDLK_KP_2 => new LiveController.Key.Character("2"),
        SDLK_KP_3 => new LiveController.Key.Character("3"),
        SDLK_KP_PLUS => new LiveController.Key.Character("+"),
        SDLK_KP_MINUS => new LiveController.Key.Character("-"),
        SDLK_SPACE => new LiveController.Key.Character(" "),
        >= 0x21u and < 0x7Fu => new LiveController.Key.Character(char.ToLowerInvariant((char)key).ToString()),
        _ => null,
    };

    private const double BackgroundFrameSeconds = 1.0 / 30.0;

    private static bool IsBackgroundWindow(nint window)
    {
        ulong flags = SDL_GetWindowFlags(window);
        return (flags & SDL_WINDOW_OCCLUDED) != 0 || (flags & SDL_WINDOW_INPUT_FOCUS) == 0;
    }

    internal static bool IsToggleFullscreenShortcut(uint key, ushort mods)
    {
        if (key is not (SDLK_RETURN or SDLK_KP_ENTER))
        {
            return false;
        }

        bool leftAltOnly = (mods & SDL_KMOD_LALT) != 0 && (mods & (SDL_KMOD_CTRL | SDL_KMOD_SHIFT | SDL_KMOD_GUI)) == 0;
        bool rightAlt = (mods & SDL_KMOD_RALT) != 0 && (mods & (SDL_KMOD_SHIFT | SDL_KMOD_GUI)) == 0;
        return leftAltOnly || rightAlt;
    }

    private static float EffectiveDisplayScale(nint window)
    {
        float density = SDL_GetWindowPixelDensity(window);
        uint display = SDL_GetDisplayForWindow(window);
        if (display == 0)
        {
            display = SDL_GetPrimaryDisplay();
        }
        float contentScale = display != 0 ? SDL_GetDisplayContentScale(display) : 1f;
        return MathF.Max(1f, MathF.Max(density, contentScale));
    }

    private static void SetBorderlessFullscreen(nint window, bool targetFullscreen)
    {
        bool wasFullscreen = (SDL_GetWindowFlags(window) & SDL_WINDOW_FULLSCREEN) != 0;
        if (wasFullscreen == targetFullscreen)
        {
            return;
        }

        if (targetFullscreen)
        {
            // Null display mode selects borderless desktop fullscreen rather than exclusive mode switching.
            _ = SDL_SetWindowFullscreenMode(window, nint.Zero);
        }

        if (!SDL_SetWindowFullscreen(window, targetFullscreen))
        {
            AppLog.Warn($"Borderless fullscreen toggle to {(targetFullscreen ? "on" : "off")} failed: {SDL_GetError()}");
        }
        else
        {
            AppLog.Info($"Borderless fullscreen {(targetFullscreen ? "enabled" : "disabled")}.");
        }
    }

    private static bool IsRevealLogsShortcut(uint key, ushort mods) =>
        (key is 'l' or 'L')
        && (mods & (SDL_KMOD_CTRL | SDL_KMOD_GUI)) != 0
        && (mods & SDL_KMOD_SHIFT) != 0;

    private static bool IsReloadShadersShortcut(uint key, ushort mods) =>
        (key is 'r' or 'R')
        && (mods & (SDL_KMOD_CTRL | SDL_KMOD_GUI)) != 0
        && (mods & SDL_KMOD_SHIFT) != 0;

    private static bool ShouldEnableShaderHotReload(Options options, string workspace, InputScript? script)
    {
        if (options.ShaderHotReload is { } explicitFlag)
            return explicitFlag;

        string? env = Environment.GetEnvironmentVariable("SIMS_SHADER_HOT_RELOAD");
        if (string.Equals(env, "1", StringComparison.Ordinal) || string.Equals(env, "true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.Equals(env, "0", StringComparison.Ordinal) || string.Equals(env, "false", StringComparison.OrdinalIgnoreCase))
            return false;

        return script is null
            && options.Png is null
            && options.PackCommand is null
            && !InstallLocator.IsStandaloneDistribution(workspace);
    }

    private static void RevealLogsFromShortcut()
    {
        AppLog.Info("User triggered Reveal Logs hotkey (Ctrl/Cmd+Shift+L).");
        AppLog.Flush();
        AppLog.RevealLogInFileManager(AppLog.CurrentLogPath, AppLog.CurrentLogsDirectory);
    }

    private static void InstallProcessExceptionHandlers()
    {
        if (Interlocked.Exchange(ref _exceptionHandlersInstalled, 1) != 0)
        {
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += static (_, eventArgs) =>
        {
            if (eventArgs.ExceptionObject is Exception ex)
            {
                AppLog.Fatal($"AppDomain.UnhandledException (isTerminating={eventArgs.IsTerminating})", ex);
                ShowFatalCrashDialogIfInteractive(ex);
            }
            else
            {
                AppLog.Error($"AppDomain.UnhandledException (isTerminating={eventArgs.IsTerminating}): {eventArgs.ExceptionObject}");
                AppLog.Flush();
            }
        };

        TaskScheduler.UnobservedTaskException += static (_, eventArgs) =>
        {
            AppLog.Warn($"UnobservedTaskException: {eventArgs.Exception}");
        };
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SdlLogCallback(nint userdata, int category, int priority, byte* message)
    {
        if (message == null)
        {
            return;
        }

        try
        {
            string? text = Marshal.PtrToStringUTF8((nint)message);
            if (!string.IsNullOrWhiteSpace(text))
            {
                AppLog.WriteSdl(category, priority, text);
            }
        }
        catch
        {
        }
    }

    private static bool TryInstallSdlLogHook()
    {
        try
        {
            _defaultSdlLogFunction = SDL_GetDefaultLogOutputFunction();
            SDL_SetLogOutputFunction(&SdlLogCallback, nint.Zero);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Could not install SDL log callback: {ex.Message}");
            return false;
        }
    }

    private static void RestoreSdlLogHook()
    {
        try
        {
            SDL_SetLogOutputFunction(_defaultSdlLogFunction, nint.Zero);
        }
        catch
        {
        }
    }

    private static void ShowFatalCrashDialogIfInteractive(Exception ex)
    {
        if (!_interactiveCrashDialogEnabled)
        {
            return;
        }

        if (Interlocked.Exchange(ref _crashDialogShown, 1) != 0)
        {
            return;
        }

        AppLog.Flush();
        string? logPath = AppLog.CurrentLogPath;
        string? logsDir = AppLog.CurrentLogsDirectory;
        const string title = "Plumbob Engine — Crash Report";
        string logSection = !string.IsNullOrEmpty(logPath)
            ? $"\n\nLog file saved to:\n{logPath}"
            : string.Empty;
        string message = $"Plumbob Engine encountered an unexpected error and had to close.\n\n{ex.GetType().Name}: {ex.Message}{logSection}";

        AppLog.BeginModalWait("Crash report dialog");
        try
        {
            try
            {
                if (!string.IsNullOrEmpty(logsDir) && Directory.Exists(logsDir))
                {
                    if (ShowCrashMessageBoxWithLogsButton(title, message))
                    {
                        AppLog.RevealLogInFileManager(logPath, logsDir);
                    }

                    return;
                }

                _ = SDL_ShowSimpleMessageBox(SDL_MESSAGEBOX_ERROR, title, message, nint.Zero);
                return;
            }
            catch
            {
            }

            if (OperatingSystem.IsWindows())
            {
                try
                {
                    _ = MessageBoxW(nint.Zero, message, title, 0x00000010u);
                }
                catch
                {
                }
            }
        }
        finally
        {
            AppLog.EndModalWait();
        }
    }

    private static bool ShowCrashMessageBoxWithLogsButton(string title, string message)
    {
        nint titlePtr = Marshal.StringToCoTaskMemUTF8(title);
        nint messagePtr = Marshal.StringToCoTaskMemUTF8(message);
        nint closePtr = Marshal.StringToCoTaskMemUTF8("Close");
        nint openLogsPtr = Marshal.StringToCoTaskMemUTF8("Open Logs");
        try
        {
            var buttons = new SDL_MessageBoxButtonData[2];
            buttons[0] = new SDL_MessageBoxButtonData
            {
                flags = SDL_MESSAGEBOX_BUTTON_ESCAPEKEY_DEFAULT,
                buttonID = 0,
                text = closePtr,
            };
            buttons[1] = new SDL_MessageBoxButtonData
            {
                flags = SDL_MESSAGEBOX_BUTTON_RETURNKEY_DEFAULT,
                buttonID = 1,
                text = openLogsPtr,
            };

            fixed (SDL_MessageBoxButtonData* buttonsPtr = buttons)
            {
                var data = new SDL_MessageBoxData
                {
                    flags = SDL_MESSAGEBOX_ERROR,
                    window = nint.Zero,
                    title = titlePtr,
                    message = messagePtr,
                    numbuttons = buttons.Length,
                    buttons = (nint)buttonsPtr,
                    colorScheme = nint.Zero,
                };
                return SDL_ShowMessageBox(in data, out int choice) && choice == 1;
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(titlePtr);
            Marshal.FreeCoTaskMem(messagePtr);
            Marshal.FreeCoTaskMem(closePtr);
            Marshal.FreeCoTaskMem(openLogsPtr);
        }
    }

    private static void Log(string message) => Console.Error.WriteLine($"SimsSDL: {message}");
}
