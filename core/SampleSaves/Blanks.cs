using System.Buffers.Binary;
using System.Reflection;
using PKHeX.Core;

namespace SampleSaves;

/// <summary>
/// Files with the size and layout of every save type, but no game data. PKHeX cannot write most types from
/// scratch, so the parts it needs to find its way around are filled in here.
/// </summary>
public static class Blanks
{
    public static readonly SaveFileType[] Types = [.. Enum.GetValues<SaveFileType>().Where(type => type != SaveFileType.None)];

    private static readonly DateTime Saved = new(2026, 1, 2);

    public static byte[] Create(SaveFileType type) => type switch
    {
        SaveFileType.RBY => Gen12(0x8000, 0x2F2C, 0x30C0),
        SaveFileType.GSC => Gen12(0x8000, 0x2865, 0x2D10),
        SaveFileType.RS => Gen3(0),
        SaveFileType.FRLG => Gen3(1),
        SaveFileType.Emerald => Gen3(2),
        SaveFileType.DP => Gen4(SAV4DP.GeneralSize, data => new SAV4DP(data)),
        SaveFileType.Pt => Gen4(SAV4Pt.GeneralSize, data => new SAV4Pt(data)),
        SaveFileType.HGSS => Gen4(SAV4HGSS.GeneralSize, data => new SAV4HGSS(data)),
        SaveFileType.Bulk3 or SaveFileType.Bulk4 => new byte[SaveUtil.SIZE_G4BANK],
        SaveFileType.Colosseum => Colosseum(),
        SaveFileType.XD => XD(),
        SaveFileType.RSBox => RSBox(),
        SaveFileType.BattleRevolution => BattleRevolution(),
        SaveFileType.LGPE => LetsGo(),
        SaveFileType.BW or SaveFileType.B2W2 => Gen5(type),
        SaveFileType.SWSH => Blocks(new SAV8SWSH().AllBlocks),
        SaveFileType.LA => Blocks(new SAV8LA { LastSaved = { Timestamp = Saved } }.AllBlocks),
        SaveFileType.SV => Blocks(new SAV9SV { LastSaved = { Timestamp = Saved } }.AllBlocks),
        SaveFileType.ZA => Blocks(new SAV9ZA { LastSaved = { Timestamp = Saved } }.AllBlocks),
        SaveFileType.Ranch => Ranch(),
        SaveFileType.Stadium1J => new byte[SaveUtil.SIZE_G1STADJ],
        SaveFileType.Bulk7 => new byte[SaveUtil.SIZE_G7BANK_2],
        _ => FromPkhex(type),
    };

    private static byte[] FromPkhex(SaveFileType type)
    {
        var version = Enum.GetValues<GameVersion>().FirstOrDefault(v => v.SaveFileType == type, GameVersion.AS);
        return BlankSaveFile.Get(type, version, "Ash").Write().ToArray();
    }

    /// <summary>Empty Pokémon lists end with FF, which is how PKHeX recognises these games.</summary>
    private static byte[] Gen12(int size, params int[] lists)
    {
        var data = new byte[size];
        foreach (var list in lists)
            data[list + 1] = 0xFF;
        return data;
    }

