using System.Drawing;

namespace IndustrialPark.Assets;

internal static class AssetReferenceDisplay
{
    internal static Color MissingBackColor => Color.Red;

    internal static bool IsMissing(AssetID assetID) =>
        assetID != 0 && Program.ArchiveManager.ArchiveEditorContainingAsset((uint)assetID) == null;
}
