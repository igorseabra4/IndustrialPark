using HipHopFile;
using IndustrialPark.Archives;
using SharpDX;
using System;
using System.ComponentModel;

namespace IndustrialPark.Assets
{
    public enum VolumeType
    {
        Unknown = 0,
        Sphere = 1,
        Box = 2,
        Cylinder_DoesntWork = 3,
    }

    public class AssetVOLU : BaseAsset, IRenderableAsset, IClickableAsset
    {
        private const string categoryName = "Volume";

        [Category(categoryName)]
        public FlagBitmask Flags { get; set; } = IntFlagsDescriptor();
        private VolumeType _shape;
        [Category(categoryName)]
        public VolumeType Shape
        {
            get => _shape;
            set
            {
                if (_shape != value)
                {
                    _shape = value;
                    switch (_shape)
                    {
                        case VolumeType.Sphere:
                            VolumeShape = new VolumeSphere();
                            break;
                        case VolumeType.Cylinder_DoesntWork:
                            VolumeShape = new VolumeCylinder();
                            break;
                        default:
                            VolumeShape = new VolumeBox();
                            break;
                    }
                }
            }
        }

        [Category(categoryName)]
        public VolumeSpecific_Generic VolumeShape { get; set; }

        [Category(categoryName)]
        public byte[] QuickCullData { get; set; } = new byte[32];
        [Category(categoryName)]
        public uint BoundMatrix { get; set; }
        private byte[] shapePadding = new byte[3];
        private byte[] boundPadding = new byte[0];

        [Category(categoryName)]
        public int UnknownInt34 { get; set; }
        [Category(categoryName)]
        public int UnknownInt38 { get; set; }
        [Category(categoryName)]
        public int UnknownInt3C { get; set; }
        [Category(categoryName)]
        public int UnknownInt40 { get; set; }

        [Category(categoryName)]
        public AssetSingle Rotation { get; set; }
        [Category(categoryName)]
        public AssetSingle PivotX { get; set; }
        [Category(categoryName)]
        public AssetSingle PivotZ { get; set; }

        public AssetVOLU(string assetName, Vector3 position, AssetTemplate template) : base(assetName, AssetType.Volume, BaseAssetType.Volume)
        {
            PivotX = position.X;
            PivotZ = position.Z;

            switch (template)
            {
                case AssetTemplate.Volume_Box:
                {
                    Shape = VolumeType.Box;
                    var shape = (VolumeBox)VolumeShape;
                    shape.CenterX = position.X;
                    shape.CenterY = position.Y;
                    shape.CenterZ = position.Z;
                    shape.SetPositions(position.X + 5f, position.Y + 5f, position.Z + 5f, position.X - 5f, position.Y - 5f, position.Z - 5f);
                }
                break;
                case AssetTemplate.Volume_Sphere:
                {
                    Shape = VolumeType.Sphere;
                    var shape = (VolumeSphere)VolumeShape;
                    shape.CenterX = position.X;
                    shape.CenterY = position.Y;
                    shape.CenterZ = position.Z;
                    shape.Radius = 5f;
                }
                break;
            }
        }

        public AssetVOLU(Section_AHDR AHDR, EndianBinaryReader reader) : base(AHDR, reader)
        {
            Flags.FlagValueInt = reader.ReadUInt32();
            if (game >= Game.ROTU)
                QuickCullData = reader.ReadBytes(32);
            _shape = (VolumeType)reader.ReadByte();
            shapePadding = reader.ReadBytes(3);
            long shapeStart = reader.BaseStream.Position;
            VolumeShape = _shape switch
            {
                VolumeType.Sphere => new VolumeSphere(reader),
                VolumeType.Cylinder_DoesntWork => new VolumeCylinder(reader),
                _ => new VolumeBox(reader),
            };
            if (game >= Game.ROTU)
            {
                boundPadding = reader.ReadBytes(36 - (int)(reader.BaseStream.Position - shapeStart));
                BoundMatrix = reader.ReadUInt32();
            }
            else
            {
                reader.BaseStream.Position = shapeStart + 36;
                UnknownInt34 = reader.ReadInt32();
                UnknownInt38 = reader.ReadInt32();
                UnknownInt3C = reader.ReadInt32();
                UnknownInt40 = reader.ReadInt32();
            }
            Rotation = reader.ReadSingle();
            PivotX = reader.ReadSingle();
            PivotZ = reader.ReadSingle();
        }