    /// <summary>Two copies of 14 numbered sectors, the second one newer.</summary>
    private static byte[] Gen3(uint gameCode)
    {
        var data = new byte[SaveUtil.SIZE_G3RAW];
        for (var sector = 0; sector < 28; sector++)
        {
            var footer = data.AsSpan((sector * 0x1000) + 0xFF4);
            BinaryPrimitives.WriteInt16LittleEndian(footer, (short)(sector % 14));
            BinaryPrimitives.WriteUInt32LittleEndian(footer[4..], 0x08012025);
            BinaryPrimitives.WriteInt32LittleEndian(footer[8..], 1 + (sector / 14));
        }
        foreach (var copy in (int[])[0, 14 * 0x1000])
        {
            data[copy] = 0xBB; // trainer name "A"
            data.AsSpan(copy + 1, 7).Fill(0xFF);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(copy + 0xAC), gameCode);
            if (gameCode > 1)
                data[copy + 0xEB8] = 16; // Battle Points: PKHeX takes a save without anything here for Ruby or Sapphire
        }
        return data;
    }

    /// <summary>Two copies, of which each has its size and a mark at the end.</summary>
    private static byte[] Gen4(int size, Func<byte[], SAV4> open)
    {
        var data = new byte[SaveUtil.SIZE_G4RAW];
        foreach (var copy in (int[])[0, data.Length / 2])
        {
            var footer = data.AsSpan(copy + size - 0xC);
            BinaryPrimitives.WriteInt32LittleEndian(footer, size);
            BinaryPrimitives.WriteUInt32LittleEndian(footer[4..], SAV4.MAGIC_JAPAN_INTL);
        }
        var save = open(data);
        save.OT = "Ash";
        save.Magic = SAV4.MAGIC_JAPAN_INTL;
        for (var box = 0; box < save.BoxCount; box++)
            ((IBoxDetailName)save).SetBoxName(box, $"Box {box + 1}");
        return save.Write().ToArray();
    }

    private const uint TeamIndexes = 0x33F39467;

    /// <summary>The blocks of PKHeX's blank saves have no type, so they get one that fits their size.</summary>
    private static byte[] Blocks(IEnumerable<SCBlock> blocks)
    {
        var create = typeof(SCBlock).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(uint), typeof(SCTypeCode), typeof(Memory<byte>)])!;
        return SwishCrypto.Encrypt([.. blocks.Select(block =>
        {
            if (block.Key == TeamIndexes)
                block.Raw.Span.Fill(0xFF); // no Pokémon in any battle team
            var type = block.Raw.Length switch
            {
                0 => SCTypeCode.Bool1,
                1 => SCTypeCode.Byte,
                2 => SCTypeCode.UInt16,
                4 when block.Key == SaveBlockAccessor9SV.KGameLanguage => SCTypeCode.Int32,
                4 => SCTypeCode.UInt32,
                8 when block.Key == SaveBlockAccessor9ZA.KPlayedSeconds => SCTypeCode.Double,
                8 => SCTypeCode.UInt64,
                _ => SCTypeCode.Object,
            };
            return (SCBlock)create.Invoke([block.Key, type, block.Raw]);
        })]);
    }

    /// <summary>Two copies of 23 numbered blocks, and 12 more without a copy.</summary>
    private static byte[] RSBox()
    {
        var data = new byte[SaveUtil.SIZE_G3BOX];
        for (var block = 0; block < 58; block++)
        {
            var header = data.AsSpan(0x2000 * (block + 1));
            BinaryPrimitives.WriteInt32BigEndian(header[4..], block < 46 ? block % 23 : block - 46);
            BinaryPrimitives.WriteInt32BigEndian(header[8..], block < 23 ? 2 : 1);
        }
        return data;
    }

    /// <summary>Zeros would be decrypted to random Mystery Gifts, and to random Pokémon in the Entree Forest.</summary>
    private static byte[] Gen5(SaveFileType type)
    {
        var save = (SAV5)BlankSaveFile.Get(type, type == SaveFileType.BW ? GameVersion.B : GameVersion.B2, "Ash");
        ClearEncrypted(save);
        return save.Write().ToArray();
    }

    internal static void ClearEncrypted(SAV5 save)
    {
        for (var i = 0; i < save.Mystery.GiftCountMax; i++)
            save.Mystery.SetMysteryGift(i, new PGF());
        save.Mystery.ClearReceivedFlags();
        save.Mystery.EndAccess();
        save.EntreeForest.DeleteAll();
        save.EntreeForest.EndAccess();
    }

    /// <summary>The party is a list of box slots, where 1001 means none.</summary>
    private static byte[] LetsGo()
    {
        var data = FromPkhex(SaveFileType.LGPE);
        var list = new SAV7b(data).Storage.Data;
        for (var i = 0; i < 7; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(list[(2 * i)..], 1001);
        return data;
    }

    /// <summary>Four empty lists: Miis, trainers, Pokémon and the end marker.</summary>
    private static byte[] Ranch()
    {
        var data = new byte[SaveUtil.SIZE_G4RANCH];
        foreach (var (pointer, list) in ((int, int)[])[(0x24, 0x8000), (0x2C, 0x9000), (0x34, 0xA000), (0x3C, 0x50000)])
            BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(pointer), list);
        return data;
    }

    private static byte[] Colosseum()
    {
        var data = new byte[SaveUtil.SIZE_G3COLO];
        for (var i = 0; i < ColoCrypto.SLOT_COUNT; i++)
        {
            var slot = ColoCrypto.GetSlot(data, i).Span;
            BinaryPrimitives.WriteUInt32LittleEndian(slot, 0x0101);
            BinaryPrimitives.WriteInt32BigEndian(slot[4..], i + 1);
            ColoCrypto.SetChecksums(slot);
            ColoCrypto.Encrypt(slot);
        }
        return data;
    }

    private static byte[] XD()
    {
        // Where the parts of a save slot are, from SAV3XD's constructor.
        int[] offsets = [0x0, 0x90, 0xA10, 0xC660, 0xC6B0, 0xC780, 0xDF00, 0xE270, 0x10670, 0x10D30, 0x10D40, 0x11140, 0x11940, 0x12940, 0x14940, 0x16BE0];
        ushort[] lengths = [0x88, 0x978, 0xBC50, 0x4A, 0xCC, 0x1774, 0x364, 0x2400, 0x6B4, 0xB, 0x400, 0x800, 0x1000, 0x2000, 0x2298, 0xC800];
        var data = new byte[SaveUtil.SIZE_G3XD];
        for (var i = 0; i < 2; i++)
        {
            var slot = XDCrypto.GetSlot(data, i).Span;
            BinaryPrimitives.WriteUInt32LittleEndian(slot, 0x0101);
            BinaryPrimitives.WriteInt32BigEndian(slot[4..], i + 1);
            for (var part = 0; part < offsets.Length; part++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(slot[(0x20 + (2 * part))..], lengths[part]);
                BinaryPrimitives.WriteUInt16BigEndian(slot[(0x40 + (4 * part))..], (ushort)offsets[part]);
                BinaryPrimitives.WriteUInt16BigEndian(slot[(0x42 + (4 * part))..], (ushort)(offsets[part] >> 16));
            }
            XDCrypto.SetChecksums(slot, offsets[0] + 0xA8);
            XDCrypto.EncryptSlot(slot);
        }
        return data;
    }

    private delegate void SetChecksum(Span<byte> data, int offset, int length, int checksum);
    private delegate void Encrypt(Span<byte> data);

    private static byte[] BattleRevolution()
    {
        // PKHeX has no public way to do this.
        T Private<T>(string name) where T : Delegate =>
            typeof(SAV4BR).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)!.CreateDelegate<T>();

        var data = new byte[SaveUtil.SIZE_G4BR];
        var checksum = Private<SetChecksum>("SetChecksum");
        checksum(data, 0, 0x100, 8);
        checksum(data, 0, SAV4BR.SIZE_HALF, SAV4BR.SIZE_HALF - 0x80);
        Private<Encrypt>("Encrypt")(data);
        return data;
    }
}
