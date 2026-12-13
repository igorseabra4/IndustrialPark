using System;
using System.ComponentModel;

namespace IndustrialPark.SaveFile;

public class Section_GDAT : Block
{
    [Description("Game data checksum. Automatically recalculated when saving BFBB GameCube or PS2 files.")]
    public uint Checksum { get; set; }

    // xUtil_crc_init/update: CRC-32/MPEG-2 over the payload after the 16-byte GDAT header.
    public static uint CalculateChecksum(ReadOnlySpan<byte> payload)
    {
        uint crc = uint.MaxValue;
        foreach (byte value in payload)
        {
            crc ^= (uint)value << 24;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc & 0x80000000u) != 0 ? (crc << 1) ^ 0x04C11DB7u : crc << 1;
        }
        return crc;
    }

    public Section_GDAT()
    {
        sectionIdentifier = SaveFileSection.GDAT;
    }

    public Section_GDAT(EndianBinaryReader binaryReader)
    {
        sectionIdentifier = SaveFileSection.GDAT;

        blockSize = binaryReader.ReadInt32();
        bytesUsed = binaryReader.ReadInt32();
        Checksum = binaryReader.ReadUInt32();
    }

    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.GDAT;
        blockSize = 1;
        // bytesUsed is set by the controller
        writer.Write(Checksum);
    }
}
