using HipHopFile;
using SharpDX.Direct3D11;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.Linq;

namespace IndustrialPark.Assets
{
    public enum PIPTLayerType
    {
        FIRST = 0,
        PREPICKUP = 1,
        POSTPICKUP = 2,
        PREOOB = 3,
        POSTOOB = 4,
        PRECUTSCENE = 5,
        POSTCUTSCENE = 6,
        PRENPC = 7,
        POSTNPC = 8,
        PRESHADOW = 9,
        POSTSHADOW = 10,
        PREFX = 11,
        POSTFX = 12,
        PREPARTICLES = 13,
        POSTPARTICLES = 14,
        PRENORMAL4 = 15,
        PRENORMAL3 = 16,
        PRENORMAL2 = 17,
        PRENORMAL = 18,
        NORMAL = 19,
        POSTNORMAL = 20,
        POSTNORMAL2 = 21,
        POSTNORMAL3 = 22,
        POSTNORMAL4 = 23,
        PREPTANK = 24,
        POSTPTANK = 25,
        PREDECAL = 26,
        POSTDECAL = 27,
        PRELASTFX = 28,
        POSTLASTFX = 29,
        PRELAST = 30,
        LAST = 31
    }

    public enum BlendFactorType
    {
        None = 0x00,
        Zero = 0x01,
        One = 0x02,
        SourceColor = 0x03,
        InverseSourceColor = 0x04,
        SourceAlpha = 0x05,
        InverseSourceAlpha = 0x06,
        DestinationAlpha = 0x07,
        InverseDestinationAlpha = 0x08,
        DestinationColor = 0x09,
        InverseDestinationColor = 0x0A,
        SourceAlphaSaturated = 0x0B,
        Unknown12 = 12,
        Unknown13 = 13,
        Unknown14 = 14,
        Unknown15 = 15
    }

    public enum PiptPreset
    {
        None = 0,
        Default = 9961474,
        VertexColors = 9961538,
        AlphaBlend = 9987330,
        AlphaBlendVertexColors = 9987394,
        AdditiveAlpha = 10036486,
        AdditiveAlphaVertexColors = 10036550,
    }

    public enum LightingMode
    {
        LightKit = 0,
        Prelight = 1,
        Both = 2,
        Unknown = 3
    }

    public enum PiptCullMode
    {
        Unknown = 0,
        None = 1,
        Back = 2,
        BackThenFront = 3
    }

    public enum ZWriteMode
    {
        Enabled = 0,
        Disabled = 1,
        ZFirst = 2,
        Unknown = 3
    }

    public enum PipePipeline
    {
        Default = 0,
        Cull = 1,
        Clip = 2,
        Both = 3,
        Clone = 4,
        Unknown5 = 5,
        Unknown6 = 6,
        Unknown7 = 7
    }

    public enum PipeForceOpaque
    {
        None = 0,
        Blend = 1,
        Always = 2,
        Unknown = 3
    }

    public enum PipeMaterialEffect
    {
        None = 0,
        UVAnimation = 1,
        DualUVAnimation = 2,
        Unknown = 3
    }

    public abstract class PipeInfo : GenericAssetDataContainer
    {
        protected const string categoryName = "Pipe Info";
        protected const string categoryNameFlags = "Pipe Info Flags";

        [Category(categoryName), ValidReferenceRequired]
        public AssetID Model { get; set; }
        [Category(categoryName), Description("Atomic mask, from the last atomic in bit 0 to the first atomic in the highest used bit. 0xFFFFFFFF applies to all atomics.")]
        public FlagBitmask SubObjectBits { get; set; } = IntFlagsDescriptor();
        [Category(categoryName)]
        public uint PipeFlags { get; set; }
        [Category(categoryName)]
        public PiptPreset PipeFlags_Preset
        {
            get
            {
                foreach (PiptPreset v in Enum.GetValues(typeof(PiptPreset)))
                    if ((uint)v == PipeFlags)
                        return v;
                return PiptPreset.None;
            }
            set
            {
                PipeFlags = (uint)value;
            }
        }

        [Category(categoryNameFlags)]
        public abstract bool IgnoreFog { get; set; }

        [Category(categoryNameFlags)]
        public BlendFactorType DestinationBlend
        {
            get => (BlendFactorType)GetFlagField(12, 4);
            set => SetFlagField((uint)value, 12, 4, nameof(DestinationBlend));
        }

        [Category(categoryNameFlags)]
        public BlendFactorType SourceBlend
        {
            get => (BlendFactorType)GetFlagField(8, 4);
            set => SetFlagField((uint)value, 8, 4, nameof(SourceBlend));
        }

