using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The .bin files of PKHeX: the raw slots of one box or of all boxes, one after the other.</summary>
internal static class BoxData
{
    public static byte[] Write(SaveFile save, int? box)
    {
        if (save is not SAV1StadiumJ stadium)
            return box is { } one ? save.GetBoxBinary(one) : save.GetPCBinary();
        // PKHeX 26.12.2 fails here, because it writes these slots in a layout that is longer than the slot.
        var slots = Enumerable.Range((box ?? 0) * save.BoxSlotCount, box is null ? save.SlotCount : save.BoxSlotCount);
        return [.. slots.SelectMany(index => GetSlot(stadium, index).ToArray())];
    }

    private static Span<byte> GetSlot(SAV1StadiumJ save, int index)
    {
        save.GetBoxSlotFromIndex(index, out var box, out var slot);
        return save.Data.Slice(save.GetBoxSlotOffset(box, slot), save.SIZE_STORED);
    }

    public static PKM[] Read(SaveFile save, ReadOnlyMemory<byte> data, int count)
    {
        var size = data.Length / count;
        var slots = new PKM[count];
        var stadium = save is SAV1StadiumJ ? (SAV1StadiumJ)save.Clone() : null;
        for (var i = 0; i < count; i++)
        {
            var slot = data.Slice(i * size, size).ToArray();
            if (stadium is not null)
            {
                slot.CopyTo(GetSlot(stadium, 0));
                slots[i] = stadium.GetBoxSlotAtIndex(0);
                continue;
            }
            slots[i] = save.GetDecryptedPKM(size > save.SIZE_PARTY ? slot[..save.SIZE_PARTY] : slot);
        }
        return slots;
    }
}
