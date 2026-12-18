using System.Collections.Concurrent;

namespace SimsSimulation;

// Onde ficam os jogos salvos originais (as pastas UserData, UserData2, ...) de uma instalação do The Sims.
//
// - Complete Collection / versões em disco: dentro da própria pasta do jogo.
// - The Sims Legacy Collection (Steam ou EA app): na pasta "Jogos Salvos" do usuário do Windows,
//   em Saved Games\Electronic Arts\The Sims 25. A pasta de instalação da Legacy também tem pastas UserData,
//   mas elas são só o modelo inicial que o jogo copia na primeira vez.
//
// Os modelos (TemplateCommunity, TemplateDowntown etc.) continuam vindo sempre da pasta do jogo.
// A variável de ambiente SIMS_SAVES_DIR permite apontar outra pasta manualmente.
public static class OriginalSaves
{
    private const string SteamLegacyManifest = "appmanifest_3314060.acf";
    private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.OrdinalIgnoreCase);

    // Devolve a pasta que contém as UserData originais do jogador para esta instalação.
    // Quando nada diferente é encontrado, devolve a própria pasta do jogo.
    public static string Root(string gameRoot)
    {
        if (string.IsNullOrWhiteSpace(gameRoot))
            return gameRoot;

        string key;
        try
        {
            key = Path.GetFullPath(gameRoot);
        }
        catch
        {
            return gameRoot;
        }

        return Cache.GetOrAdd(key, Resolve);
    }

    public static void ForgetCache() => Cache.Clear();

    private static string Resolve(string gameRoot)
    {
        string? overrideDir = Environment.GetEnvironmentVariable("SIMS_SAVES_DIR");
        if (!string.IsNullOrWhiteSpace(overrideDir) && HasNeighborhoods(overrideDir))
            return Path.GetFullPath(overrideDir);

        if (IsLegacyInstall(gameRoot) && LegacySavedGamesDirectory() is { } saved && HasNeighborhoods(saved))
            return saved;

        return gameRoot;
    }

    // A pasta é da Legacy Collection se a Steam a registrou como app 3314060, ou se o caminho tem "Legacy".
    public static bool IsLegacyInstall(string gameRoot)
    {
        try
        {
            if (gameRoot.Contains("Legacy", StringComparison.OrdinalIgnoreCase))
                return true;

            DirectoryInfo? directory = new DirectoryInfo(gameRoot);
            for (int depth = 0; directory is not null && depth < 5; depth++, directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, SteamLegacyManifest)))
                    return true;
            }
        }
        catch
        {
        }

        return false;
    }

    // %USERPROFILE%\Saved Games\Electronic Arts\The Sims 25 (respeita a pasta "Jogos Salvos" se ela tiver sido movida).
    public static string? LegacySavedGamesDirectory()
    {
        foreach (string savedGames in SavedGamesCandidates())
        {
            string candidate = Path.Combine(savedGames, "Electronic Arts", "The Sims 25");
            if (Directory.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static IEnumerable<string> SavedGamesCandidates()
    {
        if (OperatingSystem.IsWindows())
        {
            string? fromRegistry = null;
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders");
                if (key?.GetValue("{4C5C32FF-BB9D-43b0-B5B4-2D72E54EAAA4}") is string value && value.Length > 0)
                    fromRegistry = Environment.ExpandEnvironmentVariables(value);
            }
            catch
            {
            }

            if (!string.IsNullOrWhiteSpace(fromRegistry))
                yield return fromRegistry;
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home))
            yield return Path.Combine(home, "Saved Games");
    }

    private static bool HasNeighborhoods(string root)
    {
        try
        {
            if (!Directory.Exists(root))
                return false;

            foreach (string directory in Directory.EnumerateDirectories(root, "UserData*"))
            {
                if (Neighborhoods.Number(Path.GetFileName(directory)) is not null &&
                    File.Exists(Path.Combine(directory, "Neighborhood.iff")))
                {
                    return true;
                }
            }
        }
        catch
        {
        }

        return false;
    }
}
