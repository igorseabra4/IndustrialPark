using HipHopFile;
using System;
using System.ComponentModel;
using System.Drawing.Design;

namespace IndustrialPark.Assets;

public class AssetNPCS : Asset
{
    public override string AssetInfo => $"{Parameters.Length} parameters";

    [Category("NPC Settings"), Editor(typeof(AssetPropertyCollectionEditor), typeof(UITypeEditor))]
    public MinfParam[] Parameters { get; set; }

    public AssetNPCS(string assetName) : base(assetName, AssetType.NPCSettings)
    {
        Parameters = Array.Empty<MinfParam>();
    }

    public AssetNPCS(Section_AHDR AHDR, EndianBinaryReader reader) : base(AHDR)
    {
        uint count = reader.ReadUInt32();
        Parameters = new MinfParam[count];
        for (int i = 0; i < Parameters.Length; i++)
            Parameters[i] = new MinfParam(reader);
    }

    public override void Serialize(EndianBinaryWriter writer)
    {
        writer.Write((uint)Parameters.Length);
        foreach (var parameter in Parameters)
            parameter.Serialize(writer);
    }
}
