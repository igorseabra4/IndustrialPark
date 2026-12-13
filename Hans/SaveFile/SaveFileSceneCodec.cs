using HipHopFile;
using System;
using System.IO;
using System.Linq;

namespace IndustrialPark.SaveFile;

public static partial class SaveFileScene
{
    private static readonly string[] SharedArchivePaths =
        { "font.HIP", "boot.HIP", "plat.HIP", @"mn\mnu4.HIP", @"mn\mnu5.HIP" };

    public static string ValidateGameFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            throw new ArgumentException("Select the extracted BFBB game files folder.", nameof(folder));
        string root = Path.GetFullPath(folder);
        if (!File.Exists(Path.Combine(root, "boot.HIP")) && Directory.Exists(Path.Combine(root, "files")))
            root = Path.Combine(root, "files");
        foreach (string relative in SharedArchivePaths)
        {
            string path = Path.Combine(root, relative);
            if (!File.Exists(path))
                throw new FileNotFoundException("The selected game folder is missing a required shared archive.", path);
        }
        return root;
    }

    private static string SceneArchivePath(string root, string sceneID)
    {
        if (sceneID == null || sceneID.Length != 4 || !sceneID.All(c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9'))
            throw new ArgumentException("Scene ID must contain four uppercase ASCII letters or digits.", nameof(sceneID));
        string path = Path.Combine(root, sceneID.Substring(0, 2), sceneID + ".HIP");
        if (!File.Exists(path))
            throw new FileNotFoundException($"The selected game folder does not contain the HIP for scene {sceneID}.", path);
        return path;
    }

    public static SceneState Read(Section_Scene scene, string gameFolder)
    {
        ArgumentNullException.ThrowIfNull(scene);
        string root = ValidateGameFolder(gameFolder);
        string path = SceneArchivePath(root, scene.SceneID.ToUpperInvariant());
        var archive = ReadReportArchive(path);
        return Read(archive, scene.SavePlatform, scene.Data);
    }

    internal static byte[] ConvertSerialWords(byte[] data, Endianness source, Endianness target)
    {
        if (data.Length % 4 != 0)
            throw new InvalidDataException("Serial buffers must contain complete 32-bit words.");
        using var reader = new EndianBinaryReader(data, source);
        using var writer = new EndianBinaryWriter(target);
        while (!reader.EndOfStream)
            writer.Write(reader.ReadUInt32());
        return writer.ToArray();
    }

    public static byte[] ConvertTo(Section_Scene scene, Platform platform, string gameFolder)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (scene.SavePlatform.Endianness() == platform.Endianness())
            return scene.Data.ToArray();
        byte[] result = ConvertSerialWords(scene.Data, scene.SavePlatform.Endianness(), platform.Endianness());
        if (!new BitReader(scene.Data, scene.SavePlatform.Endianness()).ReadBit())
            return result;
        var state = Read(scene, gameFolder);
        if (state.Error != null || !state.CompleteContext)
            throw new InvalidDataException("Cannot convert an incomplete scene layout.");
        foreach (var field in state.AllFields)
            field.WriteTo(result, platform.Endianness());
        return result;
    }

    public static byte[] Write(SceneState state, string gameFolder)
    {
        ArgumentNullException.ThrowIfNull(state);
        string root = ValidateGameFolder(gameFolder);
        if (string.IsNullOrEmpty(state.SceneID))
            throw new InvalidOperationException("The scene state has no scene ID.");
        if (state.Error != null)
            throw new InvalidDataException("Cannot write an incomplete scene layout.");
        bool originalVisited = new BitReader(state.CopyOriginal(), state.SavePlatform.Endianness()).ReadBit();
        if (state.IsVisited != originalVisited)
            throw new InvalidOperationException("Changing the scene visited flag is not supported.");
        var section = new Section_Scene { SceneID = state.SceneID.ToUpperInvariant(), Data = state.CopyOriginal(), SavePlatform = state.SavePlatform };
        var current = Read(section, root);
        if (current.Error != null || (state.IsVisited && (!state.CompleteContext || !current.CompleteContext)))
            throw new InvalidDataException("Cannot write an incomplete scene layout.");
        if (!SameLayout(state, current))
            throw new InvalidDataException("The scene layout no longer matches the selected game folder.");

        byte[] result = state.CopyOriginal();
        foreach (var field in state.AllFields)
            field.WriteTo(result);
        return result;
    }

    public static void Apply(Section_Scene section, SceneState state, string gameFolder)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(state);
        if (!string.Equals(section.SceneID, state.SceneID, StringComparison.OrdinalIgnoreCase) || section.SavePlatform != state.SavePlatform)
            throw new InvalidOperationException("The scene state belongs to a different section or platform.");
        if (!section.Data.SequenceEqual(state.CopyOriginal()))
            throw new InvalidOperationException("The scene section changed since its state was read.");
        section.Data = Write(state, gameFolder);
    }

    private static bool SameLayout(SceneState a, SceneState b)
    {
        if (a.ConsumedBits != b.ConsumedBits || a.Header.Count != b.Header.Count || a.Assets.Count != b.Assets.Count)
            return false;
        for (int i = 0; i < a.Assets.Count; i++)
        {
            var left = a.Assets[i];
            var right = b.Assets[i];
            if (left.AssetID != right.AssetID || left.AssetType != right.AssetType ||
                left.BitOffset != right.BitOffset || left.BaseFlags != right.BaseFlags ||
                left.RuntimePersistent != right.RuntimePersistent ||
                !string.Equals(Path.GetFileName(left.Source), Path.GetFileName(right.Source), StringComparison.OrdinalIgnoreCase))
                return false;
        }
        var first = a.AllFields.ToArray();
        var second = b.AllFields.ToArray();
        return first.Length == second.Length && first.Zip(second).All(pair =>
            pair.First.Name == pair.Second.Name && pair.First.Type == pair.Second.Type && pair.First.BitOffset == pair.Second.BitOffset);
    }
}
