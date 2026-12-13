using HipHopFile;
using IndustrialPark.Archives;
using IndustrialPark.Assets;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace IndustrialPark.SaveFile;

public static partial class SaveFileScene
{
    public static SceneState Read(Archive archive, Platform platform, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(archive);
        if (archive.Game != Game.BFBB || (archive.Platform != Platform.GameCube && archive.Platform != Platform.PS2) ||
            (platform != Platform.GameCube && platform != Platform.PS2))
            throw new ArgumentException("Room bit reports support BFBB GameCube and PS2 saves and archives only.");

        var reader = new BitReader(data, platform.Endianness());
        var header = new List<SceneField>();
        var states = new List<SceneAssetState>();
        var paths = new List<string>();
        string error = null;
        bool complete = false;
        bool ReadField(List<SceneField> fields, string name, DataType type)
        {
            int start = reader.BitPosition;
            int width = BitWidth(type);
            if (width > reader.Buffer.Length - start)
            {
                error = $"INCOMPLETE: {name} needs {width} bits at bit {start}; only {reader.Buffer.Length - start} remain. Mapping stopped.";
                return false;
            }
            uint value = type switch
            {
                DataType.Bit1 => reader.ReadB1(),
                DataType.Bit7 => reader.ReadB7(),
                DataType.U8 => reader.ReadByte(),
                DataType.U16 or DataType.S16 => reader.ReadUInt16(),
                DataType.U32 or DataType.Float => reader.ReadUInt32(),
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            };
            fields.Add(new SceneField(name, type, start, value, platform.Endianness()));
            return true;
        }
        SceneState Result() => new SceneState(archive.LevelName, data, header, states, paths, complete, reader.BitPosition, error, platform);
        if (!ReadField(header, "Scene saved", DataType.Bit1) || header[0].Bits == 0)
            return Result();
        if (!ReadField(header, "OffsetX", DataType.Float) || !ReadField(header, "OffsetY", DataType.Float))
            return Result();

        var packages = GetRuntimeArchives(archive, out complete);
        paths.AddRange(packages.Select(p => p.CurrentFilePath ?? "(unsaved scene HIP)"));
        var loadedIDs = new HashSet<uint>();
        var orderedAssets = new List<(Archive Package, Asset Asset)>();
        foreach (var package in packages)
        {
            var packageAssets = GetAssetsInLoadOrder(package).ToArray();
            // Match PKR_FRIEND_assetIsGameDup's two exempt IDs, preserving repeated references within one package.
            orderedAssets.AddRange(packageAssets.Where(a => !loadedIDs.Contains(a.assetID) || a.assetID is 0x7AB6743A or 0x98A3F56C)
                .Select(a => (package, a)));
            loadedIDs.UnionWith(packageAssets.Select(a => a.assetID));
        }
        var assets = orderedAssets.ToLookup(a => a.Asset.assetType);
        foreach (var entry in AssetOrder)
        {
            foreach (var (package, asset) in assets[entry.Key])
            {
                if (asset is not BaseAsset baseAsset)
                {
                    error = $"INCOMPLETE: [{entry.Key}] 0x{asset.assetID:X8} {asset.assetName} is not decoded as a base asset. Persistence cannot be determined. Mapping stopped at bit {reader.BitPosition}.";
                    return Result();
                }
                if (!IsPersistent(baseAsset))
                    continue;
                var fields = new List<SceneField>();
                int start = reader.BitPosition;
                foreach (var (name, type) in entry.Value)
                    if (!ReadField(fields, name, type))
                    {
                        states.Add(new SceneAssetState(package.CurrentFilePath, entry.Key, asset.assetID, asset.assetName, baseAsset.BaseFlags, !baseAsset.StateIsPersistent, start, fields));
                        return Result();
                    }
                states.Add(new SceneAssetState(package.CurrentFilePath, entry.Key, asset.assetID, asset.assetName, baseAsset.BaseFlags, !baseAsset.StateIsPersistent, start, fields));
            }
        }
        return Result();
    }

