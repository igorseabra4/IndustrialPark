using HipHopFile;
using IndustrialPark.ArchiveEditors;
using IndustrialPark.Archives;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace IndustrialParkTest;

public class AssetTypeCompatibilityTests
{
    [Theory]
    [InlineData(Game.Scooby)]
    [InlineData(Game.BFBB)]
    [InlineData(Game.ROTU)]
    [InlineData(Game.RatProto)]
    public void KnownGamesUseTheirOwnAssetTypeSet(Game game)
    {
        HashSet<AssetType> expected = game switch
        {
            Game.Scooby => AssetTypes.ScoobyAssetTypes,
            Game.BFBB => AssetTypes.BfbbAssetTypes,
            Game.ROTU => AssetTypes.RotuAssetTypes,
            Game.RatProto => AssetTypes.RatProtoAssetTypes,
            _ => throw new ArgumentOutOfRangeException(nameof(game))
        };

        foreach (var type in Enum.GetValues<AssetType>())
            Assert.Equal(type is AssetType.Custom or AssetType.CustomDyna || expected.Contains(type),
                AssetTypes.IsSupported(game, type));
    }

    [Fact]
    public void SharedMovieAndIncrediblesGameAcceptsEitherSet()
    {
        Assert.NotEmpty(AssetTypes.MovieAssetTypes.Except(AssetTypes.IncrediblesAssetTypes));
        Assert.NotEmpty(AssetTypes.IncrediblesAssetTypes.Except(AssetTypes.MovieAssetTypes));

        foreach (var type in Enum.GetValues<AssetType>())
            Assert.Equal(type is AssetType.Custom or AssetType.CustomDyna ||
                AssetTypes.MovieAssetTypes.Contains(type) || AssetTypes.IncrediblesAssetTypes.Contains(type),
                AssetTypes.IsSupported(Game.Incredibles, type));
    }

    [Theory]
    [InlineData(Game.Unknown)]
    [InlineData((Game)999)]
    public void UnknownGameHasUnknownCompatibility(Game game)
    {
        Assert.Null(AssetTypes.IsSupported(game, AssetType.Texture));
        Assert.Null(AssetTypes.IsSupported(game, AssetType.BSP));
    }

    [Fact]
    public void WarningListsDistinctUnsupportedTypesOnly()
    {
        var warning = ArchiveEditor.GetAssetTypeWarning(Game.BFBB, [AssetType.Texture, AssetType.BSP, AssetType.BSP]);

        Assert.Contains("BFBB", warning);
        Assert.Contains("BSP", warning);
        Assert.DoesNotContain("Texture", warning);
        Assert.Equal(1, warning.Split("BSP").Length - 1);
        Assert.Null(ArchiveEditor.GetAssetTypeWarning(Game.BFBB, [AssetType.Texture]));
        Assert.Null(ArchiveEditor.GetAssetTypeWarning(Game.Unknown, []));
        Assert.Null(ArchiveEditor.GetAssetTypeWarning(Game.Unknown, [AssetType.Texture, AssetType.BSP]));
        Assert.Null(ArchiveEditor.GetAssetTypeWarning((Game)999, [AssetType.Texture, AssetType.BSP]));
    }

    [Fact]
    public void SharedGameWarnsOnlyForTypesUnsupportedByBothTitles()
    {
        var movieOnly = AssetTypes.MovieAssetTypes.Except(AssetTypes.IncrediblesAssetTypes).First();
        var incrediblesOnly = AssetTypes.IncrediblesAssetTypes.Except(AssetTypes.MovieAssetTypes).First();
        var unsupported = Enum.GetValues<AssetType>().First(type =>
            type is not AssetType.Custom and not AssetType.CustomDyna &&
            !AssetTypes.MovieAssetTypes.Contains(type) && !AssetTypes.IncrediblesAssetTypes.Contains(type));

        Assert.Null(ArchiveEditor.GetAssetTypeWarning(Game.Incredibles, [movieOnly, incrediblesOnly, AssetType.Texture]));

        var warning = ArchiveEditor.GetAssetTypeWarning(Game.Incredibles, [movieOnly, incrediblesOnly, unsupported, unsupported]);
        Assert.Contains("SpongeBob Movie or The Incredibles", warning);
        Assert.Contains(unsupported.ToString(), warning);
        Assert.DoesNotContain(movieOnly.ToString(), warning);
        Assert.DoesNotContain(incrediblesOnly.ToString(), warning);
        Assert.Equal(1, warning.Split(unsupported.ToString()).Length - 1);
    }
}
