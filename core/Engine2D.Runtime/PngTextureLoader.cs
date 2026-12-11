using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Engine2D.Graphics;

namespace Engine2D.Runtime;

/// <summary>Decodes PNG files into the RGBA byte format consumed by the existing Veldrid renderer.</summary>
internal static class PngTextureLoader
{
    public static TextureData Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Only PNG sprite textures are supported by Engine2D v1.");

        using Image source = Image.FromFile(path, useEmbeddedColorManagement: false);
        if (source.Width is < 1 or > 8192 || source.Height is < 1 or > 8192)
            throw new InvalidDataException("PNG dimensions must be between 1 and 8192 pixels.");
        using var bitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (System.Drawing.Graphics graphics = System.Drawing.Graphics.FromImage(bitmap))
        {
            graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            graphics.DrawImage(source, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
        }

        Rectangle area = new(0, 0, bitmap.Width, bitmap.Height);
        BitmapData data = bitmap.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int rowBytes = checked(bitmap.Width * 4);
            byte[] rgba = new byte[checked(rowBytes * bitmap.Height)];
            byte[] bgra = new byte[rowBytes];
            for (int y = 0; y < bitmap.Height; y++)
            {
                IntPtr row = IntPtr.Add(data.Scan0, y * data.Stride);
                Marshal.Copy(row, bgra, 0, rowBytes);
                int offset = y * rowBytes;
                for (int x = 0; x < bitmap.Width; x++)
                {
                    int pixel = x * 4;
                    rgba[offset + pixel] = bgra[pixel + 2];
                    rgba[offset + pixel + 1] = bgra[pixel + 1];
                    rgba[offset + pixel + 2] = bgra[pixel];
                    rgba[offset + pixel + 3] = bgra[pixel + 3];
                }
            }
            return new TextureData(bitmap.Width, bitmap.Height, rgba);
        }
        finally { bitmap.UnlockBits(data); }
    }
}