    public static string GenerateReport(SceneState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var report = new StringBuilder();
        report.AppendLine($"BFBB {state.SavePlatform} room bit report");
        report.AppendLine($"Room buffer: {state.TotalBits / 8} bytes / {state.TotalBits} bits");
        report.AppendLine("Layout: zSceneSave/zSceneLoad, sInitTable followed by dynamic_types; assets in package then HIP layer/reference order.");
        report.AppendLine("Offsets are zero-based SERIAL bits, relative to this room's Data.");
        report.AppendLine(state.SavePlatform.Endianness() == Endianness.Big
            ? "For serial bit n: Data byte = 4*(n/32) + 3 - ((n%32)/8), byte bit = n%8 (LSB=0)."
            : "For serial bit n: Data byte = n/8, byte bit = n%8 (LSB=0).");
        report.AppendLine("Mapping assumes the exact game archives used by the save.");
        report.AppendLine();
        void AppendField(SceneField field) => report.AppendLine($"- bits {field.BitOffset}..{field.BitOffset + field.BitWidth - 1} [{field.Type}, {field.BitWidth} bits] {field.Name} = {field.FormattedValue}; raw={field.SerialBits()}");
        foreach (var field in state.Header)
            AppendField(field);
        if (state.Header.Count > 0 && !state.IsVisited)
        {
            report.AppendLine("Room has not been saved/visited. zSceneLoad ignores the remaining buffer; no asset state is mapped.");
            return report.ToString();
        }
        report.AppendLine();
        if (state.Packages.Count > 0)
        {
            report.AppendLine("Packages in load order:");
            foreach (var path in state.Packages)
                report.AppendLine($"- {path}");
            if (!state.CompleteContext)
                report.AppendLine("INCOMPLETE CONTEXT: Shared archives were not found. Fields below are a partial single-scene layout and may be shifted.");
            report.AppendLine();
        }
        foreach (var asset in state.Assets)
        {
            report.AppendLine($"[{asset.AssetType}] 0x{asset.AssetID:X8} {asset.Name} (base flags 0x{asset.BaseFlags:X4}{(asset.RuntimePersistent ? "; persistent at runtime" : "")}); source={Path.GetFileName(asset.Source) ?? "(unsaved)"}");
            if (asset.Fields.Count == 0 && state.Error == null)
                report.AppendLine($"- No room bits written by zSceneSave (next bit {asset.BitOffset}).");
            foreach (var field in asset.Fields)
                AppendField(field);
            report.AppendLine();
        }
        if (state.Error != null)
        {
            report.AppendLine(state.Error);
            return report.ToString();
        }
        int remaining = state.TotalBits - state.ConsumedBits;
        int setBits = new BitReader(state.CopyOriginal(), state.SavePlatform.Endianness()).Buffer.Skip(state.ConsumedBits).Count(b => b);
        report.AppendLine($"{(state.CompleteContext ? "Layout decoded" : "Partial layout decoded")}: {state.Assets.Count(a => a.Fields.Count > 0)} assets with saved fields; {state.ConsumedBits} bits consumed (including 65 header bits).");
        report.AppendLine($"Unmapped/padding: {remaining} bits starting at bit {state.ConsumedBits}; {setBits} set. Not interpreted as asset state.");
        if (setBits != 0)
            report.AppendLine("WARNING: Nonzero bits remain beyond the mapped layout. This can indicate missing assets or mismatched game archives; do not treat this as a verified mapping.");
        return report.ToString();
    }

    private static List<Archive> GetRuntimeArchives(Archive sceneArchive, out bool sharedArchivesFound)
    {
        var packages = new List<Archive>();
        var directory = string.IsNullOrEmpty(sceneArchive.CurrentFilePath) ? null : new FileInfo(sceneArchive.CurrentFilePath).Directory;
        var root = directory;
        while (root != null && !File.Exists(Path.Combine(root.FullName, "boot.HIP")))
            root = root.Parent;

        sharedArchivesFound = root != null;
        if (root != null)
        {
            foreach (string relativePath in SharedArchivePaths)
                packages.Add(ReadReportArchive(Path.Combine(root.FullName, relativePath)));
        }

        if (directory != null)
        {
            string hopPath = Path.ChangeExtension(sceneArchive.CurrentFilePath, ".HOP");
            if (File.Exists(hopPath))
                packages.Add(ReadReportArchive(hopPath));
        }
        packages.Add(sceneArchive);
        return packages;
    }

    private static Archive ReadReportArchive(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("A game archive required for room reporting was not found.", path);

        var hip = HipFile.FromPath(path);
        if (hip.game != Game.BFBB || (hip.platform != Platform.GameCube && hip.platform != Platform.PS2))
            throw new InvalidDataException($"Room reporting requires a BFBB GameCube or PS2 archive: {path}");

        // Only base-object types participate in zSceneSave.
        var types = AssetOrder.Keys.ToHashSet();
        var ids = hip.DICT.ATOC.AHDRList.Where(a => types.Contains(a.assetType)).Select(a => a.assetID).ToHashSet();
        hip.DICT.ATOC.AHDRList.RemoveAll(a => !ids.Contains(a.assetID));
        foreach (var layer in hip.DICT.LTOC.LHDRList)
            layer.assetIDlist.RemoveAll(id => !ids.Contains(id));
        var archive = new Archive(hip, path, false, out var errors);
        if (errors.Count != 0)
            throw new InvalidDataException($"Unable to decode report assets in {path}: " +
                string.Join("; ", errors.Select(e => $"{e.assetName}: {e.reason} {e.exception}")));
        return archive;
    }

    private static IEnumerable<Asset> GetAssetsInLoadOrder(Archive archive)
    {
        if (archive.AutoLayers)
            return LayerService.BuildLayers(archive.Assets, archive.Game).SelectMany(l => l.AssetIDs).Select(archive.GetAsset);

        return Enumerable.Range(0, archive.LayerCount).SelectMany(archive.GetLayerAssetIDs).Select(archive.GetAsset);
    }

