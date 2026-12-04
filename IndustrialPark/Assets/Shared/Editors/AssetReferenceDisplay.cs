using System.Drawing;

namespace IndustrialPark.Assets;

internal static class AssetReferenceDisplay
{
    internal static Color MissingBackColor => Program.IsDarkMode ? Color.FromArgb(110, 95, 0) : Color.Yellow;
    internal static Color MissingForeColor => Program.IsDarkMode ? Color.White : Color.Black;
    internal const string MissingToolTip = "Asset not found in open archives.";

    internal static bool IsMissing(AssetID assetID) =>
        assetID != 0 && Program.ArchiveManager.ArchiveEditorContainingAsset((uint)assetID) == null;
}
