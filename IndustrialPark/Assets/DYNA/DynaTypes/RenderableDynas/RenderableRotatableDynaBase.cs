using HipHopFile;
using IndustrialPark.ArchiveEditors;
using Newtonsoft.Json;
using SharpDX;
using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace IndustrialPark.Assets
{
    public abstract class RenderableRotatableDynaBase : RenderableDynaBase, IRotatableAsset
    {
        private const string dynaCategoryName = "Placement";

        protected virtual bool inRadians => true;

        protected float _yaw;
        [Category(dynaCategoryName)]
        public virtual AssetSingle Yaw
        {
            get => (inRadians) ? MathUtil.RadiansToDegrees(_yaw) : _yaw;
            set
            {
                if (inRadians)
                    _yaw = MathUtil.DegreesToRadians(value);
                else
                    _yaw = value;
            }
        }

        protected float _pitch;
        [Category(dynaCategoryName)]
        public virtual AssetSingle Pitch
        {
            get => (inRadians) ? MathUtil.RadiansToDegrees(_pitch) : _pitch;
            set
            {
                if (inRadians)
                    _pitch = MathUtil.DegreesToRadians(value);
                else
                    _pitch = value;
            }
        }

        protected float _roll;
        [Category(dynaCategoryName)]
        public virtual AssetSingle Roll
        {
            get => (inRadians) ? MathUtil.RadiansToDegrees(_roll) : _roll;
            set
            {
                if (inRadians)
                    _roll = MathUtil.DegreesToRadians(value);
                else
                    _roll = value;
            }
        }

        public RenderableRotatableDynaBase(string assetName, DynaType dynaType, Vector3 position) : base(assetName, dynaType, position) { }
        public RenderableRotatableDynaBase(Section_AHDR AHDR, DynaType type, EndianBinaryReader reader) : base(AHDR, type, reader) { }

        public override void CalculateTransformation(SharpRenderer renderer)
        {
            if (inRadians)
                world = Matrix.RotationYawPitchRoll(_yaw, _pitch, _roll) * Matrix.Translation(_position);
            else
                world = Matrix.RotationYawPitchRoll(
                    MathUtil.DegreesToRadians(_yaw),
                    MathUtil.DegreesToRadians(_pitch),
                    MathUtil.DegreesToRadians(_roll)) * Matrix.Translation(_position);

            boundingBox = CreateBoundingBox(vertexSource(renderer), world);
        }

        public override AssetTransformation GetTransformation() => new AssetTransformation()
        {
            _positionX = _position.X,
            _positionY = _position.Y,
            _positionZ = _position.Z,
            _yaw = _yaw,
            _pitch = _pitch,
            _roll = _roll,
        };

        public override void SetTransformation(AssetTransformation transformation)
        {
            _position.X = transformation._positionX;
            _position.Y = transformation._positionY;
            _position.Z = transformation._positionZ;
            _yaw = transformation._yaw;
            _pitch = transformation._pitch;
            _roll = transformation._roll;
        }
    }
}