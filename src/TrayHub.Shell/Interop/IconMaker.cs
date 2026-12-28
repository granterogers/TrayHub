using System.Runtime.InteropServices;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrayHub.Shell;

/// <summary>Turns pixels into a Windows icon.</summary>
internal static unsafe partial class IconMaker
{
    // Source: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-createiconfromresourceex
    private const uint IconVersion = 0x00030000;

    /// <summary>The caller destroys the icon. Pixels are 0xAARRGGBB, top row first.</summary>
    public static HICON Create(uint[] pixels, int size)
    {
        // An icon image is a BITMAPINFOHEADER (40 bytes), the pixels bottom row first, then a 1-bit mask whose
        // rows are padded to 4 bytes. The height counts both. The mask can stay zero, as the pixels carry alpha.
        // Source: https://learn.microsoft.com/en-us/previous-versions/ms997538(v=msdn.10)
        const int Header = 40;
        int maskStride = (size + 31) / 32 * 4;
        byte[] image = new byte[Header + pixels.Length * 4 + maskStride * size];
        Span<int> header = MemoryMarshal.Cast<byte, int>(image.AsSpan(0, Header));
        (header[0], header[1], header[2]) = (Header, size, size * 2);
        header[3] = 1 | 32 << 16;   // One plane, 32 bits per pixel.
        Span<uint> body = MemoryMarshal.Cast<byte, uint>(image.AsSpan(Header, pixels.Length * 4));
        for (int row = 0; row < size; row++)
        {
            pixels.AsSpan(row * size, size).CopyTo(body[((size - 1 - row) * size)..]);
        }

        fixed (byte* bits = image)
        {
            return new HICON((void*)CreateIconFromResourceEx(bits, (uint)image.Length, 1, IconVersion, size, size, 0));
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint CreateIconFromResourceEx(byte* bits, uint length, int isIcon, uint version, int width, int height, uint flags);
}
