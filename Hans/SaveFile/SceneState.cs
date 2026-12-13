using HipHopFile;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IndustrialPark.SaveFile;

public class SceneField
{
    private uint bits;
    private readonly Endianness endian;

    internal SceneField(string name, SaveFileScene.DataType type, int bitOffset, uint bits, Endianness endian = Endianness.Big)
    {
        Name = name;
        Type = type;
        BitOffset = bitOffset;
        this.bits = bits;
        this.endian = endian;
    }

    public string Name { get; }
    public SaveFileScene.DataType Type { get; }
    public int BitOffset { get; }
    public int BitWidth => SaveFileScene.BitWidth(Type);

    public object Value
    {
        get => Type switch
        {
            SaveFileScene.DataType.Bit1 or SaveFileScene.DataType.Bit7 => (object)bits,
            SaveFileScene.DataType.U8 => (byte)bits,
            SaveFileScene.DataType.U16 => (ushort)bits,
            SaveFileScene.DataType.S16 => unchecked((short)bits),
            SaveFileScene.DataType.U32 => bits,
            SaveFileScene.DataType.Float => BitConverter.UInt32BitsToSingle(bits),
            _ => throw new InvalidOperationException("Unknown field type.")
        };
        set
        {
            bits = (Type, value) switch
            {
                (SaveFileScene.DataType.Bit1, uint n) when n <= 1 => n,
                (SaveFileScene.DataType.Bit7, uint n) when n <= 127 => n,
                (SaveFileScene.DataType.U8, byte n) => n,
                (SaveFileScene.DataType.U16, ushort n) => n,
                (SaveFileScene.DataType.S16, short n) => unchecked((ushort)n),
                (SaveFileScene.DataType.U32, uint n) => n,
                (SaveFileScene.DataType.Float, float n) => BitConverter.SingleToUInt32Bits(n),
                _ => throw new ArgumentException($"Invalid value for {Name} ({Type}).", nameof(value))
            };
        }
    }

    public long IntegerValue
    {
        get => Type == SaveFileScene.DataType.S16 ? unchecked((short)bits) : bits;
        set
        {
            long minimum = Type == SaveFileScene.DataType.S16 ? short.MinValue : 0;
            long maximum = Type == SaveFileScene.DataType.S16 ? short.MaxValue : (1L << BitWidth) - 1;
            if (value < minimum || value > maximum)
                throw new ArgumentOutOfRangeException(nameof(value), $"{Name} requires an integer from {minimum} to {maximum} ({BitWidth} bits).");
            bits = unchecked((uint)value) & (uint)((1L << BitWidth) - 1);
        }
    }

    internal uint Bits => bits;
    internal string FormattedValue => Value is float f ? f.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(Value, CultureInfo.InvariantCulture);

    internal void WriteTo(byte[] data, Endianness? targetEndian = null)
    {
        Endianness order = targetEndian ?? endian;
        string serialBits = SerialBits(order);
        for (int i = 0; i < serialBits.Length; i++)
        {
            int position = BitOffset + i;
            int byteInWord = position % 32 / 8;
            int index = position / 32 * 4 + (order == Endianness.Big ? 3 - byteInWord : byteInWord);
            byte mask = (byte)(1 << (position % 8));
            if (serialBits[i] == '1')
                data[index] |= mask;
            else
                data[index] &= (byte)~mask;
        }
    }

    internal string SerialBits(Endianness? targetEndian = null)
    {
        Endianness order = targetEndian ?? endian;
        var bitsInOrder = new char[BitWidth];
        for (int i = 0; i < bitsInOrder.Length; i++)
        {
            int valueBit = Type is SaveFileScene.DataType.Bit1 or SaveFileScene.DataType.Bit7 || order == Endianness.Little
                ? i : (BitWidth / 8 - 1 - i / 8) * 8 + i % 8;
            bitsInOrder[i] = (bits & (1u << valueBit)) != 0 ? '1' : '0';
        }
        return new string(bitsInOrder);
    }
}

public class SceneAssetState
{
    internal SceneAssetState(string source, AssetType type, uint id, string name, ushort flags, bool runtimePersistent, int offset, List<SceneField> fields)
    {
        Source = source;
        AssetType = type;
        AssetID = id;
        Name = name;
        BaseFlags = flags;
        RuntimePersistent = runtimePersistent;
        BitOffset = offset;
        Fields = fields.AsReadOnly();
    }

    public string Source { get; }
    public AssetType AssetType { get; }
    public uint AssetID { get; }
    public string Name { get; }
    public ushort BaseFlags { get; }
    public bool RuntimePersistent { get; }
    public int BitOffset { get; }
    public IReadOnlyList<SceneField> Fields { get; }
}

public class SceneState
{
    private readonly byte[] originalData;

    internal SceneState(string sceneID, byte[] originalData, List<SceneField> header, List<SceneAssetState> assets,
        List<string> packages, bool completeContext, int consumedBits, string error, Platform platform)
    {
        SceneID = sceneID;
        SavePlatform = platform;
        this.originalData = (byte[])originalData.Clone();
        Header = header.AsReadOnly();
        Assets = assets.AsReadOnly();
        Packages = packages.AsReadOnly();
        CompleteContext = completeContext;
        ConsumedBits = consumedBits;
        Error = error;
    }

    public string SceneID { get; }
    public Platform SavePlatform { get; }
    public IReadOnlyList<SceneField> Header { get; }
    public IReadOnlyList<SceneAssetState> Assets { get; }
    public IReadOnlyList<string> Packages { get; }
    public bool CompleteContext { get; }
    public int ConsumedBits { get; }
    public string Error { get; }
    public bool IsVisited => Header.Count > 0 && Header[0].Bits != 0;
    public int TotalBits => originalData.Length * 8;
    internal byte[] CopyOriginal() => (byte[])originalData.Clone();
    internal IEnumerable<SceneField> AllFields => Header.Concat(Assets.SelectMany(a => a.Fields));
}
