namespace SimsSimulation;

internal sealed class StockFinishes
{
    internal int Count => paints.Length;
    internal static int ObjectCount => Items.Count;
    private static readonly Dictionary<uint, StockFinishes> Items = Create();
    private readonly UInt128[] paints;
    internal int[] Slots { get; }
    internal int[] Swatches { get; }
    internal int[]? Accents { get; }

    internal static StockFinishes? Find(uint guid) => Items.GetValueOrDefault(guid);
    internal UInt128 Paint(int choice) => paints[choice - 1];

    private StockFinishes(params (int Slot, string[] Names)[] materials)
    {
        paints = new UInt128[materials[0].Names.Length];
        if (Count is < 1 or > 4) throw new InvalidOperationException("Invalid stock finish count.");
        Slots = materials.Select(m => m.Slot).ToArray();
        if (Slots.Distinct().Count() != Slots.Length || Slots.Any(slot => slot is < 0 or >= 15))
            throw new InvalidOperationException("Invalid stock material selection.");
        foreach (var (slot, names) in materials)
        {
            var indices = Array.ConvertAll(names, FinishPalette.Named);
            if (indices.Length != Count || indices.Any(i => i < 0 || i >= FinishPalette.Colours.Length - 1))
                throw new InvalidOperationException($"Invalid stock finish set {string.Join(", ", names)}.");
            if (slot == Slots[0]) Swatches = indices;
            else Accents ??= indices;
            for (int i = 0; i < Count; i++)
                paints[i] = MaterialFinish.Paint(paints[i], FinishPalette.Colours[indices[i]].Rgb, slot);
        }
        if (Swatches == null || Swatches.Distinct().Count() != Count)
            throw new InvalidOperationException("Expected distinct stock finishes.");
    }