        [Category(categoryNameFlags)]
        public LightingMode LightingMode
        {
            get => (LightingMode)GetFlagField(6, 2);
            set => SetFlagField((uint)value, 6, 2, nameof(LightingMode));
        }

        [Category(categoryNameFlags)]
        public PiptCullMode CullMode
        {
            get => (PiptCullMode)GetFlagField(4, 2);
            set => SetFlagField((uint)value, 4, 2, nameof(CullMode));
        }

        [Category(categoryNameFlags)]
        public abstract ZWriteMode ZWriteMode { get; set; }

        public abstract byte AlphaDiscard { get; set; }

        protected uint GetFlagField(int shift, int bits) => (PipeFlags >> shift) & ((1u << bits) - 1);

        protected void SetFlagField(uint value, int shift, int bits, string propertyName)
        {
            uint max = (1u << bits) - 1;
            if (value > max)
                throw new ArgumentOutOfRangeException(propertyName, value, $"Value must be between 0 and {max}.");
            uint mask = max << shift;
            PipeFlags = (PipeFlags & ~mask) | (value << shift);
        }

        public static PipeInfo Create(Game game) => game >= Game.Incredibles
            ? new PipeInfoMovie(game) : new PipeInfoBFBB(game);

        public static PipeInfo Read(EndianBinaryReader reader, Game game) => game >= Game.Incredibles
            ? new PipeInfoMovie(reader, game) : new PipeInfoBFBB(reader, game);

        protected PipeInfo(Game game)
        {
            _game = game;

            Model = 0;
            SubObjectBits.FlagValueInt = 0xFFFFFFFF;
        }

        public override string ToString()
        {
            return $"{HexUIntTypeConverter.StringFromAssetID(Model)} - {SubObjectBits}";
        }

        public override bool Equals(object obj)
        {
            if (obj != null && obj is PipeInfo entry)
                return Model.Equals(entry.Model) && SubObjectBits.FlagValueInt.Equals(entry.SubObjectBits.FlagValueInt);
            return false;
        }

        public override int GetHashCode()
        {
            return Model.GetHashCode();
        }

        public BlendOption GetSharpBlendMode(bool src)
        {
            return GetSharpBlendMode(src ? SourceBlend : DestinationBlend, src);
        }

        internal static BlendOption GetSharpBlendMode(BlendFactorType mode, bool src)
        {
            switch (mode)
            {
                case BlendFactorType.Zero:
                    return BlendOption.Zero;
                case BlendFactorType.One:
                    return BlendOption.One;
                case BlendFactorType.SourceColor:
                    return BlendOption.SourceColor;
                case BlendFactorType.InverseSourceColor:
                    return BlendOption.InverseSourceColor;
                case BlendFactorType.SourceAlpha:
                    return BlendOption.SourceAlpha;
                case BlendFactorType.InverseSourceAlpha:
                    return BlendOption.InverseSourceAlpha;
                case BlendFactorType.DestinationAlpha:
                    return BlendOption.DestinationAlpha;
                case BlendFactorType.InverseDestinationAlpha:
                    return BlendOption.InverseDestinationAlpha;
                case BlendFactorType.DestinationColor:
                    return BlendOption.DestinationColor;
                case BlendFactorType.InverseDestinationColor:
                    return BlendOption.InverseDestinationColor;
                case BlendFactorType.SourceAlphaSaturated:
                    return BlendOption.SourceAlphaSaturate;
            }

            return src ? BlendOption.Zero : BlendOption.One;
        }

        protected PipeInfo(EndianBinaryReader reader, Game game)
        {
            _game = game;

            Model = reader.ReadUInt32();
            SubObjectBits.FlagValueInt = reader.ReadUInt32();
            PipeFlags = reader.ReadUInt32();
        }

        public override void Serialize(EndianBinaryWriter writer)
        {
            writer.Write(Model);
            writer.Write(SubObjectBits.FlagValueInt);
            writer.Write(PipeFlags);
        }

        public PipeInfo Clone()
        {
            using var reader = new EndianBinaryReader(Serialize(Endianness.Little), Endianness.Little);
            return Read(reader, game);
        }

        internal PipeInfo ForGame(Game targetGame)
        {
            if ((this is PipeInfoMovie) == (targetGame >= Game.Incredibles))
                return this;
            var result = Create(targetGame);
            result.Model = Model;
            result.SubObjectBits.FlagValueInt = SubObjectBits.FlagValueInt;
            result.PipeFlags = PipeFlags;
            return result;
        }
    }

