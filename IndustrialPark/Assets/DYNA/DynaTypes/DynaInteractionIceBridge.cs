using HipHopFile;
using System.ComponentModel;

namespace IndustrialPark.Assets;

public class DynaInteractionIceBridge : AssetDYNA
{
    private const string dynaCategoryName = "interaction:Ice Bridge";
    public override string TypeString => dynaCategoryName;
    protected override short constVersion => 2;

    [Category(dynaCategoryName)]
    public AssetID Trigger { get; set; }
    [Category(dynaCategoryName)]
    public bool InitiallyActive
    {
        get => initiallyActive != 0;
        set => initiallyActive = value ? (byte)1 : (byte)0;
    }
    [Category(dynaCategoryName)]
    public AssetID Path { get; set; }
    [Category(dynaCategoryName)]
    public AssetID BridgeObject { get; set; }
    [Category(dynaCategoryName)]
    public AssetID StandPointer { get; set; }
    [Category(dynaCategoryName)]
    public AssetSingle BuildTime { get; set; }
    [Category(dynaCategoryName)]
    public AssetSingle PathWidth { get; set; }

    private readonly byte[] padding;
    private byte initiallyActive;

    public DynaInteractionIceBridge(Section_AHDR AHDR, EndianBinaryReader reader)
        : base(AHDR, DynaType.interaction__IceBridge, reader)
    {
        Trigger = reader.ReadUInt32();
        initiallyActive = reader.ReadByte();
        padding = reader.ReadBytes(3);
        Path = reader.ReadUInt32();
        BridgeObject = reader.ReadUInt32();
        StandPointer = reader.ReadUInt32();
        BuildTime = reader.ReadSingle();
        PathWidth = reader.ReadSingle();
    }

    protected override void SerializeDyna(EndianBinaryWriter writer)
    {
        writer.Write(Trigger);
        writer.Write(initiallyActive);
        writer.Write(padding);
        writer.Write(Path);
        writer.Write(BridgeObject);
        writer.Write(StandPointer);
        writer.Write(BuildTime);
        writer.Write(PathWidth);
    }
}