    private static Dictionary<uint, StockFinishes> Create()
    {
        var items = new Dictionary<uint, StockFinishes>();
        void Register(StockFinishes set, params ReadOnlySpan<uint> guids)
        {
            foreach (uint guid in guids) items.Add(guid, set);
        }

        void Add(int slot, string[] names, params ReadOnlySpan<uint> guids) =>
            Register(new((slot, names)), guids);

        Add(0, ["Deep pine", "Pale honey", "Deep berry"], 0x81c7a5e0);
        Register(new(
            (1, ["Ivory", "Rich denim", "Deep berry"]),
            (0, ["Light honey", "Light honey", "Light honey"])), 0xbc4b7a23);
        Register(new(
            (2, ["Deep cherry", "Light ivory", "Deep denim"]),
            (0, ["Deep cocoa", "Honey", "Stone"]),
            (4, ["Walnut", "Light honey", "Rich sky"])), 0x17579980);
        Register(new(
            (1, ["Soft pine", "Light honey", "Soft rose"]),
            (0, ["Stone", "Deep cocoa", "Rich sky"])), 0x3089d8d2);
        Register(new(
            (0, ["Deep cocoa", "Deep jade", "Deep denim"]),
            (1, ["Deep brick", "Deep brick", "Deep brick"]),
            (2, ["Soft ivory", "Soft ivory", "Soft ivory"])), 0x6593d291);
        Register(new(
            (0, ["Soft denim", "Deep indigo", "Soft teal"]),
            (4, ["Bright berry", "Plum", "Light honey"]),
            (7, ["Light honey", "Soft orchid", "Light apricot"])), 0x663eaffc);
        Register(new(
            (0, ["Rich jade", "Deep denim", "Rich honey"]),
            (3, ["Bright apricot", "Bright apricot", "Bright apricot"]),
            (1, ["Light ivory", "Light ivory", "Light ivory"])), 0xbc4b1c4f);
        Register(new(
            (0, ["Ivory", "Deep pine", "Deep rose"]),
            (1, ["Light honey", "Walnut", "Deep stone"]),
            (5, ["Bright ivory", "Bright pine", "Bright rose"]),
            (3, ["Bright grey", "Rich stone", "Deep stone"]),
            (4, ["Bright grey", "Rich stone", "Deep stone"])), 0x82e04c5b);
        Register(new(
            (0, ["Dark denim", "Dark fern", "Deep indigo"]),
            (3, ["Chestnut", "Chestnut", "Chestnut"]),
            (1, ["Light ivory", "Light ivory", "Light ivory"])), 0xf784f104);
        Register(new(
            (0, ["Rich berry", "Light ivory", "Rich sky"]),
            (1, ["Deep pine", "Deep pine", "Deep pine"]),
            (3, ["Rich brick", "Rich brick", "Rich brick"]),
            (2, ["Light ivory", "Light ivory", "Light ivory"]),
            (4, ["Rich berry", "Light ivory", "Rich sky"])), 0xc8331445);
        Register(new(
            (0, ["Soft pine", "Light honey", "Deep berry"]),
            (1, ["Chestnut", "Chestnut", "Walnut"]),
            (2, ["Soft pine", "Soft ivory", "Rose"])), 0xd4bf28f3);
        Add(0, ["Rich stone", "Light ivory", "Deep denim"], 0x0e82c943);
        Register(new(
            (0, ["Sky", "Rich pine", "Rich rose"]),
            (3, ["Light honey", "Light honey", "Light honey"]),
            (1, ["Bright sky", "Soft pine", "Soft rose"])), 0x81179ab3);
        Register(new(
            (1, ["Amber", "Olive", "Berry"]),
            (2, ["Soft honey", "Soft olive", "Soft rose"]),
            (3, ["Bright ivory", "Soft pine", "Soft rose"])), 0x738a419a);
        Register(new(
            (0, ["Deep denim", "Bright pine", "Deep berry"]),
            (1, ["Pale honey", "Pale honey", "Pale honey"])), 0xdcb5a769);
        Register(new(
            (0, ["Deep rose", "Bright pine", "Soft ivory"]),
            (1, ["Walnut", "Light ivory", "Deep stone"]),
            (4, ["Walnut", "Light ivory", "Deep stone"]),
            (5, ["Bright rose", "Soft olive", "Khaki"])), 0xd73d1f82);
        Add(0, ["Light ivory", "Walnut", "Deep pine"], 0x7cb11019);
        Add(0, ["Stone", "Deep cocoa", "Soft honey"], 0x8c9e33c9);
        Add(0, ["Soft ivory", "Deep cocoa", "Khaki"], 0x099a621e);
        Add(2, ["Rich sky", "Rich pine", "Honey"], 0xdc046a4c);
        Register(new(
            (1, ["Rich berry", "Soft jade", "Light honey"]),
            (0, ["Honey", "Honey", "Honey"])), 0x7280cbfc);
        Register(new(
            (1, ["Ivory", "Deep pine", "Rich denim"]),
            (0, ["Bright apricot", "Deep cocoa", "Light honey"])), 0x431d46c8, 0x3c71d2e9);
        Add(0, ["Light honey", "Soft jade", "Deep denim"], 0x228e96d2, 0xf5b89805);
        Add(0, ["Pale oak", "Deep grey", "Deep jade"], 0xcf000516);
        Add(2, ["Bright ivory", "Deep denim", "Rich brick"], 0xe0df7c0d);
        Register(new(
            (0, ["Deep denim", "Rich olive", "Light honey"]),
            (1, ["Deep cocoa", "Dark oak", "Walnut"])), 0x1584c383);
        Add(0, ["Dark stone", "Light ivory", "Rich sky"], 0x26bfbb29);
        Add(0, ["Deep denim", "Light honey", "Rich olive"], 0x645365da);
        Add(1, ["Deep denim", "Light ivory", "Rich olive"], 0x87c44d57);
        Add(0, ["Cherry", "Ivory", "Denim"], 0x66237c5d);
        Add(1, ["Ivory", "Deep berry", "Rich pine"], 0x6a3889f8);
        Add(0, ["Rich sky", "Rich brick", "Rich olive"], 0x6da8b998);
        Add(0, ["Soft sky", "Soft pine", "Deep cocoa"], 0x371e3b21);
        Add(0, ["Deep pine", "Dark sky", "Rich walnut"], 0xf86f37e4);
        Add(0, ["Honey", "Dark stone", "Bright stone"], 0x2fcd8a30);
        Add(0, ["Honey", "Walnut", "Soft stone"], 0xe6888167);
        Add(0, ["Walnut", "Light ivory", "Rich stone"], 0x42316f67);
        Add(0, ["Soft ivory", "Deep pine", "Deep berry"], 0x3e69a01d);
        Add(0, ["Dark stone", "Chestnut", "Deep pine"], 0xa08e0c14);
        Add(0, ["Light ivory", "Rich terracotta", "Rich olive"], 0x5d071f26);
        Add(1, ["Bright grey", "Deep cocoa", "Rich walnut"], 0x7e56b1be);
        Register(new(
            (0, ["Light ivory", "Bright walnut", "Teal"]),
            (3, ["Soft grey", "Light oak", "Soft jade"])), 0xbcab486a);
        Add(0, ["Soft stone", "Deep grey", "Stone"], 0x6ad59dd3);
        Add(0, ["Deep grey", "Grey", "Deep teal"], 0x17fd98f7);
        Register(new(
            (1, ["Light ivory", "Olive", "Rich rose"]),
            (0, ["Walnut", "Dark apricot", "Soft ivory"])), 0xe7938987);
        Add(0, ["Light ivory", "Deep cocoa", "Rich olive"], 0x25b82d98);
        Add(0, ["Light ivory", "Bright apricot", "Deep denim"], 0xae1daf72);
        Add(0, ["Soft ivory", "Deep rose", "Deep pine"], 0x6bf6d402);
        Add(0, ["White", "Dark stone", "Deep rose"], 0xd4588282);
        Add(0, ["Ivory", "Deep berry", "Deep grey"], 0xcaf38382);
        Register(new(
            (0, ["Light ivory", "Soft sky", "Rich oak"]),
            (1, ["Soft ivory", "Deep denim", "Deep cocoa"])), 0xe82917b6);
        Add(1, ["Light honey", "Rich olive", "Rich sky"], 0xfdef7fc2);
        Add(0, ["Khaki", "Soft stone", "Deep cocoa"], 0xa94c3259);
        Register(new(
            (0, ["Light oak", "Deep cocoa", "Deep stone"]),
            (1, ["Light honey", "Chestnut", "Stone"])), 0xd1180b2a);
        Add(0, ["Soft honey", "Deep cocoa", "Khaki"], 0x151d17ed);
        Add(1, ["Soft rose", "Bright jade", "Light honey"], 0xe9f11574);
        Register(new(
            (0, ["Rose", "Soft pine", "Denim"]),
            (1, ["Walnut", "Soft ivory", "Dark stone"])), 0xd97681db);
        Register(new(
            (0, ["Soft pine", "Soft walnut", "Soft sky"]),
            (1, ["Deep cocoa", "Walnut", "Dark stone"])), 0xc58b5c78);
        Register(new(
            (1, ["Deep sky", "Deep pine", "Khaki"]),
            (0, ["Light ivory", "Soft rose", "Soft ivory"]),
            (2, ["Walnut", "Honey", "Deep cocoa"])), 0xcbe53119);
        Add(1, ["Honey", "Deep pine", "Rich denim"], 0xeec5748a);
        Add(1, ["Light ivory", "Rich olive", "Deep berry"], 0x7c5e5c6d);
        Register(new(
            (0, ["Bright apricot", "Dark stone", "Stone"]),
            (1, ["Soft honey", "Deep denim", "Rich olive"])), 0x9985a06f);
        Register(new(
            (1, ["Deep pine", "Deep orchid", "Deep grey"]),
            (0, ["Walnut", "Dark cocoa", "Dark stone"])), 0x41fdd8d8);
        Register(new(
            (0, ["Light ivory", "Deep berry", "Deep pine"]),
            (1, ["Rich oak", "Walnut", "Walnut"])), 0x795e70b6);
        Add(3, ["Deep cocoa", "Soft honey", "Deep grey"], 0x82e0f146);
        Add(0, ["Dark stone", "Cocoa", "Rich stone"], 0x55bcbc04, 0xa9ec8419);
        Register(new(
            (0, ["Light ivory", "Rich sky", "Rich olive"]),
            (1, ["Chestnut", "Rich cocoa", "Deep cocoa"])), 0x8f01bdcb, 0xf15b8010);
        Register(new(
            (0, ["Deep cocoa", "Light honey", "Dark olive"]),
            (1, ["Rich cocoa", "Ivory", "Rich ivory"])), 0x144a7815);
        Add(0, ["Bright apricot", "Rich sky", "Rich pine"], 0x3eed16b1);
        Add(0, ["Teal", "Berry", "Rich denim"], 0x22920f55);
        Add(0, ["Deep cocoa", "Rich honey", "Soft ivory"], 0x99120547);
        Add(0, ["Light ivory", "Dark sky", "Dark cherry"], 0x0fbb8bf8);
        Add(0, ["Soft honey", "Rich brick", "Rich olive"], 0x6585d104);
        Add(0, ["Soft stone", "Aqua", "Cherry"], 0x0f8beda7, 0xfeac70dc);
        Add(0, ["Bright denim", "Amber", "Plum"], 0x24dad5c4, 0x823a9ee0);
        Add(0, ["Light sky", "Bright jade", "Violet"], 0x0924bc1f, 0xed8bea88);
        Register(new(
            (0, ["Light ivory", "Pine", "Deep berry"]),
            (1, ["Brick", "Pale honey", "Pale rose"])), 0xf79a89c2, 0x334f732f, 0x9f12673e);
        Add(1, ["Light ivory", "Rich cocoa", "Deep grey"], 0x34f7be98);
        Register(new(
            (1, ["Dark cherry", "Deep jade", "Dark cobalt"]),
            (0, ["Light ivory", "Light ivory", "Light ivory"]),
            (3, ["Deep cherry", "Rich teal", "Rich denim"])), 0x996de865);
        Add(0, ["Light ivory", "Soft violet", "Deep denim"], 0x994fb8f8);
        Add(0, ["Ivory", "Bright teal", "Chestnut"], 0x502367de);
        Add(0, ["Ivory", "Olive", "Rich walnut"], 0x601b0c9a);
        Add(0, ["Soft stone", "Khaki", "Deep grey"], 0xefb6a70c);
        Register(new(
            (1, ["Light honey", "Deep cobalt", "Deep plum"]),
            (0, ["Rich oak", "Rich oak", "Rich oak"])), 0xabfc4be9);
        Register(new(
            (1, ["Olive", "Deep denim", "Light honey"]),
            (0, ["Rich honey", "Deep stone", "Rich walnut"])), 0x7c21272e);
        Add(0, ["Deep cherry", "Deep aqua", "Deep cobalt"], 0xabfc34d3);
        Register(new(
            (0, ["Soft ivory", "Deep berry", "Deep jade"]),
            (1, ["Bright ivory", "Honey", "Bright ivory"])), 0xb6236b64, 0x328ed9e1);
        Add(1, ["Soft ivory", "Deep grey", "Berry"], 0x59c389bc);
        Add(0, ["Walnut", "Honey", "Dark stone"], 0x6cc079c2);
        Add(0, ["Ivory", "Deep cherry", "Rich denim"], 0x2796b726);
        Add(0, ["Deep grey", "Soft ivory", "Deep plum"], 0xc2f1a050);
        Add(0, ["Soft ivory", "Deep pine", "Rich denim"], 0xfe7b8edb);
        Add(0, ["Light ivory", "Rich pine", "Deep denim"], 0x12d9e6a3);
        Register(new(
            (0, ["Deep denim", "Deep pine", "Soft honey"]),
            (1, ["Deep cocoa", "Rich oak", "Rich walnut"])), 0xa1d6fe56);
        Add(2, ["Bright ivory", "Deep pine", "Rich sky"], 0x00c2b68f);
        Add(1, ["Bright ivory", "Soft pine", "Rich denim"], 0xd8bb3aa8);
        Add(0, ["Rich walnut", "Rich ivory", "Deep cocoa"], 0xc0e64804);
        Add(0, ["Rich walnut", "Soft ivory", "Deep brick"], 0x8c9350d2);
        Register(new(
            (1, ["Bright apricot", "Deep brick", "Dark stone"]),
            (0, ["Light ivory", "Deep brick", "Rich sky"])), 0xfaf6c024);
        Add(1, ["Deep cocoa", "Ivory", "Rich ivory"], 0x32f5a529);
        Add(0, ["Deep cocoa", "Light ivory", "Deep grey"], 0x2be7cbba);
        Register(new(
            (0, ["Deep sky", "Deep pine", "Khaki"]),
            (1, ["Light ivory", "Soft rose", "Soft ivory"]),
            (2, ["Walnut", "Honey", "Deep cocoa"])), 0x254233ad);
        Add(1, ["Ivory", "Deep cocoa", "Soft stone"], 0xfc55fe0a);
        Add(0, ["Grey", "Soft ivory", "Deep ivory"], 0xa4d8c299);
        Add(0, ["Dark walnut", "Rich oak", "Deep cocoa"], 0xc48f31a0);
        Register(new(
            (0, ["Rich sky", "Cocoa", "Rich rose"]),
            (1, ["Light stone", "Light honey", "Soft rose"])), 0x9be0e2bf, 0x4ef4ea16);
        Register(new(
            (3, ["Soft ivory", "Deep pine", "Deep berry"]),
            (4, ["Bright ivory", "Rich cocoa", "Rich cocoa"])), 0x7e97444a);
        Add(0, ["Light honey", "Bright cocoa", "Bright teal"], 0x87d00adc);
        Register(new(
            (0, ["Ivory", "Rich sky", "Deep berry"]),
            (1, ["Walnut", "Dark apricot", "Dark cocoa"])), 0x38232e50);
        Register(new(
            (0, ["Deep denim", "Bright ivory", "Bright cocoa"]),
            (1, ["Deep grey", "Cocoa", "Pale stone"])), 0x9082401f);
        Add(0, ["Deep sky", "Rich olive", "Light honey"], 0x0768a9cb);
        Add(0, ["Bright ivory", "Deep grey", "Soft olive"], 0xeeeb7597);
        Add(0, ["Soft ivory", "Deep pine", "Deep berry"], 0xad4d0d62, 0x5ede0bc4);
        Add(0, ["Deep jade", "Dark sky", "Rich cocoa"], 0x9b3cdd30);
        Register(new(
            (0, ["Light ivory", "Deep pine", "Deep denim"]),
            (1, ["Rich oak", "Chestnut", "Dark cocoa"])), 0x66548be0);
        Add(0, ["Ivory", "Dark stone", "Deep aqua"], 0xb99d5c6e);
        Add(0, ["Light honey", "Rich pine", "Deep cocoa"], 0xf4e5edc9);
        Register(new(
            (1, ["Terracotta", "Stone", "Soft sky"]),
            (0, ["Pale stone", "Pale stone", "Pale stone"])), 0x2e9fdca5);
        Register(new(
            (1, ["Rich sky", "Olive", "Deep rose"]),
            (2, ["Pale stone", "Soft honey", "Silver"])), 0xddbb7f1d);
        Register(new(
            (0, ["Rich walnut", "Rich honey", "Rich grey"]),
            (1, ["Pale walnut", "Pale honey", "Silver"])), 0xe94250e9);
        Register(new(
            (0, ["Rich oak", "Grey", "Light oak"]),
            (2, ["Rich pine", "Rich denim", "Brick"]),
            (1, ["Light ivory", "Light sky", "Light ivory"])), 0x3c30cb5d);
        Add(1, ["Ivory", "Teal", "Deep grey"], 0x96a5928b);
        Register(new(
            (0, ["Bright apricot", "Deep cocoa", "Light ivory"]),
            (2, ["Light ivory", "Deep pine", "Rich sky"])), 0xfc650ed2);
        Add(0, ["Ivory", "Deep cocoa", "Deep pine"], 0xa5b9515a);
        Register(new(
            (0, ["Bright apricot", "Deep brick", "Deep grey"]),
            (1, ["Silver", "Silver", "Silver"])), 0x998eeb44);
        Register(new(
            (0, ["Bright ivory", "Rich brick", "Deep grey"]),
            (1, ["Silver", "Silver", "Silver"])), 0xa2f0f11e);
        Add(0, ["Light honey", "Deep cocoa", "Deep grey"], 0x36113a6d);
        Add(0, ["Soft honey", "Rich oak", "Deep cocoa"], 0x4c446f39);
        Add(0, ["Bright ivory", "Deep teal", "Rich walnut"], 0x77d9944d);
        Add(0, ["Chestnut", "Deep cocoa", "Honey"], 0xb11b0d00);
        Add(0, ["Rich ivory", "Deep brick", "Deep pine"], 0xa562e989);
        Add(0, ["Light honey", "Rich walnut", "Khaki"], 0xe999932c);
        Add(0, ["Light honey", "Rich walnut", "Deep cocoa"], 0xf61d92e8);
        Add(0, ["Soft honey", "Deep cocoa", "Soft pine"], 0x0d192399);
        Add(0, ["Light honey", "Deep cocoa", "Deep grey"], 0x68c11912);
        Add(0, ["Soft ivory", "Deep cocoa", "Rich stone"], 0xc8ebdd42);
        Add(0, ["Pale oak", "Deep cocoa", "Light pine"], 0xd84d39ce);
        Add(0, ["Light honey", "Deep cocoa", "Soft pine"], 0xffbb3b82);
        Add(0, ["Soft honey", "Walnut", "Rich olive"], 0x5cdc712f);
        Register(new(
            (0, ["Light sky", "Deep cocoa", "Ivory"]),
            (1, ["Deep denim", "Walnut", "Deep denim"]),
            (2, ["Light sky", "Ivory", "Ivory"]),
            (3, ["Deep denim", "Ivory", "Deep denim"])), 0x1dff3cab);
        Add(0, ["Soft ivory", "Cocoa", "Deep cocoa"], 0x3658d1aa);
        Add(0, ["Bright apricot", "Rich ivory", "Deep cocoa"], 0xcc944729);
        Add(0, ["Bright ivory", "Khaki", "Rich ivory"], 0xea71c9dc);
        Register(new(
            (0, ["Light jade", "Ivory", "Rich sky"]),
            (2, ["Deep cocoa", "Deep denim", "Soft pine"])), 0x2ab64a1d);
        Register(new(
            (0, ["Pale oak", "Bright ivory", "Rich grey"]),
            (1, ["Deep cocoa", "Khaki", "Deep stone"])), 0x3480731c);
        Register(new(
            (1, ["Soft jade", "Pale lime", "Rich grey"]),
            (0, ["Honey", "Bright ivory", "Deep cocoa"])), 0x8bd70015);
        Register(new(
            (1, ["Light oak", "Rich oak", "Deep brick"]),
            (3, ["Light oak", "Rich oak", "Deep brick"])), 0x47e917c4, 0x73d6180d);
        Register(new(
            (1, ["Pale oak", "Deep denim", "Walnut"]),
            (0, ["Soft stone", "Soft denim", "Soft ivory"])), 0x91767a36);
        Register(new(
            (2, ["Light ivory", "Deep grey", "Rich cocoa"]),
            (1, ["Cobalt", "Honey", "Rich violet"]),
            (0, ["Pale honey", "Deep grey", "Cocoa"])), 0x1bbdb732);
        Register(new(
            (0, ["Pale honey", "Rich stone", "Rich grey"]),
            (1, ["Rich ivory", "Deep pine", "Deep cocoa"])), 0xf3f43ce9);
        Add(0, ["Soft honey", "Rich walnut", "Deep cocoa"], 0xcf62b688);
        Add(0, ["Ivory", "Deep grey", "Bright teal"], 0xe0e2da61, 0x0aec8c97);
        Register(new(
            (1, ["Bright apricot", "Deep brick", "Deep cocoa"]),
            (0, ["Light ivory", "Rich pine", "Rich cocoa"])), 0xe0f3926b);
        Add(1, ["Soft honey", "Rich walnut", "Deep cocoa"], 0x4a8ae8fb);
        Register(new(
            (1, ["Light stone", "Bright apricot", "Light ivory"]),
            (0, ["Soft grey", "Light honey", "Dark stone"])), 0xa1755ff7);
        Register(new(
            (1, ["Rich pine", "Rich cocoa", "Deep denim"]),
            (0, ["Light honey", "Deep berry", "Deep denim"])), 0xe5c378c5);
        Register(new(
            (0, ["Pale oak", "Bright sky", "Soft rose"]),
            (1, ["Light ivory", "Rich sky", "Rich rose"]),
            (2, ["Soft ivory", "Rich sky", "Rich rose"])), 0xa46aed33);
        Add(0, ["Rich grey", "Rich olive", "Rich cocoa"], 0x801f7235);
        Add(0, ["Light ivory", "Rich sky", "Deep rose"], 0xae12c97a);
        Add(0, ["Light honey", "Soft sky", "Deep grey"], 0xae5c99e7);
        Add(0, ["Light honey", "Soft olive", "Rich cocoa"], 0x4c443fa4);
        Register(new(
            (1, ["Light ivory", "Rich cocoa", "Bright sky"]),
            (0, ["Pale oak", "Deep pine", "Pale stone"])), 0x4c442733);
        Register(new(
            (1, ["Light ivory", "Rich walnut", "Rich grey"]),
            (0, ["Light ivory", "Deep brick", "Dark stone"])), 0x6106a1a7);
        Add(0, ["Bright ivory", "Deep stone", "Rich walnut"], 0x25ba0090);
        Add(1, ["Light ivory", "Rich cocoa", "Soft pine"], 0x7b6c8c63);
        Register(new(
            (1, ["Light ivory", "Bright teal", "Deep rose"]),
            (0, ["Pale oak", "Rich teal", "Deep grey"])), 0xd5a34f0f);
        Add(0, ["Light ivory", "Stone", "Rich teal"], 0x9f3a38b9);
        Register(new(
            (0, ["Pale honey", "Deep rose", "Bright sky"]),
            (1, ["Rich cocoa", "Dark stone", "Light ivory"])), 0xaaf447d6);
        Add(0, ["Soft honey", "Dark oak", "Soft stone"], 0xd9a73952);
        Add(0, ["Light honey", "Deep cocoa", "Pale oak"], 0xe93c8663);
        Add(1, ["Pale oak", "Rich walnut", "Grey"], 0xa90a7d01);
        Add(0, ["Pale oak", "Rich oak", "Deep cocoa"], 0xeb6c0a92);
        Register(new(
            (0, ["Pale honey", "Soft jade", "Rich rose"]),
            (1, ["Honey", "Honey", "Honey"])), 0x4a21d3a7);
        Add(3, ["Bright ivory", "Deep cocoa", "Stone"], 0x294439e2);
        Add(0, ["Pale honey", "Soft grey", "Soft cocoa"], 0x5a5cda09);
        Add(1, ["Light apricot", "Deep grey", "Light pine"], 0xc1b6da6a);
        Add(0, ["Bright ivory", "Rich stone", "Rich walnut"], 0xd3a28b82);
        Add(0, ["Bright ivory", "Deep grey", "Rich walnut"], 0x921fda07);
        Add(0, ["Pale honey", "Rich denim", "Bright rose"], 0xcda8d70a);
        Add(0, ["Pale oak", "Rich grey", "Deep rose"], 0x1ad5b840, 0x9cb1bb9b);
        Add(0, ["Light ivory", "Rich grey", "Soft teal"], 0x7f283620);
        Register(new(
            (0, ["Soft grey", "Deep jade", "Cocoa"]),
            (1, ["Dark apricot", "Dark apricot", "Dark oak"])), 0xf3b82ddf);
        Register(new(
            (1, ["White", "Deep jade", "Rich cocoa"]),
            (0, ["Rich ivory", "Dark stone", "Bright apricot"])), 0xd9ae1ae5);
        Register(new(
            (0, ["Deep grey", "Rich cocoa", "Rich grey"]),
            (1, ["Soft honey", "Soft honey", "Light stone"])), 0x391e258e);
        Add(0, ["Bright ivory", "Dark cocoa", "Rich stone"], 0x0133d442);
        Register(new(
            (1, ["Bright ivory", "Rich ivory", "Khaki"]),
            (2, ["Light honey", "Deep rose", "Bright sky"])), 0xab101956);
        Add(0, ["Bright apricot", "Walnut", "Rich stone"], 0x9c59140e);
        Add(0, ["Bright ivory", "Deep stone", "Walnut"], 0x3742732c);
        Add(0, ["Bright ivory", "Walnut", "Deep grey"], 0x88417fac);
        Add(1, ["Bright ivory", "Deep cocoa", "Rich stone"], 0xba7e8047);
        Add(0, ["Light ivory", "Deep jade", "Deep grey"], 0xefbdcfbf);
        Add(0, ["White", "Sky", "Deep berry"], 0x74d93e95);
        Add(0, ["Rich ivory", "Bright teal", "Deep grey"], 0x1cc44f98);
        Add(0, ["Light sky", "Rich grey", "Khaki"], 0xdb70dbc1);
        Register(new(
            (0, ["Pale oak", "Bright apricot", "Deep cocoa"]),
            (1, ["Rich jade", "Deep rose", "Dark stone"])), 0xa072951f);
        Add(1, ["Soft ivory", "Rich brick", "Deep cocoa"], 0x0a02f059);
        Add(0, ["Soft honey", "Rich oak", "Rich olive"], 0x1d8e6e89);
        Add(0, ["Soft ivory", "Deep cocoa", "Khaki"], 0x2bd867fe);
        Add(0, ["Light honey", "Rich ivory", "Khaki"], 0x0125da9d);
        Add(0, ["Light ivory", "Soft cocoa", "Soft jade"], 0x048567b7);
        Add(0, ["Rich honey", "Deep cocoa", "Deep grey"], 0xe163b26c);
        Add(0, ["Honey", "Rich walnut", "Deep grey"], 0x0a87e8cf);
        Add(0, ["Pale oak", "Rich sky", "Deep pine"], 0x7939d97d);
        Add(0, ["Soft honey", "Rich oak", "Olive"], 0x01259297);
        Add(0, ["Soft ivory", "Walnut", "Rich olive"], 0xbb1bcf68);
        Register(new(
            (0, ["Bright apricot", "Deep cocoa", "Light ivory"]),
            (1, ["Soft honey", "Khaki", "Bright sky"])), 0x3e6fda2f);
        Add(0, ["Light honey", "Walnut", "Deep grey"], 0x02f04067);
        Register(new(
            (1, ["Rich oak", "Deep cocoa", "Deep brick"]),
            (0, ["Light ivory", "Deep sky", "Deep stone"])), 0x2b357eba);
        Add(0, ["Soft honey", "Deep cocoa", "Rich stone"], 0x99e0a9b1);
        Add(1, ["Rich sky", "Walnut", "Soft honey"], 0xcb6e77ab);
        Add(0, ["White", "Rich denim", "Deep cherry"], 0xd95f52ef);
        Register(new(
            (2, ["Bright apricot", "Olive", "Rich sky"]),
            (0, ["Rich oak", "Rich olive", "Soft denim"])), 0xe14bfa66);
        Register(new(
            (3, ["Rich jade", "Soft honey", "Light rose"]),
            (0, ["Soft ivory", "Deep denim", "Light rose"])), 0xf1f37c98);
        Add(0, ["Bright ivory", "Deep grey", "Rich walnut"], 0x60e23da6);
        Register(new(
            (4, ["Light honey", "Soft pine", "Bright denim"]),
            (0, ["Rich rose", "Soft ivory", "Light stone"])), 0x56276590);
        Add(0, ["Bright apricot", "Deep stone", "Rich walnut"], 0x0bfdfb2a);

        Add(1, ["Bright ivory", "Rich pine", "Deep grey"], 0x253c1a5e);

        Add(2, ["Light ivory", "Rich grey", "Deep brick"], 0xbf137195);
        Add(0, ["Light ivory", "Deep grey", "Soft jade"], 0x85f1a085);
        Add(0, ["Light ivory", "Deep stone", "Rich stone"], 0xf2010049);
        Add(0, ["Light ivory", "Bright grey", "Deep jade"], 0xaf85a57c, 0x629be21f);
        Add(0, ["Soft ivory", "Cocoa", "Light sky"], 0xa7340ec3);
        Add(0, ["Pale oak", "Soft grey", "Deep grey"], 0xeebceb18, 0x1fac199d);
        Add(0, ["Light ivory", "Rich cocoa", "Rich grey"], 0xa01e500d);
        Add(0, ["Light ivory", "Grey", "Rich rose"], 0x9fa148dc);
        Add(0, ["Soft grey", "Deep grey", "Rich cocoa"], 0xbb626ef3);
        Add(0, ["Bright grey", "Deep grey", "Soft jade"], 0xad08fdc0);
        Add(0, ["Pale oak", "Soft grey", "Deep denim"], 0x675c18af);
        Add(1, ["Light ivory", "Deep grey", "Soft jade"], 0xb94755df);

        Add(0, ["Bright sky", "Rich brick", "Soft ivory"], 0x42c078b3);
        Add(0, ["Bright ivory", "Deep cocoa", "Rich ivory"], 0x849207af);
        Add(0, ["Light ivory", "Walnut", "Khaki"], 0xe0f69b8f);
        Add(0, ["Bright ivory", "Walnut", "Deep stone"], 0x87c99127);

        Add(0, ["Pale oak", "Deep denim", "Deep pine"], 0x7387f3a2);
        Add(0, ["Bright ivory", "Deep pine", "Deep brick"], 0xe542c148);

        Add(0, ["Light ivory", "Deep grey", "Cocoa"], 0xff9f18e0);
        Add(0, ["Soft grey", "Soft ivory", "Deep cocoa"], 0x882480a6);
        Add(0, ["Rich grey", "Soft denim", "Light ivory"], 0x536a3e4d);
        Add(0, ["Grey", "Rich walnut", "Khaki"], 0xe4440b9b);
        Add(0, ["Rich grey", "Bright sky", "Soft ivory"], 0x8ad987b8);
        Add(0, ["Deep denim", "Bright ivory", "Deep pine"], 0x6923633a);
        Register(new(
            (0, ["Soft sky", "Soft walnut", "Rich rose"]),
            (1, ["Deep denim", "Rich cocoa", "Deep plum"])), 0x2fdf80dd);
        Add(0, ["Pale oak", "Dark walnut", "Rich sky"], 0xa483d725);
        Add(0, ["Rich brick", "Deep denim", "Bright sky"], 0x86e0bbb5);
        Add(0, ["Rich grey", "Bright sky", "Soft olive"], 0xd191aff7);
        Add(1, ["Rich grey", "Light ivory", "Rich rose"], 0x835ba084);
        Add(0, ["Bright grey", "Rich walnut", "Deep denim"], 0xe8e88d38);
        Add(2, ["Light ivory", "Rich brick", "Soft jade"], 0xea2f9b26);
        Add(0, ["Soft ivory", "Deep cocoa", "Deep pine"], 0x8613a26a);
        Add(0, ["Bright grey", "Deep grey", "Rich sky"], 0x6b264238);
        Add(0, ["Soft grey", "Deep jade", "Deep brick"], 0x6dd88e6d);
        Add(0, ["Deep denim", "Bright grey", "Rich brick"], 0x46f4e80b);
        Add(0, ["Deep denim", "Soft grey", "Rich brick"], 0xd5e91904);
        Add(0, ["Grey", "Deep cocoa", "Deep denim"], 0xaa2f9672);
        Add(2, ["Teal", "Deep cherry", "Rich plum"], 0x29cb5a51);
        Register(new(
            (1, ["Light honey", "Rich walnut", "Rich grey"]),
            (0, ["Deep grey", "Deep stone", "Dark stone"])), 0xd49346ff);
        Add(0, ["Grey", "Deep denim", "Rich ivory"], 0x0afae8b0);
        Add(1, ["Light ivory", "Rich sky", "Rich rose"], 0x8da9ffb4);
        Add(0, ["Grey", "Deep denim", "Rich ivory"], 0x81d97262);
        Add(0, ["Grey", "Deep denim", "Rich ivory"], 0x3b0971f3);
        Add(0, ["Soft ivory", "Rich walnut", "Deep grey"], 0xad4cf878);
        Add(0, ["Deep grey", "Bright ivory", "Walnut"], 0x0e4f2e14);
        Add(2, ["Pale oak", "Bright sky", "Deep grey"], 0x594a89f0);
        Add(0, ["Deep denim", "Soft ivory", "Rich ivory"], 0x7e853dea);
        Add(0, ["Rich olive", "Pale sky", "Bright ivory"], 0xb867117e);

        Add(0, ["Light ivory", "Walnut", "Deep stone"], 0x8fed54c2);
        Add(2, ["Bright ivory", "Deep brick", "Rich stone"], 0x5bfb6140);
        Add(1, ["Bright ivory", "Deep jade", "Rich plum"], 0x1772dd4f);
        Register(new(
            (0, ["Bright grey", "Olive", "Deep grey"]),
            (1, ["Deep denim", "Soft ivory", "Soft grey"])), 0x85e02a40);
        Add(0, ["Soft ivory", "Deep grey", "Cocoa"], 0xf416b3ec, 0x96c58db2, 0x852df95d);
        Register(new(
            (0, ["Light stone", "Soft stone", "Silver"]),
            (1, ["Rich sky", "Soft ivory", "Rich brick"])), 0xe19c2cff);
        Register(new(
            (2, ["Bright grey", "Grey", "Soft grey"]),
            (1, ["Ivory", "Rich denim", "Rich berry"])), 0x6fb00726);
        Add(1, ["Light sky", "Light rose", "Soft jade"], 0x34fe4e17);
        Add(0, ["Soft ivory", "Rich grey", "Cocoa"], 0x4ee8b3cf);
        Add(0, ["Light ivory", "Soft sky", "Rich grey"], 0x0a8178e9);
        Add(0, ["Bright grey", "Cocoa", "Khaki"], 0x4c727c5d);
        Add(0, ["Soft grey", "Khaki", "Deep cocoa"], 0x75ac188c);
        Add(0, ["Soft ivory", "Khaki", "Rich grey"], 0x3794bcc5, 0x582f5936);
        Add(0, ["Light ivory", "Soft sky", "Rich grey"], 0x46ddd450);
        Add(0, ["Soft ivory", "Soft jade", "Deep grey"], 0x52ae7a4e);
        Add(0, ["Light ivory", "Bright grey", "Rich grey"], 0xeea95801);
        Add(1, ["Bright ivory", "Deep cocoa", "Rich stone"], 0xebe254b3);
        Add(0, ["Light ivory", "Bright grey", "Deep grey"], 0x84e0774c);
        Add(1, ["Bright ivory", "Khaki", "Deep stone"], 0x00ddfef9);
        Add(0, ["Light ivory", "Bright grey", "Rich grey"], 0x3c566968);
        Add(0, ["Bright grey", "Chestnut", "Khaki"], 0x5b182c35);
        Add(1, ["Soft ivory", "Rich sky", "Deep brick"], 0xeac3d84f);
        Add(0, ["Stone", "Rich ivory", "Deep stone"], 0x7ed5d1b6);
        Add(0, ["Soft ivory", "Rich jade", "Dark stone"], 0xd1bc4074);
        Add(0, ["Bright ivory", "Deep grey", "Walnut"], 0x2c57d9f1);
        Add(0, ["Pale oak", "Walnut", "Deep stone"], 0x6c582f42);
        Add(0, ["Light ivory", "Soft jade", "Light rose"], 0xb7cd406c);
        Add(0, ["Light ivory", "Soft sky", "Soft jade"], 0x83023da6);
        Add(0, ["Soft sky", "Light pine", "Pale oak"], 0x85e00942);
        Add(0, ["Light ivory", "Bright grey", "Rich grey"], 0xe445b4a6);
        Register(new(
            (1, ["Light honey", "Rose", "Soft pine"]),
            (0, ["Bright ivory", "Rich walnut", "Deep stone"])), 0x58dde126);
        Add(0, ["Soft jade", "Soft cocoa", "Light ivory"], 0xdbeb6614);
        Add(0, ["Soft ivory", "Grey", "Chestnut"], 0x6e0ec37e);
        Add(0, ["Rich sky", "Bright ivory", "Deep rose"], 0x4c103662);
        Add(0, ["Soft jade", "Soft denim", "Light oak"], 0x2c7dff0e);
        Register(new(
            (0, ["Deep denim", "Deep pine", "Rich plum"]),
            (1, ["Pale honey", "Light apricot", "Pale honey"])), 0x49402e4f);
        Add(0, ["Dark cobalt", "Deep jade", "Walnut"], 0xefba77ca);
        Add(0, ["Soft ivory", "Deep brick", "Deep pine"], 0xbc12cd61);
        Register(new(
            (0, ["Rich sky", "Deep rose", "Deep cocoa"]),
            (1, ["Light ivory", "Soft ivory", "Soft ivory"])), 0x39ce4936);
        Register(new(
            (0, ["Rich denim", "Deep rose", "Deep grey"]),
            (1, ["Light ivory", "Soft ivory", "Honey"])), 0x8fb1bf00);
        Add(0, ["Soft grey", "Honey", "Rich cocoa"], 0xff7d2ca4);
        Add(0, ["Deep denim", "Deep plum", "Deep jade"], 0x4af2067e);
        Add(5, ["Walnut", "Light ivory", "Deep grey"], 0xb159c37d);
        Add(0, ["Rich ivory", "Dark oak", "Deep grey"], 0x8f033944);
        Add(0, ["Rich ivory", "Deep pine", "Soft ivory"], 0x2263dceb);
        Add(0, ["Bright apricot", "Rich jade", "Bright ivory"], 0xcbd2be4e);

        Add(0, ["Pale oak", "Light rose", "Light sky"], 0x4c659e7d);
        Add(0, ["Bright ivory", "Deep denim", "Deep pine"], 0x90af09f4);
        Add(0, ["Rich cocoa", "Rich sky", "Deep plum"], 0x4371fde9);
        Add(0, ["Stone", "Cocoa", "Deep grey"], 0x5359bfc1);
        Add(0, ["Bright apricot", "Walnut", "Deep cocoa"], 0x3c52b66d);
        Add(2, ["Light ivory", "Cherry", "Soft denim"], 0x1181ccb1);
        Register(new(
            (1, ["Light ivory", "Cherry", "Soft denim"]),
            (0, ["Stone", "Soft ivory", "Bright grey"])), 0xc3efd759);
        Register(new(
            (0, ["Light ivory", "Soft rose", "Soft honey"]),
            (1, ["Deep pine", "Light honey", "Deep brick"])), 0xad591aac);
        Add(0, ["Grey", "Rich brick", "Rich jade"], 0x6bad868b);
        Add(0, ["Soft ivory", "Bright grey", "Rich grey"], 0xda84fe90);
        Add(0, ["Chestnut", "Deep denim", "Rich jade"], 0x15445522);
        Add(1, ["Ivory", "Rich denim", "Rich jade"], 0x15316867);
        Add(4, ["Light ivory", "Deep brick", "Deep grey"], 0x9ae018bb);
        Add(2, ["Bright grey", "Rich pine", "Rich ivory"], 0x8eb8e1a6);
        Add(1, ["Dark stone", "Honey", "Rich walnut"], 0xfee30120);
        Add(0, ["Light ivory", "Rich sky", "Deep pine"], 0xff97ba8f);
        Add(0, ["Light ivory", "Violet", "Deep cobalt"], 0x78edcd25);
        Add(0, ["Bright ivory", "Deep cocoa", "Deep grey"], 0x7ab03de4);
        Register(new(
            (2, ["Soft ivory", "Deep cherry", "Deep denim"]),
            (1, ["Rich stone", "Light honey", "Light ivory"])), 0xc4c35536);
        Register(new(
            (1, ["Bright ivory", "Deep cherry", "Deep pine"]),
            (4, ["Light honey", "Soft honey", "Soft ivory"])), 0xc26265b3);
        Add(2, ["Bright ivory", "Rich honey", "Deep grey"], 0x1de172c2);
        Add(0, ["Ivory", "Rich berry", "Rich aqua"], 0x969bde47);
        Register(new(
            (0, ["Light ivory", "Rich brick", "Deep denim"]),
            (1, ["Pale honey", "Light honey", "Pale stone"])), 0x48a153ad);
        Add(0, ["Ivory", "Rich fern", "Deep plum"], 0xc73c14a4);
        Add(0, ["Light honey", "Jade", "Rich rose"], 0xdf9adf21);
        Add(0, ["Light honey", "Rich sky", "Olive"], 0xca55ed92);
        Add(1, ["Light ivory", "Chestnut", "Rich grey"], 0x79fa7e6b);

        Add(1, ["Cocoa", "Rich brick", "Deep stone"], 0x6c1821de);
        Add(1, ["Light honey", "Rich brick", "Soft olive"], 0xe05500f1);
        Add(0, ["Bright ivory", "Rich walnut", "Rich sky"], 0x2ba4426e);
        Add(0, ["Soft ivory", "Soft jade", "Deep denim"], 0x28a0403e);
        Add(0, ["Deep olive", "Rich oak", "Dark stone"], 0xec86699b);
        Add(1, ["Light honey", "Soft pine", "Soft rose"], 0x934300f1);
        Register(new(
            (2, ["Light honey", "Deep pine", "Walnut"]),
            (1, ["Soft ivory", "Rich honey", "Rich oak"])), 0x733149c2);
        Add(0, ["Bright ivory", "Rich stone", "Deep stone"], 0x59133e93);
        Add(0, ["Deep grey", "Rich olive", "Rich cocoa"], 0x90c1c7cb);
        Register(new(
            (0, ["Light ivory", "Bright sky", "Rich brick"]),
            (1, ["Light ivory", "Soft sky", "Bright cocoa"])), 0x8a712a85);
        Register(new(
            (0, ["Light ivory", "Deep berry", "Soft pine"]),
            (4, ["Light sky", "Soft honey", "Pale honey"])), 0x4596ee35);
        Add(7, ["Light honey", "Bright oak", "Deep denim"], 0xec3b09c0);
        Register(new(
            (0, ["Walnut", "Rich oak", "Grey"]),
            (1, ["Soft denim", "Soft denim", "Soft denim"])), 0x2a7994bf);
        Add(2, ["Rich oak", "Bright grey", "Soft honey"], 0xbe1d7003);
        Add(0, ["Soft ivory", "Rich ivory", "Deep stone"], 0x2a7d9829);
        Add(0, ["Bright apricot", "Dark oak", "Stone"], 0xc2a91fd0);

        Add(0, ["Rich walnut", "Bright ivory", "Deep grey"], 0x5faa302a);
        Add(0, ["Soft honey", "Deep ivory", "Rich olive"], 0xb62454df);
        Add(0, ["Bright apricot", "Walnut", "Deep grey"], 0x7f775eee);
        Add(0, ["Light ivory", "Amber", "Deep cocoa"], 0x9b3a5cdf);
        Register(new(
            (1, ["Rich sky", "Rich brick", "Rich pine"]),
            (0, ["Stone", "Stone", "Stone"])), 0x5ede78c4);
        Add(1, ["Soft honey", "Walnut", "Pale oak"], 0xfddca51c);

        Add(0, ["Rich walnut", "Light ivory", "Bright ivory"], 0x42197abc);

        Register(new(
            (2, ["Grey", "Deep stone", "Deep apricot"]),
            (4, ["Sky", "Rich plum", "Honey"])), 0xf718d902);
        Add(0, ["Soft pine", "Deep ivory", "Rich sky"], 0xad0b9dd6);
        Add(0, ["Deep cocoa", "Bright ivory", "Deep pine"], 0x62ccb570);
        Add(0, ["Walnut", "Soft ivory", "Deep jade"], 0xa5c0bb1e);
        Add(0, ["Dark stone", "Soft ivory", "Deep brick"], 0x94aa32f4);
        Register(new(
            (1, ["Deep berry", "Deep sky", "Pale honey"]),
            (0, ["Dark honey", "Bright ivory", "Rich sky"])), 0xf14f637a);
        Add(0, ["Bright ivory", "Walnut", "Deep stone"], 0x7051ee96);
        Add(0, ["Bright ivory", "Soft jade", "Light plum"], 0x547f4934);
        Register(new(
            (2, ["Denim", "Pale honey", "Chestnut"]),
            (0, ["Bright ivory", "Deep cocoa", "Deep pine"])), 0xf78ed967);
        Add(0, ["Deep cocoa", "Deep berry", "Dark jade"], 0x35eaebdc);


        Add(3, ["Deep cocoa", "Amber", "Soft ivory"], 0xa607cc98);
        Add(0, ["Pale cocoa", "Soft olive", "Rich denim"], 0x0fd4ccef);
        Register(new(
            (2, ["Bright rose", "Rich denim", "Honey"]),
            (5, ["Light honey", "Pale sky", "Olive"]),
            (1, ["Soft plum", "Light sky", "Ivory"])), 0x294a48ee);
        Add(0, ["Walnut", "Soft honey", "Deep cocoa"], 0x160bb3d1);
        Add(0, ["Deep cocoa", "Rich honey", "Stone"], 0xe075d96b);
        Add(0, ["Bright apricot", "Rich ivory", "Deep brick"], 0x7726e3a6);
        Add(0, ["Pale honey", "Rich walnut", "Deep cocoa"], 0x997beef4);
        Add(2, ["Soft ivory", "Soft pine", "Dark stone"], 0xe60e754c);
        Add(1, ["Rich brick", "Rich denim", "Rich olive"], 0xf78e916d);
        Register(new(
            (1, ["Rich sky", "Rich brick", "Rich plum"]),
            (0, ["Light ivory", "Light honey", "Pale honey"])), 0x65cb152b);
        Add(0, ["Light honey", "Dark oak", "Rich ivory"], 0x9fb223ce);
        Register(new(
            (1, ["Light apricot", "Deep denim", "Walnut"]),
            (0, ["Light ivory", "Dark stone", "Rich olive"])), 0xddecd497);
        Add(3, ["Grey", "Dark sky", "Deep stone"], 0xda87b38c);
        Register(new(
            (1, ["Bright ivory", "Deep cocoa", "Rich ivory"]),
            (0, ["Light ivory", "Deep sky", "Deep jade"])), 0x66131ba8);
        Add(0, ["Bright ivory", "Deep cocoa", "Khaki"], 0xc349c14c);
        Add(0, ["Rich sky", "Deep grey", "Rich teal"], 0x4ddf498c);

        Add(1, ["Light honey", "Deep cherry", "Dark stone"], 0x21f954a6);
        Add(8, ["Bright ivory", "Deep brick", "Rich olive"], 0x6a8594ad);
        Add(0, ["Rich walnut", "Deep cocoa", "Walnut"], 0xf73f0765);
        Add(0, ["Light oak", "Dark cocoa", "Grey"], 0x72fa6739);
        Register(new(
            (0, ["Ivory", "Deep violet", "Rich jade"]),
            (4, ["Soft honey", "Grey", "Amber"])), 0xd0a0f269);
        Add(0, ["Grey", "Deep jade", "Deep rose"], 0x52f83bea);
        Add(0, ["Pale honey", "Deep cocoa", "Rich jade"], 0x52f6acd7);
        Add(0, ["Light honey", "Deep cocoa", "Grey"], 0xdfd8f77a);
        Add(0, ["Pale apricot", "Deep cocoa", "Grey"], 0x5249b60e);
        Add(0, ["Bright stone", "Rich walnut", "Deep ivory"], 0x98e9cfe2);
        Add(2, ["Light honey", "Deep cocoa", "Bright ivory"], 0xc041ed5b);
        Add(0, ["Light honey", "Deep cocoa", "Bright ivory"], 0x2e10faec);
        Add(1, ["Grey", "Bright ivory", "Deep grey"], 0x68af92a3);
        Add(0, ["Rich denim", "Soft denim", "Violet"], 0xf126ef7c);
        Register(new(
            (0, ["Walnut", "Deep olive", "Soft ivory"]),
            (2, ["Soft ivory", "Soft olive", "Deep denim"]),
            (1, ["Light honey", "Soft lime", "Rich denim"])), 0x81b3a551);
        Register(new(
            (1, ["Light ivory", "Soft rose", "Soft grey"]),
            (0, ["Deep stone", "Dark berry", "Dark cobalt"])), 0xe23f9020);
        Register(new(
            (0, ["Light honey", "Deep plum", "Rich pine"]),
            (1, ["Deep aqua", "Pale denim", "Ivory"]),
            (4, ["Soft honey", "Bright grey", "Rich ivory"])), 0x2b4502a2);
        Register(new(
            (1, ["Sky", "Light ivory", "Rich rose"]),
            (0, ["Bright ivory", "Rich walnut", "Dark cocoa"])), 0x5152a864);
        Register(new(
            (1, ["Silver", "Soft honey", "Grey"]),
            (0, ["Bright ivory", "Dark brick", "Dark stone"])), 0xb56a0aff);
        Add(0, ["Bright ivory", "Soft grey", "Deep cocoa"], 0x64983e4d);

        Register(new(
            (1, ["Light oak", "Deep ivory", "Deep denim"]),
            (0, ["Rich jade", "Bright ivory", "Deep grey"])), 0xbc537c52);
        Add(0, ["Light honey", "Rich stone", "Light sky"], 0x96cb67ae);
        Add(0, ["Light honey", "Teal", "Deep plum"], 0x8eec19f7);
        Add(0, ["Bright grey", "Bright walnut", "Deep stone"], 0x165cd872);
        Add(0, ["Deep cocoa", "Bright ivory", "Rich stone"], 0x182e7c24);
        Add(0, ["Bright apricot", "Deep brick", "Deep cocoa"], 0x2d5f0d6c);
        Add(0, ["Ivory", "Deep grey", "Bright olive"], 0x2ecdb068);

        Add(0, ["Ivory", "Sky", "Rich rose"], 0xd7404661);
        Add(0, ["Deep brick", "Rich cocoa", "Deep stone"], 0x5e9e42fc);
        Add(0, ["Rich walnut", "Soft honey", "Deep brick"], 0x112039a0);

        Add(2, ["Deep grey", "Deep cocoa", "Deep rose"], 0x3dcc1abe);
        Register(new(
            (0, ["Light honey", "Bright olive", "Sky"]),
            (8, ["Bright plum", "Soft orchid", "Soft orchid"])), 0xe43a2411);
        Register(new(
            (0, ["Light ivory", "Bright sky", "Bright rose"]),
            (1, ["Rich plum", "Soft orchid", "Soft rose"])), 0x353a24bf);
        Add(0, ["Light honey", "Bright sky", "Bright rose"], 0xb03a243c);
        Add(0, ["Deep ivory", "Soft stone", "Deep pine"], 0x7e1f25b1);
        Add(1, ["Soft ivory", "Dark denim", "Dark stone"], 0x4deefc68);
        Register(new(
            (0, ["Deep cherry", "Deep denim", "Dark stone"]),
            (1, ["Deep cocoa", "Light honey", "Bright grey"])), 0x47f39f51);
        Add(0, ["Deep pine", "Deep denim", "Soft ivory"], 0xa9c05832);
        Register(new(
            (0, ["Deep cobalt", "Deep pine", "Rich plum"]),
            (2, ["Stone", "Deep honey", "Deep grey"])), 0xce4b38cf);
        Add(3, ["Light ivory", "Deep brick", "Deep jade"], 0xf2cb1155);
        Add(3, ["Soft honey", "Rich denim", "Deep grey"], 0x8f300ef1);
        Add(0, ["Light ivory", "Denim", "Olive"], 0x243f0fa0);
        Register(new(
            (2, ["Light ivory", "Deep brick", "Deep denim"]),
            (0, ["Deep denim", "Light honey", "Bright teal"])), 0x11a92d74);

        Add(0, ["Bright ivory", "Deep cocoa", "Rich stone"], 0x21e65bbf);
        Add(0, ["Soft ivory", "Deep grey", "Olive"], 0xda952297);
        Add(0, ["Pale olive", "Rich jade", "Rich cocoa"], 0xbe773f58);
        Add(0, ["Deep jade", "Deep rose", "Rich ivory"], 0x0b1ad6cc);
        Add(0, ["Khaki", "Bright grey", "Rich cocoa"], 0xc523d73d);
        Add(1, ["Light honey", "Chestnut", "Deep sky"], 0x0ecbec1c);
        Register(new(
            (0, ["Bright ivory", "Deep cocoa", "Soft ivory"]),
            (1, ["Deep jade", "Ivory", "Deep brick"])), 0x0f1aa416);
        Register(new(
            (2, ["Light honey", "Rich olive", "Teal"]),
            (1, ["Light ivory", "Deep cocoa", "Deep denim"])), 0xcfd10860);
        Add(0, ["Grey", "Deep grey", "Stone"], 0xd45e4bea);
        Add(1, ["Pale olive", "Soft pine", "Rich rose"], 0x83e0af58);
        Add(0, ["Soft stone", "Deep pine", "Deep rose"], 0xd389c839);
        Add(0, ["Stone", "Deep jade", "Rich walnut"], 0xc606154b);
        Add(2, ["Rich ivory", "Soft honey", "Bright grey"], 0xa22c5865);
        Register(new(
            (0, ["Pale honey", "Deep pine", "Deep denim"]),
            (2, ["Light honey", "Rich pine", "Rich denim"])), 0x7d2995e4);
        Add(0, ["Grey", "Deep cocoa", "Honey"], 0x46ef5577);
        Register(new(
            (0, ["Soft honey", "Rich walnut", "Deep cocoa"]),
            (1, ["Khaki", "Khaki", "Khaki"])), 0x6610c43c);
        Add(0, ["Bright ivory", "Rich olive", "Deep plum"], 0x46e807b4);
        Add(1, ["Khaki", "Rich pine", "Rich rose"], 0x9679157c);
        Add(0, ["Bright grey", "Deep stone", "Honey"], 0xe735b451);
        Add(1, ["Khaki", "Bright grey", "Walnut"], 0xda6132ff);
        Add(0, ["Rich cocoa", "Deep stone", "Soft ivory"], 0xa4e75cff);
        Add(0, ["Khaki", "Grey", "Deep cocoa"], 0x19057c09);
        Add(1, ["Light ivory", "Deep cobalt", "Rich olive"], 0xa6aebf5b);
        Add(0, ["Soft ivory", "Deep cocoa", "Rich sky"], 0x98e09eb3);
        Add(0, ["Rich jade", "Rich walnut", "Deep grey"], 0x2c501364, 0x6c7caec2);
        Add(0, ["Stone", "Deep pine", "Deep rose"], 0xfe7c3fec);
        Add(1, ["Light ivory", "Denim", "Deep grey"], 0xfd938797);
        Add(0, ["Light ivory", "Rich olive", "Deep grey"], 0xcd39bb3a);
        Add(1, ["Silver", "Rich walnut", "Soft jade"], 0x2f42fc26);
        Add(3, ["Soft ivory", "Amber", "Rich sky"], 0x94f5cda8);
        Add(0, ["Soft grey", "Rich ivory", "Deep stone"], 0xba67ead2);
        Add(0, ["Soft ivory", "Rich ivory", "Rich grey"], 0xfd03db16);
        Add(0, ["Soft ivory", "Rich brick", "Deep sky"], 0xf6159793);
        Add(0, ["Light honey", "Bright berry", "Teal"], 0x4126d70f);
        Add(0, ["Light apricot", "Honey", "Sky"], 0xe53fa2df);
        Add(0, ["Light ivory", "Deep pine", "Deep rose"], 0x41c753c1);
        Register(new(
            (0, ["Deep grey", "Rich ivory", "Stone"]),
            (1, ["Soft honey", "Soft jade", "Ivory"])), 0xc25fcf86);
        Add(0, ["Khaki", "Dark stone", "Rich walnut"], 0x4a459a5d);
        Add(1, ["Bright ivory", "Rich ivory", "Deep grey"], 0xb87a8d3f);
        Add(0, ["Deep pine", "Soft ivory", "Deep denim"], 0xba71a336);
        Add(0, ["Light honey", "Olive", "Rich berry"], 0xee3f527d);
        Add(0, ["Amber", "Deep plum", "Soft ivory"], 0x98a0a6d6);
        Register(new(
            (0, ["Soft honey", "Soft olive", "Bright sky"]),
            (1, ["Deep apricot", "Deep pine", "Deep denim"])), 0xdf77ee12);
        Add(1, ["Light ivory", "Olive", "Rich stone"], 0x0a547057);
        Add(0, ["Soft honey", "Rich stone", "Rich teal"], 0xfd746ad2);
        Register(new(
            (0, ["Light rose", "Light pine", "Pale honey"]),
            (1, ["Deep cocoa", "Deep stone", "Soft honey"])), 0x2ba019c7);
        Add(0, ["Soft pine", "Soft rose", "Rich sky"], 0x2c5ac343);
        Add(0, ["Khaki", "Deep brick", "Deep jade"], 0x5b048a52);
        Add(0, ["Light honey", "Rich rose", "Deep jade"], 0x0dfd8714);
        Register(new(
            (0, ["Soft pine", "Soft cocoa", "Rich sky"]),
            (1, ["Deep cocoa", "Honey", "Rich grey"])), 0x28975923);
        Add(0, ["Grey", "Khaki", "Bright ivory"], 0x0c0d4574);
        Add(0, ["Bright ivory", "Olive", "Rich brick"], 0xe53b581a);
        Add(0, ["Light ivory", "Chestnut", "Rich grey"], 0xea50c82f);
        Add(0, ["Bright grey", "Bright ivory", "Deep grey"], 0x4e665bf5);
        Add(3, ["Rich stone", "Deep oak", "Dark stone"], 0xb21b9510);
        Add(0, ["Deep denim", "Bright ivory", "Deep plum"], 0x39262c4c);
        Add(0, ["Deep grey", "Rich honey", "Bright stone"], 0x1d5672b7);
        Add(0, ["Bright grey", "Deep brick", "Deep teal"], 0x108262be);
        Add(0, ["Deep grey", "Rich honey", "Rich brick"], 0x92c87dc0);
        Add(3, ["Pale honey", "Soft pine", "Rich berry"], 0x7fab4493);
        Add(1, ["Rich sky", "Deep brick", "Deep jade"], 0xe1577be5);
        Add(1, ["Bright ivory", "Rich olive", "Deep brick"], 0x6cb7f434);
        Add(0, ["Bright grey", "Rich cocoa", "Deep denim"], 0xf78f37e6);
        Add(0, ["Deep jade", "Rich cocoa", "Rich grey"], 0x6c3bbc3e, 0xa08dd989);
        Add(1, ["Grey", "Dark stone", "Walnut"], 0x77d429bb);
        Register(new(
            (4, ["Light honey", "Bright sky", "Deep sky"]),
            (3, ["Bright ivory", "Rich rose", "Khaki"])), 0x29eaef1f);
        Add(1, ["Bright grey", "Deep grey", "Chestnut"], 0x2d773bf9);
        Add(0, ["Light sky", "Rich rose", "Soft pine"], 0x7fd422a4);
        Add(0, ["Grey", "Deep stone", "Rich olive"], 0x4f8e1c8b);
        Add(2, ["Bright grey", "Deep grey", "Rich walnut"], 0xcb386e73);
        Add(0, ["Light ivory", "Bright stone", "Soft sky"], 0x7fbe5529);
        return items;
    }

