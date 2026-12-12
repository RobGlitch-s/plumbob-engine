using System.Text.Json;
using SimsEngine.World;

namespace SimsSDL;

internal sealed partial class LiveController
{
    private string? _foundationQuoteKey;
    private string? _foundationQuoteRequest;
    private string? _foundationQuoteRequestKey;
    private (string Key, Dictionary<string, object?> Payload)? _queuedFoundationQuote;
    private (string Key, int Charge, string? Refusal, bool Lowers)? _foundationQuote;
    private string? _foundationBrushKey;
    private bool _housePriceShown;
    private const string FoundationFloorRefusal = "Foundations go on the ground floor.";

    private Dictionary<string, object?> FoundationPayload(FloorBrushRectangle rectangle, FloorBrushSelection selection, bool deleting) =>
        new(StringComparer.Ordinal)
        {
            ["command"] = Ui.Build.FoundationBasement
                ? deleting ? "BASEMENT_ERASE" : "BASEMENT_RECT"
                : Ui.Build.FoundationHouse
                ? deleting ? "FOUNDATION_HOUSE_ERASE" : "FOUNDATION_HOUSE"
                : Ui.Build.FoundationSteps
                ? deleting ? "FOUNDATION_STEPS_ERASE" : "FOUNDATION_STEPS"
                : deleting ? "FOUNDATION_ERASE" : "FOUNDATION_RECT",
            ["x"] = rectangle.X,
            ["y"] = rectangle.Y,
            ["level"] = Renderer.ViewLevel,
            ["x2"] = Ui.Build.FoundationHouse ? 0 : rectangle.Width,
            ["y2"] = Ui.Build.FoundationHouse ? 0 : rectangle.Height,
            ["pattern"] = (int)(Ui.Build.SelectedItem?.Id ?? LotFoundation.DefaultPattern),
            ["height"] = Ui.Build.FoundationHeight,
            ["style"] = (int)selection.Style,
            ["half"] = selection.Half,
        };

    private void UpdateFoundationPreview(FloorBrushRectangle rectangle, FloorBrushSelection selection, bool deleting)
    {
        Dictionary<string, object?> payload = FoundationPayload(rectangle, selection, deleting);
        string key = JsonSerializer.Serialize(payload);
        if (key != _foundationQuoteKey)
        {
            _foundationQuoteKey = key;
            SendFoundationQuote(key, payload);
        }

        (string Key, int Charge, string? Refusal, bool Lowers)? quote = _foundationQuote;
        string? reason = Ui.Build.FoundationBasement ? BasementRefusalText(quote?.Refusal) : FoundationRefusalText(quote?.Refusal);
        string? price = quote?.Charge switch
        {
            > 0 and var cost => OriginalUIStrings.Simoleons(cost),
            < 0 and var refund => "+" + OriginalUIStrings.Simoleons(-refund),
            _ => null,
        };
        if (price is not null && quote?.Lowers == true)
        {
            price += ". Everything standing on it comes down to the ground.";
        }

        if (_floorStroke is not null)
        {
            ShowBuildRefusal(reason ?? price);
        }
        else if (Ui.Build.FoundationHouse)
        {
            string? shown = reason is null && quote?.Key == key ? price : null;
            if (shown is not null || _housePriceShown)
            {
                ShowBuildRefusal(shown);
            }

            _housePriceShown = shown is not null;
        }

        string brushKey = $"{key}:{reason is not null}";
        if (brushKey == _foundationBrushKey && _floorBrush is not null)
        {
            return;
        }

        try
        {
            if (deleting || Ui.Build.FoundationSteps || Ui.Build.FoundationHouse || Ui.Build.FoundationBasement)
            {
                Renderer.UpdateFloorBrush(selection, deleting: deleting || reason is not null);
            }
            else
            {
                Renderer.UpdateFoundationBrush(rectangle, Ui.Build.FoundationHeight * LotFoundation.UnitHeight, reason is not null);
            }

            _floorBrush = selection;
            _floorBrushDeleting = deleting;
            _floorBrushTexture = null;
            _foundationBrushKey = brushKey;
        }
        catch (Exception error)
        {
            Log($"Foundation brush: {error}");
        }
    }

    private void SendFoundationQuote(string key, Dictionary<string, object?> payload)
    {
        if (_foundationQuoteRequest is not null)
        {
            _queuedFoundationQuote = (key, payload);
            return;
        }

        _queuedFoundationQuote = null;
        _foundationQuoteRequestKey = key;
        _foundationQuoteRequest = Send("foundationPreview", payload);
    }

    private void FoundationQuoteAnswered(string id, bool ok, IReadOnlyDictionary<string, JsonElement> evt)
    {
        if (id != _foundationQuoteRequest)
        {
            return;
        }

        _foundationQuoteRequest = null;
        if (ok && _foundationQuoteRequestKey is { } key && evt.JsonDict("result") is { } result)
        {
            _foundationQuote = (key, result.JsonInt("charge") ?? 0, result.JsonString("refused"), result.JsonBool("lowers") ?? false);
        }

        if (_queuedFoundationQuote is { } queued)
        {
            _queuedFoundationQuote = null;
            SendFoundationQuote(queued.Key, queued.Payload);
        }
        else if (IsFoundationTool && Pointer is { } pointer)
        {
            UpdateFloorPreview(pointer);
        }
    }

    private void ForgetFoundationQuote()
    {
        _foundationQuoteKey = null;
        _foundationQuote = null;
        _foundationBrushKey = null;
    }
}
