using HipHopFile;
using SharpDX;
using System.Collections.Generic;
using System.ComponentModel;

namespace IndustrialPark.Assets;

public class DynaGObjectFreezableObject : RenderableDynaBase
{
    private const string dynaCategoryName = "game_object:FreezableObject";
    public override string TypeString => dynaCategoryName;
    public override string AssetInfo => HexUIntTypeConverter.StringFromAssetID(Model);
    protected override short constVersion => 4;

    [Category(dynaCategoryName)]
    public AssetID Model { get; set; }
    [Category(dynaCategoryName)]
    public AssetID Shrapnel { get; set; }
    [Category(dynaCategoryName)]
    public AssetID KilledTarget { get; set; }
    [Category(dynaCategoryName)]
    public AssetID Driver { get; set; }
    [Category(dynaCategoryName)]
    public FlagBitmask Flags { get; set; } = IntFlagsDescriptor("Start on");
    [Category(dynaCategoryName)]
    public AssetSingle TimeToFreeze { get; set; }
    [Category(dynaCategoryName)]
    public AssetSingle IceScaleMin { get; set; }

    public DynaGObjectFreezableObject(Section_AHDR AHDR, EndianBinaryReader reader)
        : base(AHDR, DynaType.game_object__FreezableObject, reader)
    {
        PositionX = reader.ReadSingle();
        PositionY = reader.ReadSingle();
        PositionZ = reader.ReadSingle();
        Model = reader.ReadUInt32();
        Shrapnel = reader.ReadUInt32();
        KilledTarget = reader.ReadUInt32();
        Driver = reader.ReadUInt32();
        Flags.FlagValueInt = reader.ReadUInt32();
        TimeToFreeze = reader.ReadSingle();
        IceScaleMin = reader.ReadSingle();
    }

    protected override void SerializeDyna(EndianBinaryWriter writer)
    {
        writer.Write(PositionX);
        writer.Write(PositionY);
        writer.Write(PositionZ);
        writer.Write(Model);
        writer.Write(Shrapnel);
        writer.Write(KilledTarget);
        writer.Write(Driver);
        writer.Write(Flags.FlagValueInt);
        writer.Write(TimeToFreeze);
        writer.Write(IceScaleMin);
    }

    public static bool dontRender = false;

    protected override bool DontRender => dontRender;

    protected override List<Vector3> vertexSource(SharpRenderer renderer)
    {
        var model = renderer.Assets.GetModelFromRenderingDictionary(Model);
        return model?.vertexListG ?? renderer.cubeVertices;
    }

    protected override List<RenderWareFile.Triangle> triangleSource(SharpRenderer renderer)
    {
        var model = renderer.Assets.GetModelFromRenderingDictionary(Model);
        return model?.triangleList ?? renderer.cubeTriangles;
    }

    public override void Draw(SharpRenderer renderer)
    {
        if (renderer.Assets.GetFromRenderingDictionary(Model) is IAssetWithModel value)
            value.Draw(renderer, world, Vector4.One, Vector3.Zero, isSelected);
        else
            renderer.DrawCube(world, isSelected);
    }
}
