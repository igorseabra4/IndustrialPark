using System;
using System.IO;

namespace IndustrialPark.SaveFile;

public class BitReader
{
    private readonly bool[] buffer;
    private readonly Endianness endian;
    private int bitPosition;

    public BitReader(byte[] buffer, Endianness endian = Endianness.Little)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (buffer.Length % 4 != 0)
            throw new ArgumentException("Serial buffers must contain complete 32-bit words.", nameof(buffer));
        if (endian != Endianness.Little && endian != Endianness.Big)
            throw new ArgumentOutOfRangeException(nameof(endian));

        this.endian = endian;
        this.buffer = new bool[checked(buffer.Length * 8)];
        using var reader = new EndianBinaryReader(buffer, endian);
        int position = 0;
        while (!reader.EndOfStream)
        {
            uint value = reader.ReadUInt32();
            for (int i = 0; i < 32; i++)
                this.buffer[position++] = (value & (1u << i)) != 0;
        }
    }

    public bool[] Buffer => buffer;
    public int BitPosition => bitPosition;

    private void EnsureAvailable(int count)
    {
        if (count > buffer.Length - bitPosition)
            throw new EndOfStreamException($"Cannot read {count} bits at bit {bitPosition}; {buffer.Length - bitPosition} remain.");
    }

    public bool ReadBit()
    {
        EnsureAvailable(1);
        return buffer[bitPosition++];
    }

    public uint ReadBits(int count)
    {
        if (count < 0 || count > 32)
            throw new ArgumentOutOfRangeException(nameof(count));
        EnsureAvailable(count);

        uint value = 0;
        for (int i = 0; i < count; i++)
            if (ReadBit())
                value |= 1u << i;
        return value;
    }

    private byte[] ReadBytes(int count)
    {
        EnsureAvailable(count * 8);
        byte[] bytes = new byte[count];
        for (int i = 0; i < count; i++)
            bytes[i] = ReadByte();
        return bytes;
    }

    public byte ReadByte() => (byte)ReadBits(8);

    public ushort ReadUInt16()
    {
        byte[] bytes = ReadBytes(2);
        return endian == Endianness.Big
            ? (ushort)((bytes[0] << 8) | bytes[1])
            : (ushort)(bytes[0] | (bytes[1] << 8));
    }

    public short ReadInt16() => unchecked((short)ReadUInt16());

    public uint ReadUInt32()
    {
        byte[] bytes = ReadBytes(4);
        return endian == Endianness.Big
            ? ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3]
            : bytes[0] | ((uint)bytes[1] << 8) | ((uint)bytes[2] << 16) | ((uint)bytes[3] << 24);
    }

    public float ReadFloat() => BitConverter.UInt32BitsToSingle(ReadUInt32());
    public uint ReadB1() => ReadBits(1);
    public uint ReadB7() => ReadBits(7);
}