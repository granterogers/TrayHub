using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace TrayHub.App;

/// <summary>Turns icon pixels into a picture for a page.</summary>
internal static class IconPicture
{
    /// <param name="pixels">0xAARRGGBB, without premultiplied alpha.</param>
    public static ImageSource From(uint[] pixels, int size)
    {
        // The bitmap wants blue, green, red and alpha, with the colours already multiplied by alpha.
        // Source: https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.media.imaging.writeablebitmap
        byte[] bytes = new byte[pixels.Length * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            uint alpha = pixels[i] >> 24;
            for (int channel = 0; channel < 3; channel++)
            {
                bytes[i * 4 + channel] = (byte)((pixels[i] >> channel * 8 & 0xFF) * alpha / 255);
            }

            bytes[i * 4 + 3] = (byte)alpha;
        }

        WriteableBitmap bitmap = new(size, size);
        bytes.CopyTo(bitmap.PixelBuffer);
        bitmap.Invalidate();
        return bitmap;
    }
}
