using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using IndustrialPark.Sdl;
using SDL3;
using RWTextureAddressMode = RenderWareFile.Sections.TextureAddressMode;

namespace IndustrialPark;

public static class TextureRenderer
{
    public static RenderTexture CreateWhiteDefault(SharpDevice device) =>
        device.CreateGeneratedTexture(1, 1, [255, 255, 255, 255]);

    public static RenderTexture CreateArrowDefault(SharpDevice device, int size = 128)
    {
        var pixels = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            int row = y % (size / 2);
            for (int x = 0; x < size; x++)
            {
                bool arrow = x < size / 2
                    ? x >= row && x < row + 4
                    : x >= size - row - 4 && x < size - row;
                int offset = (y * size + x) * 4;
                byte color = arrow ? (byte)0 : (byte)255;
                pixels[offset] = pixels[offset + 1] = pixels[offset + 2] = color;
                pixels[offset + 3] = 255;
            }
        }
        return device.CreateGeneratedTexture(size, size, pixels);
    }

    public static RenderTexture CreateTextureFromBitmap(SharpDevice device, Bitmap bitmap, bool generateMipmaps = true)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        using (bitmap)
        {
            int width = bitmap.Width;
            int height = bitmap.Height;
            var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int rowBytes = checked(width * 4);
                var pixels = new byte[checked(rowBytes * height)];
                for (int y = 0; y < height; y++)
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, y * rowBytes, rowBytes);
                return generateMipmaps
                    ? device.CreateGeneratedTexture(width, height, pixels)
                    : device.CreateTexture(width, height, [pixels]);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }
    }

    public static RenderTexture CreateTextureFromBgraMipmaps(this SharpDevice device, int width, int height,
        byte[][] mipmaps, RWTextureAddressMode addressU, RWTextureAddressMode addressV)
    {
        var settings = new SdlSamplerSettings(AddressMode(addressU), AddressMode(addressV),
            addressU == RWTextureAddressMode.TEXTUREADDRESSBORDER,
            addressV == RWTextureAddressMode.TEXTUREADDRESSBORDER);
        return device.CreateTexture(width, height, mipmaps, settings);
    }

    private static SDL.GPUSamplerAddressMode AddressMode(RWTextureAddressMode mode) => mode switch
    {
        RWTextureAddressMode.TEXTUREADDRESSBORDER or RWTextureAddressMode.TEXTUREADDRESSCLAMP =>
            SDL.GPUSamplerAddressMode.ClampToEdge,
        RWTextureAddressMode.TEXTUREADDRESSMIRROR => SDL.GPUSamplerAddressMode.MirroredRepeat,
        _ => SDL.GPUSamplerAddressMode.Repeat
    };
}