    public class PipeInfoBFBB : PipeInfo
    {
        [Category(categoryNameFlags), DisplayName("Alpha Compare (A)"), Description("Bits 24-31, range 0-255. Pixels must have alpha greater than this threshold.")]
        public byte AlphaCompare
        {
            get => (byte)GetFlagField(24, 8);
            set => SetFlagField(value, 24, 8, nameof(AlphaCompare));
        }

        [Browsable(false)]
        public override byte AlphaDiscard { get => AlphaCompare; set => AlphaCompare = value; }

        [Category(categoryNameFlags), DisplayName("Unknown B (0-15)")]
        public uint UnknownB
        {
            get => GetFlagField(20, 4);
            set => SetFlagField(value, 20, 4, nameof(UnknownB));
        }

        [Category(categoryNameFlags), DisplayName("Unknown C (0-7)")]
        public uint UnknownC
        {
            get => GetFlagField(17, 3);
            set => SetFlagField(value, 17, 3, nameof(UnknownC));
        }

        [Category(categoryNameFlags)]
        public override bool IgnoreFog
        {
            get => GetFlagField(16, 1) != 0;
            set => SetFlagField(value ? 1u : 0u, 16, 1, nameof(IgnoreFog));
        }

        [Category(categoryNameFlags)]
        public override ZWriteMode ZWriteMode
        {
            get => (ZWriteMode)GetFlagField(2, 2);
            set => SetFlagField((uint)value, 2, 2, nameof(ZWriteMode));
        }

        [Category(categoryNameFlags), DisplayName("Unknown J (0-3)")]
        public uint UnknownJ
        {
            get => GetFlagField(0, 2);
            set => SetFlagField(value, 0, 2, nameof(UnknownJ));
        }

        public PipeInfoBFBB(Game game) : base(game)
        {
            PipeFlags_Preset = PiptPreset.Default;
        }

        public PipeInfoBFBB(EndianBinaryReader reader, Game game) : base(reader, game) { }
    }

    public class PipeInfoMovie : PipeInfo
    {
        [Category(categoryNameFlags)]
        public PipePipeline Pipeline
        {
            get => (PipePipeline)GetFlagField(0, 3);
            set => SetFlagField((uint)value, 0, 3, nameof(Pipeline));
        }

        [Category(categoryNameFlags)]
        public override bool IgnoreFog
        {
            get => GetFlagField(3, 1) != 0;
            set => SetFlagField(value ? 1u : 0u, 3, 1, nameof(IgnoreFog));
        }

        [Category(categoryNameFlags)]
        public override ZWriteMode ZWriteMode
        {
            get => (ZWriteMode)GetFlagField(16, 2);
            set => SetFlagField((uint)value, 16, 2, nameof(ZWriteMode));
        }

        [Category(categoryNameFlags), DisplayName("Unknown Bits 18-19 (0-3)")]
        public uint Unknown18_19
        {
            get => GetFlagField(18, 2);
            set => SetFlagField(value, 18, 2, nameof(Unknown18_19));
        }

        [Category(categoryNameFlags)]
        public PipeForceOpaque ForceOpaque
        {
            get => (PipeForceOpaque)GetFlagField(20, 2);
            set => SetFlagField((uint)value, 20, 2, nameof(ForceOpaque));
        }

        [Category(categoryNameFlags)]
        public bool HDR_Brightening
        {
            get => GetFlagField(22, 1) != 0;
            set => SetFlagField(value ? 1u : 0u, 22, 1, nameof(HDR_Brightening));
        }

        [Category(categoryNameFlags)]
        public PipeMaterialEffect MaterialEffect
        {
            get => (PipeMaterialEffect)GetFlagField(23, 2);
            set => SetFlagField((uint)value, 23, 2, nameof(MaterialEffect));
        }

        [Category(categoryNameFlags)]
        public bool AlphaSortDisable
        {
            get => GetFlagField(25, 1) != 0;
            set => SetFlagField(value ? 1u : 0u, 25, 1, nameof(AlphaSortDisable));
        }

        [Category(categoryNameFlags), DisplayName("Unknown Bits 26-31 (0-63)")]
        public uint Unknown26_31
        {
            get => GetFlagField(26, 6);
            set => SetFlagField(value, 26, 6, nameof(Unknown26_31));
        }

