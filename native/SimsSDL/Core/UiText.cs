using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace SimsSDL.Core;

// Tradução dos textos próprios do Plumbob Engine (menus novos, opções, pacotes).
// Os textos do jogo original já vêm traduzidos dos arquivos do jogo; aqui só entram
// os que estão escritos em inglês no código do motor.
//
// As traduções ficam em lang/<idioma>.json, ao lado do SimsSDL.exe, por exemplo lang/pt-BR.json:
// {
//   "strings":  { "Texto em inglês": "Texto traduzido", ... },
//   "patterns": [ { "match": "^Day (\\d+)$", "replace": "Dia $1" }, ... ]
// }
// O arquivo pode ser editado sem recompilar o motor.
public static class UiText
{
    private static readonly object Gate = new();
    private static Dictionary<string, string> _strings = new(StringComparer.Ordinal);
    private static List<(Regex Match, string Replace)> _patterns = [];
    private static HashSet<string> _translatedValues = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.Ordinal);
    private static volatile bool _enabled;
    private static int _activeCode = -1;

    public static bool Enabled => _enabled;

    private static string? FileNameFor(int languageCode) => languageCode switch
    {
        14 => "pt-BR.json",
        3 => "fr.json",
        4 => "de.json",
        5 => "it.json",
        6 => "es.json",
        _ => null,
    };

    // Chamado quando o idioma do jogo é conhecido (GameContent). Pode ser chamado mais de uma vez.
    public static void Activate(int languageCode)
    {
        lock (Gate)
        {
            if (_activeCode == languageCode)
                return;
            _activeCode = languageCode;
            Cache.Clear();
            _enabled = false;
            _strings = new Dictionary<string, string>(StringComparer.Ordinal);
            _patterns = [];
            _translatedValues = new HashSet<string>(StringComparer.Ordinal);

            if (FileNameFor(languageCode) is not { } fileName)
                return;

            string path = Path.Combine(AppContext.BaseDirectory, "lang", fileName);
            if (!File.Exists(path))
                return;

            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
                {
                    CommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true,
                });

                if (document.RootElement.TryGetProperty("strings", out var strings) && strings.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in strings.EnumerateObject())
                    {
                        if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { Length: > 0 } value)
                        {
                            _strings[property.Name] = value;
                            _translatedValues.Add(value);
                        }
                    }
                }

                if (document.RootElement.TryGetProperty("patterns", out var patterns) && patterns.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in patterns.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object ||
                            !item.TryGetProperty("match", out var match) || match.GetString() is not { Length: > 0 } matchText ||
                            !item.TryGetProperty("replace", out var replace) || replace.GetString() is not { } replaceText)
                        {
                            continue;
                        }

                        try
                        {
                            _patterns.Add((new Regex(matchText, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)), replaceText));
                        }
                        catch (ArgumentException)
                        {
                            // Padrão inválido no arquivo: ignora só esse.
                        }
                    }
                }

                _enabled = _strings.Count > 0 || _patterns.Count > 0;
            }
            catch
            {
                _enabled = false;
            }
        }
    }

    public static string T(string text)
    {
        if (!_enabled || string.IsNullOrEmpty(text))
            return text;

        if (Cache.TryGetValue(text, out var cached))
            return cached;

        string result = Lookup(text);
        if (Cache.Count > 20000)
            Cache.Clear();
        Cache[text] = result;
        return result;
    }

    private static string Lookup(string text)
    {
        // Texto que já é uma tradução não é traduzido de novo.
        if (_translatedValues.Contains(text))
            return text;

        if (_strings.TryGetValue(text, out var exact))
            return exact;

        // Mantém espaços nas pontas (ex.: " mode") e tenta de novo sem eles.
        string trimmed = text.Trim();
        if (trimmed.Length != text.Length && trimmed.Length > 0 && _strings.TryGetValue(trimmed, out var inner))
        {
            int lead = text.Length - text.TrimStart().Length;
            int trail = text.Length - text.TrimEnd().Length;
            return text[..lead] + inner + text[(text.Length - trail)..];
        }

        foreach (var (match, replace) in _patterns)
        {
            try
            {
                if (match.IsMatch(text))
                {
                    string replaced = match.Replace(text, replace);
                    return TranslateTokens(replaced);
                }
            }
            catch (RegexMatchTimeoutException)
            {
            }
        }

        return text;
    }

    // Depois de um padrão, traduz os pedaços marcados como {{texto}} (eles também podem usar padrões).
    private static string TranslateTokens(string text)
    {
        int start = text.IndexOf("{{", StringComparison.Ordinal);
        if (start < 0)
            return text;

        var builder = new StringBuilder(text.Length);
        int position = 0;
        while (start >= 0)
        {
            int end = text.IndexOf("}}", start + 2, StringComparison.Ordinal);
            if (end < 0)
                break;
            builder.Append(text, position, start - position);
            string token = text[(start + 2)..end];
            builder.Append(T(token));
            position = end + 2;
            start = text.IndexOf("{{", position, StringComparison.Ordinal);
        }
        builder.Append(text, position, text.Length - position);
        return builder.ToString();
    }
}
