using IndustrialPark.Archives;
using IndustrialPark.Models;
using RenderWareFile;
using RenderWareFile.Sections;
using System;
using System.IO;
using Xunit;

namespace IndustrialParkTest;

public class BspImportTests
{
    [Theory]
    [InlineData(1, false, true)]
    [InlineData(5, false, true)]
    [InlineData(1, true, true)]
    [InlineData(5, true, true)]
    [InlineData(1, false, false)]
    [InlineData(5, false, false)]
    [InlineData(1, true, false)]
    [InlineData(5, true, false)]
    public void ImportsBspWithSelectedNormals(byte majorVersion, bool normals, bool sourceNormals)
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.obj");
        try
        {
            string face = sourceNormals ? "vn 0 0 1\nf 1/1/1 2/2/1 3/3/1" : "f 1/1 2/2 3/3";
            File.WriteAllText(path, $"""
                v 0 0 0
                v 1 0 0
                v 0 1 0
                vt 0 0
                vt 1 0
                vt 0 1
                {face}
                """);
            var settings = new ImportModelSettings
            {
                Normals = normals,
                VertexColors = true,
                TexCoords = true,
                IgnoreMeshColors = true,
                CollTree = true
            };
            var bsp = Assimp_IO.CreateBSPFromAssimp(path, settings);
            var data = ReadFileMethods.ExportRenderWareFile(bsp, new RWVersion(3, majorVersion));
            var world = Assert.IsType<World_000B>(Assert.Single(ReadFileMethods.ReadRenderWareFile(data)));
            var sector = Assert.IsType<AtomicSector_0009>(world.firstWorldChunk).atomicSectorStruct;
            Assert.Single(sector.triangleArray);
            Assert.Equal(3, sector.vertexArray.Length);
            Assert.Equal(3, sector.colorArray.Length);
            Assert.Equal(3, sector.uvArray.Length);
            Assert.Equal(44 + 3 * (normals ? 28 : 24) + 8, sector.sectionSize);
            Assert.Equal(normals ? 12 : 0, sector.packedNormals.Length);
            if (normals)
                Assert.Equal(new byte[] { 0, 0, 127, 0 }, sector.packedNormals[..4]);
            Assert.Equal(data, ReadFileMethods.ExportRenderWareFile(world, new RWVersion(3, majorVersion)));
            Assert.True(world.worldStruct.worldFlags.HasFlag(WorldFlags.HasVertexPositions));
            Assert.Equal(normals, world.worldStruct.worldFlags.HasFlag(WorldFlags.HasNormals));
            Assert.Equal(normals, world.worldStruct.worldFlags.HasFlag(WorldFlags.UseLighting));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
