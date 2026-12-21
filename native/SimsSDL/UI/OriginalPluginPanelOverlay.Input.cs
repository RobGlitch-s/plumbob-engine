using Element = SimsSDL.Core.PanelDescription.Element;
using Kind = SimsSDL.Core.PanelDescription.Kind;

namespace SimsSDL.UI;

public sealed partial class OriginalPluginPanelOverlay
{
    private readonly ClassicUi _ui;
    private Element? _editing;
    private Element? _slider;
    private double _fraction;
    private readonly SingleLineEditor _input;
    private readonly SingleLineEditor? _nameInput;
    private readonly ClassicUi? _nameUi;
    private readonly ClassicUi? _searchUi;
    private readonly SingleLineEditor? _searchInput;
    private SingleLineEditor Editor => _editing?.Kind == Kind.NameField ? _nameInput!
        : _editing?.Resource == "plumbob:search" ? _searchInput! : _input;
    private static CGRect TextBounds(Element field, CGRect area) => field.Kind == Kind.NameField
        ? SimsVectorUiKit.CreationWells.NameText(area)
        : field.Resource == "plumbob:search" ? ClassicUi.SearchText(area) : area.InsetBy(9, 0);
    internal bool Editing => _editing is not null;
    internal bool Dragging => _slider is not null || _scrollDrag is not null || Editing && Editor.Dragging;
    internal event Action<string, string>? Changed;

    private string Value(Element element) => _values.GetValueOrDefault(element.Binding!, "");
    private bool Checked(Element element) => Value(element) is "1" || string.Equals(Value(element), "true", StringComparison.OrdinalIgnoreCase);

    internal void PreviewSelection(Element item, int anchor, int caret)
    {
        _editing = item;
        Editor.Reset(Value(item));
        Editor.Select(anchor, caret);
    }

    internal void Insert(string text)
    {
        if (Editing && text.Length != 0) Editor.Insert(text);
    }

    private void Commit()
    {
        if (_editing is not { } field) return;
        string value = Editor.Text;
        Editor.CancelDrag();
        _editing = null;
        if (value != Value(field)) Changed?.Invoke(field.Action!, value);
    }

    internal bool EditKey(LiveController.Key key, bool extend = false, bool shortcut = false)
    {
        if (key is LiveController.Key.Tab)
        {
            var fields = Description.Elements.Where(e => e.Kind is Kind.Input or Kind.NameField || e.Options != null).ToArray();
            if (fields.Length == 0) return false;
            int index = Array.IndexOf(fields, _editing ?? _choiceFocus);
            int next = extend ? (Math.Max(0, index) + fields.Length - 1) % fields.Length : (index + 1) % fields.Length;
            Commit();
            _dropdown = null;
            _choiceFocus = null;
            if (fields[next].Kind is Kind.Input or Kind.NameField)
            {
                _editing = fields[next];
                Editor.Reset(Value(_editing));
            }
            else FocusChoice(fields[next], true);
            return true;
        }
        if (!Editing) return ChoiceKey(key);
        switch (key)
        {
            case LiveController.Key.Escape: Editor.CancelDrag(); _editing = null; break;
            case LiveController.Key.Enter: Commit(); break;
            default: Editor.Handle(key, extend, shortcut); break;
        }
        return true;
    }

    internal bool BeginInput(CGPoint local, CGSize canvas, bool extend = false)
    {
        if (_dropdown is { } open) return PressChoice(open, local, canvas);
        _choiceFocus = null;
        var item = ControlAt(local, canvas);
        if (item != _editing) Commit();
        if (item?.Options != null) return PressChoice(item, local, canvas);
        switch (item?.Kind)
        {
            case Kind.NameField:
            case Kind.Input:
                if (!Editing)
                {
                    _editing = item;
                    Editor.Reset(Value(item));
                    Editor.Select(0, 0);
                    extend = false;
                }
                else if (item.Resource == "plumbob:search" && ClassicUi.SearchClear(ElementRect(item, canvas)).Contains(local))
                {
                    if (Editor.Text.Length == 0) Commit();
                    else Editor.Reset("");
                    return true;
                }
                Editor.Press(local.X, TextBounds(item, ElementRect(item, canvas)), extend);
                return true;
            case Kind.Checkbox:
                Changed?.Invoke(item.Action!, Checked(item) ? "false" : "true");
                return true;
            case Kind.Personality when item.Action != null:
                int points = PanelDescription.Points(item, _values);
                bool increase = HouseholdPersonalityEditor.Increasing(local.X - ElementRect(item, canvas).X, points);
                int next = Math.Clamp(points + (increase ? 1 : -1), 0, 10);
                if (points != next) Changed?.Invoke(item.Action!, next.ToString(CultureInfo.InvariantCulture));
                return true;
            case Kind.Slider:
                _slider = item;
                Slide(local, canvas, false);
                return true;
            default:
                return false;
        }
    }

    internal double SegmentWidth(CGRect area) => Math.Min(area.Width, _meter.Size.Width) / 4.0;

    internal void Slide(CGPoint local, CGSize canvas, bool release)
    {
        if (_editing is { } field && Editor.Dragging)
        {
            Editor.Drag(local.X, TextBounds(field, ElementRect(field, canvas)), release);
            return;
        }
        if (_scrollDrag is { } drag)
        {
            var view = ChoiceLayout(drag.Item, canvas);
            SetFirst(drag.Item, view, ClassicScrollbar.DragOffset(view.Bar, local.Y - drag.Offset, view.ButtonHeight, view.Maximum));
            if (release) _scrollDrag = null;
            return;
        }
        if (_slider is not { } item) return;
        var area = ElementRect(item, canvas);
        double segment = SegmentWidth(area);
        _fraction = Math.Clamp((local.X - area.X - segment * 0.5) / (area.Width - segment), 0, 1);
        if (!release) return;
        _slider = null;
        double min = item.Minimum ?? 0;
        double value = Math.Round(min + _fraction * ((item.Maximum ?? 100) - min));
        Changed?.Invoke(item.Action!, value.ToString(CultureInfo.InvariantCulture));
    }
}
