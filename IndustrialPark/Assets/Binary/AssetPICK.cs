using HipHopFile;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;

namespace IndustrialPark.Assets
{
    public class EntryPICK : GenericAssetDataContainer
    {
        public PickupReference PickupReference
        {
            get => (PickupReference)(uint)PickupHash;
            set => PickupHash = new AssetID((uint)value);
        }
        
        [IgnoreReferenceDisplay]
        public AssetID PickupHash { get; set; }
        public AssetByte PickupType { get; set; }
        public AssetByte PickupIndex { get; set; }
        [TypeConverter(typeof(HexUShortTypeConverter))]
        public ushort PickupFlags { get; set; }
        public uint Quantity { get; set; }
        [ValidReferenceRequired]
        public AssetID Model { get; set; }
        public AssetID Animation { get; set; }

        public EntryPICK() { }
        public EntryPICK(EndianBinaryReader reader)
        {
            PickupHash = reader.ReadUInt32();
            PickupType = reader.ReadByte();
            PickupIndex = reader.ReadByte();
            PickupFlags = reader.ReadUInt16();
            Quantity = reader.ReadUInt32();
            Model = reader.ReadUInt32();
            Animation = reader.ReadUInt32();
        }

        public override void Serialize(EndianBinaryWriter writer)
        {
            writer.Write(PickupHash);
            writer.Write(PickupType);
            writer.Write(PickupIndex);
            writer.Write(PickupFlags);
            writer.Write(Quantity);
            writer.Write(Model);
            writer.Write(Animation);
        }

        public override string ToString() =>
            $"[{(Enum.IsDefined(PickupReference) ? PickupReference.ToString() : HexUIntTypeConverter.StringFromAssetID(PickupHash))}] - [{HexUIntTypeConverter.StringFromAssetID(Model)}]";
    }

    public class AssetPICK : Asset, IDisposableAsset
    {
        public override string AssetInfo => $"{Entries.Length} entries";

        public static Dictionary<uint, uint> pickEntries = new Dictionary<uint, uint>();

        private EntryPICK[] _entries;
        [Category("Pickup Table"), Editor(typeof(AssetPropertyCollectionEditor), typeof(UITypeEditor))]
        public EntryPICK[] Entries
        {
            get => _entries;
            set
            {
                _entries = value;
                UpdateDictionary();
            }
        }

        public AssetPICK(Section_AHDR AHDR, EndianBinaryReader reader) : base(AHDR)
        {
            reader.ReadInt32();
            _entries = new EntryPICK[reader.ReadInt32()];
            for (int i = 0; i < _entries.Length; i++)
                _entries[i] = new EntryPICK(reader);

            UpdateDictionary();
        }

        public override void Serialize(EndianBinaryWriter writer)
        {
            writer.WriteMagic("PICK");
            writer.Write(_entries.Length);
            foreach (var l in _entries)
                l.Serialize(writer);
        }

        private void UpdateDictionary()
        {
            pickEntries.Clear();

            foreach (EntryPICK entry in _entries)
                pickEntries[entry.PickupHash] = entry.Model;
        }

        public void Dispose()
        {
            foreach (EntryPICK entry in _entries)
                pickEntries.Remove(entry.PickupHash);
        }
    }
}