    private static bool IsPersistent(BaseAsset asset) =>
        asset.StateIsPersistent ||
        asset.assetType is AssetType.TeleportBox or AssetType.Taxi or AssetType.FlythroughObject ||
        asset is DynaGObjectTaskBox taskBox && taskBox.Persistent;

    internal static int BitWidth(DataType dataType) => dataType switch
    {
        DataType.Bit1 => 1,
        DataType.Bit7 => 7,
        DataType.U8 => 8,
        DataType.U16 or DataType.S16 => 16,
        DataType.U32 or DataType.Float => 32,
        _ => throw new ArgumentOutOfRangeException(nameof(dataType))
    };

    public enum DataType
    {
        Bit1,
        Bit7,
        U8,
        U16,
        S16,
        U32,
        Float,
    }

    public static (string, DataType)[] EmptyFormat => [];
    public static (string, DataType)[] BaseFormat => [("Enabled", DataType.Bit1)];
    public static (string, DataType)[] TimerFormat => BaseFormat.Concat([("State", DataType.U8), ("Seconds Left", DataType.Float)]).ToArray();
    public static (string, DataType)[] CounterFormat => BaseFormat.Concat([("State", DataType.U8), ("Count", DataType.S16)]).ToArray();
    public static (string, DataType)[] EntFormat => BaseFormat.Concat([("Visible", DataType.Bit1)]).ToArray();
    public static (string, DataType)[] PickupFormat => EntFormat.Concat([("State", DataType.Bit7), ("Pickup flags bit 1", DataType.Bit1)]).ToArray();
    public static (string, DataType)[] ButtonFormat => EntFormat.Concat([("State is 3 (pressed)", DataType.Bit1), ("State is 1 (pressing)", DataType.Bit1)]).ToArray();
    public static (string, DataType)[] DestructibleObjectFormat => EntFormat.Concat([("State", DataType.U32)]).ToArray();
    public static (string, DataType)[] TeleportBoxFormat => EntFormat.Concat([("Open", DataType.Bit1), ("Current Player State", DataType.U32)]).ToArray();
    public static (string, DataType)[] TaskBoxFormat => [("State", DataType.U8)];

    public static Dictionary<AssetType, (string, DataType)[]> AssetOrder => new Dictionary<AssetType, (string, DataType)[]>
    {
        { AssetType.Trigger, EntFormat },
        { AssetType.MovePoint, BaseFormat },
        { AssetType.Pickup, PickupFormat },
        { AssetType.SimpleObject, EntFormat },
        { AssetType.ParticleSystem, EmptyFormat },
        { AssetType.ParticleEmitter, EmptyFormat },
        { AssetType.Track, EmptyFormat },
        { AssetType.Platform, EntFormat },
        { AssetType.Pendulum, EntFormat },
        { AssetType.Hangable, EntFormat },
        { AssetType.DestructibleObject, DestructibleObjectFormat },
        { AssetType.Boulder, EmptyFormat },
        { AssetType.NPC, EmptyFormat },
        { AssetType.Button, ButtonFormat },
        { AssetType.Player, EmptyFormat },
        { AssetType.Timer, TimerFormat },
        { AssetType.Counter, CounterFormat },
        { AssetType.SFX, BaseFormat },
        { AssetType.Group, BaseFormat },
        { AssetType.Portal, BaseFormat },
        { AssetType.Camera, BaseFormat },
        { AssetType.Surface, BaseFormat },
        { AssetType.Gust, BaseFormat },
        { AssetType.Volume, BaseFormat },
        { AssetType.Conditional, BaseFormat },
        { AssetType.LobMaster, EmptyFormat },
        { AssetType.Environment, BaseFormat },
        { AssetType.Dispatcher, BaseFormat },
        { AssetType.UserInterface, EntFormat },
        { AssetType.UserInterfaceFont, EntFormat },
        { AssetType.Fog, BaseFormat },
        { AssetType.Light, BaseFormat },
        { AssetType.CutsceneManager, EmptyFormat },
        { AssetType.ElectricArcGenerator, EntFormat },
        { AssetType.Script, BaseFormat },
        { AssetType.DiscoFloor, EmptyFormat },
        { AssetType.TeleportBox, TeleportBoxFormat },
        { AssetType.BusStop, EmptyFormat },
        { AssetType.TextBox, EmptyFormat },
        { AssetType.TalkBox, EmptyFormat },
        { AssetType.TaskBox, TaskBoxFormat },
        { AssetType.BoulderGenerator, EmptyFormat },
        { AssetType.Taxi, BaseFormat },
        { AssetType.HUDModel, EmptyFormat },
        { AssetType.HUDMeterFont, EmptyFormat },
        { AssetType.HUDMeterUnit, EmptyFormat },
        { AssetType.HUDText, EmptyFormat },
        { AssetType.BungeeHook, EmptyFormat },
        { AssetType.FlythroughObject, BaseFormat },
        { AssetType.CameraTweak, BaseFormat },
    };
}