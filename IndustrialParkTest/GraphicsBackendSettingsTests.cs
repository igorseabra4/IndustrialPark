using IndustrialPark;
using Newtonsoft.Json;
using Xunit;

namespace IndustrialParkTest;

public class GraphicsBackendSettingsTests
{
    [Theory]
    [InlineData(GraphicsBackend.Automatic)]
    [InlineData(GraphicsBackend.Direct3D12)]
    [InlineData(GraphicsBackend.Vulkan)]
    public void BackendRoundTripsThroughSettings(GraphicsBackend backend)
    {
        string json = JsonConvert.SerializeObject(new IPSettings { GraphicsBackend = backend });

        Assert.Contains($"\"GraphicsBackend\":\"{backend}\"", json);
        Assert.Equal(backend, JsonConvert.DeserializeObject<IPSettings>(json).GraphicsBackend);
    }

    [Fact]
    public void MissingBackendDefaultsToAutomatic()
    {
        Assert.Equal(GraphicsBackend.Automatic, JsonConvert.DeserializeObject<IPSettings>("{}").GraphicsBackend);
    }
}