        public override void Serialize(EndianBinaryWriter writer)
        {
            base.Serialize(writer);
            writer.Write(Flags.FlagValueInt);
            if (game >= Game.ROTU)
            {
                if (QuickCullData.Length != 32)
                    throw new InvalidOperationException("Volume quick-cull data must be 32 bytes.");
                writer.Write(QuickCullData);
            }
            writer.Write((byte)_shape);
            writer.Write(shapePadding);
            long shapeStart = writer.BaseStream.Position;
            VolumeShape.Serialize(writer);
            if (game >= Game.ROTU)
            {
                int paddingLength = 36 - (int)(writer.BaseStream.Position - shapeStart);
                for (int i = 0; i < paddingLength; i++)
                    writer.Write(i < boundPadding.Length ? boundPadding[i] : (byte)0);
                writer.Write(BoundMatrix);
            }
            else
            {
                while (writer.BaseStream.Position < shapeStart + 36)
                    writer.Write((byte)0);
                writer.Write(UnknownInt34);
                writer.Write(UnknownInt38);
                writer.Write(UnknownInt3C);
                writer.Write(UnknownInt40);
            }
            writer.Write(Rotation);
            writer.Write(PivotX);
            writer.Write(PivotZ);
            SerializeLinks(writer);
        }

        public override void SetDynamicProperties(DynamicTypeDescriptor dt)
        {
            if (game >= Game.ROTU)
            {
                dt.RemoveProperty(nameof(UnknownInt34));
                dt.RemoveProperty(nameof(UnknownInt38));
                dt.RemoveProperty(nameof(UnknownInt3C));
                dt.RemoveProperty(nameof(UnknownInt40));
            }
            else
            {
                dt.RemoveProperty(nameof(QuickCullData));
                dt.RemoveProperty(nameof(BoundMatrix));
                if (game == Game.Scooby)
                {
                    var fields = new[]
                    {
                        (nameof(UnknownInt34), "Bound Matrix Pointer", "Stored pointer to the bound's transformation matrix."),
                        (nameof(UnknownInt38), "Quick Cull X Mask", "X-axis quick-cull mask. Scooby resets all three masks to all bits set during volume setup."),
                        (nameof(UnknownInt3C), "Quick Cull Y Mask", "Y-axis quick-cull mask. Scooby resets all three masks to all bits set during volume setup."),
                        (nameof(UnknownInt40), "Quick Cull Z Mask", "Z-axis quick-cull mask. Scooby resets all three masks to all bits set during volume setup."),
                    };
                    foreach (var (name, displayName, description) in fields)
                    {
                        var property = dt.Properties[name];
                        dt.RemoveProperty(name);
                        dt.AddProperty(TypeDescriptor.CreateProperty(GetType(), property,
                            new DisplayNameAttribute(displayName), new DescriptionAttribute(description)));
                    }
                }
            }
            base.SetDynamicProperties(dt);
        }

        [Browsable(false)]
        public AssetSingle PositionX { get => VolumeShape.CenterX; set => VolumeShape.CenterX = value; }
        [Browsable(false)]
        public AssetSingle PositionY { get => VolumeShape.CenterY; set => VolumeShape.CenterY = value; }
        [Browsable(false)]
        public AssetSingle PositionZ { get => VolumeShape.CenterZ; set => VolumeShape.CenterZ = value; }

        [Browsable(false)]
        public bool SpecialBlendMode(SharpRenderer renderer) => true;

        public static bool dontRender = false;

        public float? GetIntersectionPosition(SharpRenderer renderer, Ray ray)
        {
            if (!ShouldDraw(renderer))
                return null;

            return VolumeShape.GetIntersectionPosition(renderer, ray);
        }

        public BoundingBox GetBoundingBox() => VolumeShape.GetBoundingBox();
        public void CalculateTransformation(SharpRenderer renderer) => VolumeShape.CalculateTransformation(renderer);
        public float GetDistanceFrom(Vector3 position) => VolumeShape.GetDistanceFrom(position);
        public bool ShouldDraw(SharpRenderer renderer) => VolumeShape.ShouldDraw(renderer, isSelected, dontRender, isInvisible);
        public void Draw(SharpRenderer renderer) => VolumeShape.Draw(renderer, isSelected);

        public void ApplyScale(Vector3 factor, float singleFactor)
        {
            VolumeShape.ApplyScale(factor, singleFactor);
        }
    }
}