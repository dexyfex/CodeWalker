using System.IO;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.WIC;

namespace CodeWalker.Utils
{
    public class TextureLoader
    {
        /// <summary>
        /// Loads an image file with WIC and creates an immutable RGBA texture from it.
        /// </summary>
        public static ID3D11Texture2D LoadTexture(ID3D11Device device, string filename)
        {
            using var factory = new IWICImagingFactory();
            using var decoder = factory.CreateDecoderFromFileName(filename, FileAccess.Read, DecodeOptions.CacheOnDemand);
            using var frame = decoder.GetFrame(0);
            using var converter = factory.CreateFormatConverter();
            converter.Initialize(frame, PixelFormat.Format32bppPRGBA, BitmapDitherType.None, null, 0.0, BitmapPaletteType.Custom);

            var size = converter.Size;
            var stride = (uint)size.Width * 4;
            var pixels = new byte[stride * size.Height];
            converter.CopyPixels(stride, pixels);
            return device.CreateTexture2D(pixels, Format.R8G8B8A8_UNorm, (uint)size.Width, (uint)size.Height, 1, 1,
                BindFlags.ShaderResource, ResourceOptionFlags.None, ResourceUsage.Immutable, CpuAccessFlags.None);
        }
    }
}
