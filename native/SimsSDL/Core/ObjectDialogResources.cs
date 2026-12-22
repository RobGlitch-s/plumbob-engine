using SimsEngine.Formats;
using SimsNative.Plugins;

namespace SimsSDL.Core;

public sealed partial class GameContent
{
    internal IffFile ReadDialogObject(int expansion, string file)
    {
        if (expansion is < 0 or > 7) throw new ContentError("Unknown expansion");
        string folder = expansion == 1 ? "ExpansionPack" : $"ExpansionPack{expansion}";
        string path = expansion == 0 ? "GameData/Objects/Objects.far" : $"{folder}/{folder}.far";
        var archive = FarArchive.Open(DiskPath(path) ?? throw new ContentError($"Missing {path}"));
        var entry = archive.Entries.FirstOrDefault(e => e.Name.Equals(file, StringComparison.OrdinalIgnoreCase))
            ?? throw new ContentError($"Missing {file} in {path}");
        return new IffFile(archive.Read(entry), file);
    }

    internal OriginalDialogOverlay CreateBiography(string text, OriginalUIStrings strings, SimsBitmapFont font, UIDevice device)
    {
        var model = GameDialog.LocalPrompt("bio-" + Guid.NewGuid().ToString("N"), "", "", 3,
            strings.OkButton(), strings.CancelButton(), null) with { Biography = true };
        var dialog = new OriginalDialogOverlay(model, font, device, this);
        dialog.UpdateText(text.ReplaceLineEndings("\n"));
        return dialog;
    }

    internal static int PortraitScale(GameplayPanelState.Image? sheet, SimsBitmap? bitmap) =>
        sheet is { Columns: 3, Rows: 1 } && bitmap is { Width: 420, Height: 164 } ? 4 : sheet?.Scale ?? 1;

    internal OriginalDialogOverlay CreatePluginDialog(PanelDescription description, IReadOnlyDictionary<string, string> values,
        OriginalUIStrings strings, SimsBitmapFont font, UIDevice device, string? sceneDirectory = null)
    {
        var spec = description.NativeDialog ?? throw new ContentError("Missing dialog definition");
        var prompt = spec.Dialog!;
        if (spec.Biography is { } bio)
            return CreateBiography(bio.TextBinding is { } id && values.TryGetValue(id, out var initial)
                ? initial : bio.InitialText, strings, font, device);
        if (spec.Book is { } recipes)
        {
            byte mode = recipes.Kind switch { "childSpellbook" => 0, "spellbook" => 1, _ => 2 };
            var modelBook = GameDialog.LocalPrompt("book-" + Guid.NewGuid().ToString("N"), spec.Title, "",
                mode == 2 ? (byte)15 : (byte)12, strings.OkButton(), null, null) with { BookMode = mode };
            return new OriginalDialogOverlay(modelBook, font, device, this, recipes: recipes.Entries);
        }
        if (spec.PhoneBook is { } book)
        {
            int number = 0;
            GameDialog.PhoneBookContact Contact(PluginContact contact)
            {
                var face = PanelDescription.PortraitReference(contact.Id, values);
                return new(++number, contact.Name, face is { } f ? new GameplayPanelState.Image(f.File, f.Columns, f.Rows) : null);
            }
            var phone = GameDialog.LocalPrompt("phone-" + Guid.NewGuid().ToString("N"), spec.Title, "", 10,
                strings.PhoneBookCallButton(), strings.CancelButton(), null) with
            {
                PhoneBook = book.Families.Select((family, i) =>
                    new GameDialog.PhoneBookFamily(i + 1, family.Name, family.Contacts.Select(Contact).ToArray())).ToArray()
            };
            return new OriginalDialogOverlay(phone, font, device, this, sceneDirectory);
        }
        var resource = spec.Resource;
        var file = resource is null ? null : ReadDialogObject(resource.Expansion, resource.File);
        var table = file?.Find(ResourceType.Str, 301);
        var entries = file is not null && table is not null
            ? StringTable.Read(file, table).ForLanguage((byte)Language.Code) : null;
        string ReadString(ushort index) => entries is not null && index > 0 && index <= entries.Count ? entries[index - 1]
            : throw new ContentError($"Missing dialog string {index} in {resource?.File}");
        string Resolve(string? key, string fallback, ushort index = 0) =>
            key is not null && values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
                ? value : index == 0 ? fallback : ReadString(index);

        string title = Resolve(description.TitleBinding, spec.Title, resource?.Title ?? 0);
        string message = Resolve(prompt.MessageBinding, prompt.Message, resource?.Message ?? 0);
        string token = "plugin-" + Guid.NewGuid().ToString("N");
        string? Cancel(bool show) => show ? strings.CancelButton() : null;
        GameDialog Choice(PluginChoice choice)
        {
            var buttons = choice.Buttons;
            string? Caption(int i) => i >= buttons.Length ? null : Resolve(buttons[i].Binding,
                buttons[i].Text ?? strings.CancelButton(), buttons[i].StringIndex);
            return GameDialog.LocalPrompt(token, title, message, (byte)(buttons.Length - 1), Caption(0), Caption(1), Caption(2))
                with { CustomChoices = true };
        }

        var model = prompt switch
        {
            PluginChoice choice => Choice(choice),
            PluginConfirmation c => GameDialog.LocalPrompt(token, title, message, (byte)(c.IncludeCancel ? 2 : 1),
                strings.YesButton(), strings.NoButton(), Cancel(c.IncludeCancel)),
            PluginTextEntry e => GameDialog.LocalPrompt(token, title, message, 3,
                strings.OkButton(), Cancel(e.IncludeCancel), null),
            _ => GameDialog.LocalFeedback(token, title, message, strings.OkButton())
        };

        SimsBitmap? image = null;
        if (resource is { Bitmap: > 0 })
        {
            var chunk = file!.Find(ResourceType.Bmp, resource.Bitmap)
                ?? throw new ContentError($"Missing dialog picture {resource.Bitmap} in {resource.File}");
            image = new SimsBitmap(chunk.Data.ToArray());
        }
        else if (spec.Illustration is { } path)
        {
            image = new SimsBitmap(Read(path));
        }
        else if (spec.PortraitBinding is { } binding)
        {
            if (sceneDirectory is not null && PanelDescription.PortraitReference(binding, values) is { } face)
            {
                var sheet = new GameplayPanelState.Image(face.File, face.Columns, face.Rows);
                image = GameDialog.ReadBitmap(sheet, sceneDirectory);
                model = model with { Image = sheet with { Scale = PortraitScale(sheet, image) } };
            }
            else
            {
                image = new SimsBitmap(Read("UIGraphics/cpanel/Buttons/UnknownFace.bmp"));
                model = model with { PlaceholderPortrait = true };
            }
        }
        if (image is { Width: > 512 } or { Height: > 512 })
            throw new ContentError("Dialog illustrations are limited to 512 by 512 pixels");
        var overlay = new OriginalDialogOverlay(model, font, device, this, illustration: image);
        if (prompt is PluginTextEntry entry)
            overlay.UpdateText(entry.TextBinding is { } key && values.TryGetValue(key, out var text)
                ? ClassicUi.Append("", text, 64).Replace("\u2028", "").Replace("\u2029", "") : entry.InitialText);
        return overlay;
    }
}
