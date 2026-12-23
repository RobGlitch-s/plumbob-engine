using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Part = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

public sealed partial class OriginalOptionsPanelOverlay
{
    private const string ClockLabel = "Use 24-hour time format";
    private const string Automatic = "Automatic";
    private ClassicScrollbar? _languageArrow;
    private CGPoint _playPointer;
    private int _languageCursor;
    internal bool LanguageMenuOpen { get; private set; }
    private bool LanguagePage => CurrentPage == Page.Play && PlaySubpage == 2;
    private static CGRect LanguageField(CGSize canvas) => new(569, canvas.Height - 74, 207, 22);
    private static CGRect TimeField(CGSize canvas) => new(465, canvas.Height - 33, 250, 20);
    private static CGRect LanguageList(CGSize canvas) => new(462, LanguageField(canvas).Y - 211, 320, 211);
    private static CGRect LanguageRow(int code, CGSize canvas)
    {
        var menu = LanguageList(canvas);
        if (code == 0) return new(menu.X + 8, menu.Y + 6, 304, 18);
        return new(menu.X + 8 + (code - 1) / 10 * 152, menu.Y + 24 + (code - 1) % 10 * 18, 152, 18);
    }

    private static string LanguageName(int code) => InstalledGameLanguage.ForCode(code)?.Name ?? Automatic;

    private void AddLanguageControls(List<(string Label, CGRect Rect)> controls, CGSize canvas)
    {
        if (LanguageMenuOpen)
        {
            for (int i = 0; i <= InstalledGameLanguage.Choices.Count; i++)
                controls.Add((LanguageName(i), LanguageRow(i, canvas)));
            return;
        }
        controls.Add(("Language", LanguageField(canvas)));
        controls.Add((ClockLabel, TimeField(canvas)));
    }

    internal bool ClickPlaySetting(CGPoint point, CGSize canvas, out PlayOptionsState? updated)
    {
        updated = null;
        if (NeedsPage)
        {
            foreach (var (percent, rect) in DecayChoices(canvas))
            {
                if (!rect.Contains(point)) continue;
                if (percent != PlayOptions.NeedsDecayPercent)
                    updated = PlayOptions with { NeedsDecayPercent = percent };
                return true;
            }
            return false;
        }
        if (!LanguagePage) return false;
        if (LanguageMenuOpen)
        {
            LanguageMenuOpen = false;
            for (int i = 0; i <= InstalledGameLanguage.Choices.Count; i++)
                if (LanguageRow(i, canvas).Contains(point)) updated = PlayOptions with { Language = i };
            return true;
        }
        if (LanguageField(canvas).Contains(point))
        {
            LanguageMenuOpen = true;
            _languageCursor = PlayOptions.Language;
            return true;
        }
        if (!TimeField(canvas).Contains(point)) return false;
        updated = PlayOptions with { Use24HourTime = !(PlayOptions.Use24HourTime ?? _strings.Use24HourTime) };
        return true;
    }

    internal PlayOptionsState? LanguageKey(LiveController.Key key)
    {
        if (key is LiveController.Key.Escape or LiveController.Key.Enter)
        {
            LanguageMenuOpen = false;
            return key is LiveController.Key.Enter ? PlayOptions with { Language = _languageCursor } : null;
        }
        _languageCursor = Math.Clamp(key switch
        {
            LiveController.Key.Down => _languageCursor + 1,
            LiveController.Key.Up => _languageCursor - 1,
            LiveController.Key.Left => _languageCursor - 10,
            LiveController.Key.Right => _languageCursor + 10,
            LiveController.Key.Home => 0,
            LiveController.Key.End => InstalledGameLanguage.Choices.Count,
            _ => _languageCursor
        }, 0, InstalledGameLanguage.Choices.Count);
        return null;
    }

    private void DrawLanguage(List<Part> parts, CGSize canvas, Image checkbox)
    {
        void Label(Image image, double x, double y) =>
            parts.Add(new(image, new CGRect(x, Math.Floor(y - image.Size.Height / 2), image.Size.Width, image.Size.Height)));

        var field = LanguageField(canvas);
        bool lit = field.Contains(_playPointer) || LanguageMenuOpen;
        EnsurePluginLabel("Language");
        Label(_pluginItemLabels["Language"], 465, field.MidY);
        parts.Add(new(GetRecessedWell((int)field.Width, (int)field.Height), field));
        _languageArrow ??= new(new SimsBitmap(_content.Read(ClassicScrollbar.Resource)));
        var arrow = _languageArrow.Cell(LanguageMenuOpen ? 0 : lit ? 5 : 4, standalone: true);
        parts.Add(new(arrow, new CGRect(field.MaxX - ClassicScrollbar.ScrollbarReservedWidth, field.Y + 1,
            ClassicScrollbar.ScrollbarWidth, ClassicScrollbar.ScrollbarButtonHeight)));
        string current = LanguageName(PlayOptions.Language);
        Label(GetUIScaleValueLabel(current, lit), field.X + 6, field.MidY);
        Label(GetUIScaleHintLabel("Restart Plumbob Engine to change languages."), 465, field.MaxY + 9);

        var clock = TimeField(canvas);
        bool hover = !LanguageMenuOpen && clock.Contains(_playPointer);
        parts.Add(ClassicUi.Toggle(checkbox, new CGRect(clock.X, clock.Y, 20, 20),
            PlayOptions.Use24HourTime ?? _strings.Use24HourTime, hover, false));
        EnsurePluginLabel(ClockLabel);
        Label((hover ? _pluginItemHoverLabels : _pluginItemLabels)[ClockLabel], clock.X + 26, clock.MidY);

        if (!LanguageMenuOpen) return;
        ClassicUi.DrawPopupFrame(_popupTiles, LanguageList(canvas), parts.Add);
        for (int i = 0; i <= InstalledGameLanguage.Choices.Count; i++)
        {
            var row = LanguageRow(i, canvas);
            string name = LanguageName(i);
            var label = i == PlayOptions.Language ? GetSubpageTitleImage(name) : GetUIScaleValueLabel(name, i == _languageCursor);
            Label(label, row.X + 3, row.MidY);
        }
    }
}
