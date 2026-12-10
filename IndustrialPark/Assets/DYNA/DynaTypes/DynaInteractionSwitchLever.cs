using HipHopFile;
using SharpDX;
using System.Collections.Generic;
using System.ComponentModel;

namespace IndustrialPark.Assets;

public class DynaInteractionSwitchLever : RenderableRotatableDynaBase
{
    private const string dynaCategoryName = "interaction:SwitchLever";
    public override string TypeString => dynaCategoryName;
    public override string AssetInfo => HexUIntTypeConverter.StringFromAssetID(Model);
    protected override short constVersion => 2;

    [Category(dynaCategoryName)]
    public AssetID Trigger { get; set; }
    private byte initiallyActive;
    [Category(dynaCategoryName)]
    public bool InitiallyActive
    {
        get => initiallyActive != 0;
        set => initiallyActive = value ? (byte)1 : (byte)0;
    }
    private readonly byte[] activePadding;
    [Category(dynaCategoryName)]
    public AssetID Model { get; set; }
    [Category(dynaCategoryName)]
    public AssetID OffIdleAnimation { get; set; }
    [Category(dynaCategoryName)]
    public AssetID OnIdleAnimation { get; set; }
    [Category(dynaCategoryName)]
    public AssetID SwitchOffAnimation { get; set; }
    [Category(dynaCategoryName)]
    public AssetID SwitchOnAnimation { get; set; }
    [Category(dynaCategoryName)]
    public AssetID Light { get; set; }
    [Category(dynaCategoryName)]
    public AssetID SparkOff { get; set; }
    [Category(dynaCategoryName)]
    public AssetID SparkOn { get; set; }
    private byte initiallyOn;
    [Category(dynaCategoryName)]
    public bool InitiallyOn
    {
        get => initiallyOn != 0;
        set => initiallyOn = value ? (byte)1 : (byte)0;
    }
    private readonly byte[] onPadding;

    public DynaInteractionSwitchLever(Section_AHDR AHDR, EndianBinaryReader reader)
        : base(AHDR, DynaType.interaction__SwitchLever, reader)
    {
        Trigger = reader.ReadUInt32();
        initiallyActive = reader.ReadByte();
        activePadding = reader.ReadBytes(3);
        PositionX = reader.ReadSingle();
        PositionY = reader.ReadSingle();
        PositionZ = reader.ReadSingle();
        _yaw = reader.ReadSingle();
        Model = reader.ReadUInt32();
        OffIdleAnimation = reader.ReadUInt32();
        OnIdleAnimation = reader.ReadUInt32();
        SwitchOffAnimation = reader.ReadUInt32();
        SwitchOnAnimation = reader.ReadUInt32();
        Light = reader.ReadUInt32();
        SparkOff = reader.ReadUInt32();
        SparkOn = reader.ReadUInt32();
        initiallyOn = reader.ReadByte();
        onPadding = reader.ReadBytes(3);
    }

    protected override void SerializeDyna(EndianBinaryWriter writer)
    {
        writer.Write(Trigger);
        writer.Write(initiallyActive);
        writer.Write(activePadding);
        writer.Write(PositionX);
        writer.Write(PositionY);
        writer.Write(PositionZ);
        writer.Write(_yaw);
        writer.Write(Model);
        writer.Write(OffIdleAnimation);
        writer.Write(OnIdleAnimation);
        writer.Write(SwitchOffAnimation);
        writer.Write(SwitchOnAnimation);
        writer.Write(Light);
        writer.Write(SparkOff);
        writer.Write(SparkOn);
        writer.Write(initiallyOn);
        writer.Write(onPadding);
    }

    [Browsable(false)]
    public override AssetSingle Pitch { get => 0; set { } }
    [Browsable(false)]
    public override AssetSingle Roll { get => 0; set { } }

    public static bool dontRender = false;

    protected override bool DontRender => dontRender;

    protected override List<Vector3> vertexSource(SharpRenderer renderer)
    {
        var model = renderer.Assets.GetModelFromRenderingDictionary(Model);
        return model?.vertexListG ?? renderer.pyramidVertices;
    }

    protected override List<RenderWareFile.Triangle> triangleSource(SharpRenderer renderer)
    {
        var model = renderer.Assets.GetModelFromRenderingDictionary(Model);
        return model?.triangleList ?? renderer.pyramidTriangles;
    }

    public override void Draw(SharpRenderer renderer)
    {
        if (renderer.Assets.GetFromRenderingDictionary(Model) is IAssetWithModel value)
            value.Draw(renderer, world, Vector4.One, Vector3.Zero, isSelected);
        else
            renderer.DrawPyramid(world, isSelected);
    }
}