    internal static int[]? LinkedShades(uint guid) => guid switch
    {
        0x85f1a085 or 0xeb6c0a92 or 0x98e09eb3 or 0x2c501364 or 0xfd746ad2 or 0xaa2f9672 => [0, 1],
        0xff9f18e0 or 0x1fac199d or 0xd1bc4074 or 0xee3f527d => [0, 1],
        0xf6159793 or 0x6c7caec2 or 0xe542c148 or 0x9cb1bb9b or 0x7e853dea or 0x536a3e4d => [0, 1],
        0xe4440b9b or 0x801f7235 or 0x46ef5577 or 0xf191c159 or 0x0afae8b0 or 0x0b1ad6cc => [0, 1],
        0x46ddd450 or 0x59133e93 or 0xf416b3ec or 0x3794bcc5 or 0x96c58db2 or 0x582f5936 => [0, 1],
        0x4e665bf5 or 0x8eec19f7 or 0xc523d73d or 0x98a0a6d6 or 0xae12c97a or 0xae5c99e7 => [0, 1],
        0xec86699b or 0xad4cf878 or 0x6c582f42 or 0xd45e4bea or 0x6ad59dd3 or 0xcf000516 => [0, 1],
        0xe93c8663 or 0xefbdcfbf or 0xbb1bcf68 or 0x3742732c or 0x88417fac => [0, 1],
        0x151d17ed or 0x6da8b998 or 0x371e3b21 or 0x42316f67 or 0x6cc079c2 or 0xc0e64804 => [0, 1],
        0x8c9350d2 or 0xe6888167 or 0xa4d8c299 or 0x87d00adc or 0xa08e0c14 => [0, 1],
        0xeeeb7597 or 0xf86f37e4 or 0x8c9e33c9 or 0xcda8d70a or 0x7f283620 or 0x0133d442 => [0, 1],
        0x1cc44f98 or 0x0125da9d or 0x01259297 or 0x099a621e or 0x25ba0090 or 0x0a8178e9 => [0, 1],
        0x4c727c5d or 0xa7340ec3 or 0x3c566968 or 0xc73c14a4 => [0, 1],
        0xb7cd406c or 0x1d5672b7 or 0x2ba4426e or 0x7ab03de4 or 0x92c87dc0 => [0, 1, 2],
        0x6e0ec37e or 0x6bad868b or 0xe53b581a or 0x6c3bbc3e or 0x2bd867fe or 0xc48f31a0 => [0, 1, 2],
        0x3658d1aa or 0x9c59140e or 0x1d8e6e89 or 0x02f04067 => [0, 1, 2],
        0x28a0403e => [0, 1, 4],
        0xfd03db16 or 0xdf9adf21 or 0xcd39bb3a or 0xa08dd989 or 0x5249b60e => [0, 2],
        0x2c7dff0e or 0x6923633a or 0x182e7c24 or 0x64983e4d or 0x3b0971f3 or 0x41c753c1 => [0, 2],
        0x629be21f or 0x4af2067e or 0x8f033944 or 0xd84d39ce or 0xb62454df or 0xf14f637a => [0, 2],
        0xbb626ef3 or 0x3eed16b1 or 0x0fbb8bf8 or 0x328ed9e1 or 0xb6236b64 or 0xf78f37e6 => [0, 2],
        0x2c5ac343 or 0xf61d92e8 => [0, 2, 1],
        0x7e1f25b1 or 0x7fbe5529 or 0xefba77ca or 0x17fd98f7 or 0xe445b4a6 or 0x4f8e1c8b => [0, 2, 3],
        0xaf85a57c or 0x2c57d9f1 => [0, 2, 3, 1],
        0x5b182c35 => [0, 2, 3, 4],
        0x0fd4ccef or 0x5359bfc1 or 0x2e10faec => [0, 2, 4],
        0x52f83bea => [0, 2, 4, 6],
        0x0c0d4574 => [0, 2, 6],
        0x7fd422a4 or 0xbc12cd61 or 0x8613a26a or 0x52ae7a4e or 0x112039a0 or 0xcaf38382 => [0, 3],
        0x6585d104 or 0xfc650ed2 or 0x0aec8c97 => [0, 3],
        0xca55ed92 => [0, 3, 1, 2],
        0xdbeb6614 or 0x7ed5d1b6 or 0x2263dceb => [0, 3, 4],
        0x108262be or 0x254233ad => [0, 4],
        0x1ad5b840 => [0, 5, 6, 7],
        0x81d97262 => [0, 7, 10, 3, 6],
        0x4596ee35 => [0, 8],
        0x7051ee96 => [0, 8, 2],
        0xb94755df or 0x0a547057 or 0x77d429bb or 0x8da9ffb4 => [1, 0],
        0x2d773bf9 or 0xc7d6cf27 or 0x6cb7f434 or 0xba7e8047 or 0x34fe4e17 => [1, 0],
        0xb87a8d3f or 0x94d2df9d or 0xd8bb3aa8 => [1, 0, 2],
        0xe5c378c5 or 0xd5a34f0f or 0xe0f3926b or 0x4a8ae8fb or 0xbc537c52 or 0xbc4b7a23 => [1, 2],
        0xe7938987 or 0x41fdd8d8 or 0x2b357eba or 0x1772dd4f => [1, 2],
        0xe05500f1 or 0xa6aebf5b or 0xdf77ee12 or 0x00ddfef9 => [1, 3],
        0x4deefc68 or 0x3d1f6466 or 0x253c1a5e => [1, 4],
        0x66131ba8 => [1, 4, 8],
        0xc041ed5b or 0x29cb5a51 or 0x59b200b5 or 0x6fb00726 or 0xea2f9b26 => [2, 0],
        0x594a89f0 => [2, 0],
        0x8eb8e1a6 => [2, 0, 5],
        0xbe1d7003 => [2, 1],
        0xc4c35536 => [2, 0, 3, 4, 5],
        0x1de172c2 => [2, 4, 3],
        0x7fab4493 => [3, 2],
        0x94f5cda8 or 0x294439e2 => [3, 0, 1],
        0x8f300ef1 or 0xf2cb1155 => [3, 1],
        0xb21b9510 => [3, 2, 0],
        0x9ae018bb => [4, 2, 3],
        0xec3b09c0 => [7, 0],
        0x0bfdfb2a => [0, 6, 7],
        0xc349c14c => [0, 1, 5],
        0x5faa302a => [0, 5],
        0x42197abc => [0, 6],
        0xe075d96b => [0, 6, 2],
        0x82e0f146 => [3, 5, 6, 2, 4],
        0xd9a73952 or 0xea71c9dc => [0, 1, 2, 3],
        0xf1f37c98 => [3, 7],
        0x5bfb6140 => [2, 6],
        0xeac3d84f => [1, 0, 4],
        0x601b0c9a => [0, 1, 3, 4],
        0xe735b451 => [0, 1, 3],
        _ => null
    };
}