        private PIPTLayerType layer;
        [Category(categoryName)]
        public PIPTLayerType Layer
        {
            get => layer;
            set
            {
                if ((uint)value > byte.MaxValue)
                    throw new ArgumentOutOfRangeException(nameof(Layer), value, "Layer must fit in a byte.");
                layer = value;
            }
        }
        [Category(categoryName)]
        public override byte AlphaDiscard { get; set; }
        [Category(categoryName)]
        public ushort PipePad { get; set; }

        public PipeInfoMovie(Game game) : base(game) { }

        public PipeInfoMovie(EndianBinaryReader reader, Game game) : base(reader, game)
        {
            Layer = (PIPTLayerType)reader.ReadByte();
            AlphaDiscard = reader.ReadByte();
            PipePad = reader.ReadUInt16();
        }

        public override void Serialize(EndianBinaryWriter writer)
        {
            base.Serialize(writer);
            writer.Write((byte)Layer);
            writer.Write(AlphaDiscard);
            writer.Write(PipePad);
        }
    }

    public class AssetPIPT : Asset, IAssetAddSelected, IDisposableAsset, ITableAsset<AssetPIPT, PipeInfo>
    {
        public override string AssetInfo => $"{Entries.Length} entries";

        private List<PipeInfo> _entries { get; set; }
        [Category("Pipe Info Table"), Editor(typeof(AssetPropertyCollectionEditor), typeof(UITypeEditor)), AssetPropertyCollectionOptions(allowSearch: true)]
        public PipeInfo[] Entries
        {
            get
            {
                UpdateEntryFormats();
                return [.. _entries];
            }
            set
            {
                _entries = [.. value];
                UpdateEntryFormats();
                PipeInfoUpdate?.Invoke(false);
            }
        }

        private void UpdateEntryFormats()
        {
            if (game == Game.Unknown)
                return;
            for (int i = 0; i < _entries.Count; i++)
                _entries[i] = _entries[i].ForGame(game);
        }

        public event Action<bool> PipeInfoUpdate;

        public AssetPIPT(string assetName) : base(assetName, AssetType.PipeInfoTable)
        {
            _entries = [];
        }

        public AssetPIPT(Section_AHDR AHDR, EndianBinaryReader reader) : base(AHDR)
        {
            var len = reader.ReadInt32();
            _entries = [with(len)];
            for (int i = 0; i < len; i++)
                _entries.Add(PipeInfo.Read(reader, game));
        }

        public override void Serialize(EndianBinaryWriter writer)
        {
            UpdateEntryFormats();
            writer.Write(_entries.Count);

            foreach (var l in _entries)
                l.Serialize(writer);
        }

        public void Dispose()
        {
            PipeInfoUpdate?.Invoke(true);
        }

        public void Merge(AssetPIPT asset)
        {
            var entries = Entries.ToList();

            foreach (var entry in asset.Entries)
            {
                entries.RemoveAll(e => e.Model == entry.Model && e.SubObjectBits.FlagValueInt == entry.SubObjectBits.FlagValueInt);
                entries.Add(entry);
            }

            Entries = entries.ToArray();
        }

        [Browsable(false)]
        public string GetItemsText => "entries";

        public void AddItems(List<uint> items)
        {
            var entries = Entries.ToList();
            foreach (var i in items)
                if (!entries.Any(e => e.Model == i))
                {
                    var entry = PipeInfo.Create(game);
                    entry.Model = i;
                    entry.PipeFlags_Preset = PiptPreset.AlphaBlend;
                    entries.Add(entry);
                }
            Entries = entries.ToArray();
        }

        public List<uint> GetItems() => Entries.Select(a => (uint)a.Model).Distinct().ToList();

        public void AddEntry(PipeInfo entry)
        {
            var entries = Entries.ToList();
            entries.Add(entry);
            Entries = entries.ToArray();
        }

        public void AddEntries(List<PipeInfo> entries2)
        {
            var entries = Entries.ToList();
            entries.AddRange(entries2);
            Entries = entries.ToArray();
        }

        public void RemoveEntry(uint assetID)
        {
            Entries = [.. Entries.Where(e => e.Model != assetID)];
        }

        public Dictionary<uint, List<PipeInfo>> GetEntryDictionary()
        {
            var result = new Dictionary<uint, List<PipeInfo>>();
            foreach (PipeInfo entry in Entries)
            {
                if (!result.ContainsKey(entry.Model))
                    result[entry.Model] = [];

                result[entry.Model].RemoveAll(item => item.SubObjectBits.FlagValueInt == entry.SubObjectBits.FlagValueInt);

                result[entry.Model].Add(entry);
            }
            return result;
        }
    }
}