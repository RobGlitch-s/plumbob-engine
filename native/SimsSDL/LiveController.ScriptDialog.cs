using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSDL;

internal sealed partial class LiveController
{
    internal void ScriptObjectDialog(int expansion, string fileName, ushort tree, int index)
    {
        if (Ui.GameDialog is not null) throw new ContentError("Another dialog is already open");
        var file = Content.ReadDialogObject(expansion, fileName);
        var chunk = file.Find(ResourceType.Bhav, tree) ?? throw new ContentError($"Missing BHAV {tree}");
        var instruction = Bhav.Read(file, chunk).Instructions[index];
        if ((instruction.Opcode & 0x7fff) != 0x24 || instruction.Operand[5] > 3 || instruction.Operand[7] is not (0 or 2))
            throw new ContentError("Expected a standalone text dialog instruction");
        var world = new SimulationWorld
        {
            Language = (byte)Content.Language.Code,
            UiTextFile = new IffFile(Content.Read("GameData/UIText.iff"), "UIText.iff")
        };
        var fields = Objd.Read(file, file.OfType(ResourceType.Objd).First()).Fields;
        var definition = new short[XObject.DefinitionCount];
        for (int i = 0; i < Math.Min(fields.Count, definition.Length); i++)
            definition[i] = unchecked((short)fields[i]);
        var owner = world.Add(new XObject(1, definition));
        var frame = new StackFrame(0, [], []) { Table = new BehaviorScope(file, file, null) };
        DialogPrimitive.Execute(new TreeContext(world, owner, frame), instruction.Operand);
        var record = world.DialogRecords.Single();
        var dialog = GameDialog.LocalPrompt(record.Token, record.Title, record.Message, record.Kind,
            record.Yes, record.No, record.Cancel);
        Ui.GameDialog = new OriginalDialogOverlay(dialog, Ui.Font, Ui.Device, Content);
        _localDialogToken = record.Token;
        _localDialogResponse = null;
    }
}
