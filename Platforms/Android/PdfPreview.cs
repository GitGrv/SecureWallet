using System.Runtime.InteropServices;
using Android.Graphics;
using Android.Graphics.Pdf;
using Android.OS;
using Microsoft.Win32.SafeHandles;

namespace SecureWallet.Platforms.Android;

internal static class PdfPreview
{
    [DllImport("libc", SetLastError = true)]
    private static extern int memfd_create(string name, uint flags);

    [DllImport("libc")]
    private static extern int close(int fd);

    public static (byte[] Image, int PageCount) Render(byte[] bytes, int pageNumber)
    {
        var fd = memfd_create("securewallet-pdf", 1);
        if (fd < 0) throw new IOException("Could not prepare PDF preview.");
        try
        {
            using (var handle = new SafeFileHandle((IntPtr)fd, ownsHandle: false))
            using (var stream = new FileStream(handle, FileAccess.Write))
            {
                stream.Write(bytes);
                stream.Flush();
            }
            using var descriptor = ParcelFileDescriptor.AdoptFd(fd)!;
            fd = -1;
            using var renderer = new PdfRenderer(descriptor);
            if (renderer.PageCount == 0) throw new InvalidDataException("The PDF has no pages.");
            using var page = renderer.OpenPage(pageNumber)!;
            var scale = Math.Min(2.0, 1800.0 / Math.Max(page.Width, page.Height));
            using var bitmap = Bitmap.CreateBitmap(Math.Max(1, (int)(page.Width * scale)), Math.Max(1, (int)(page.Height * scale)), Bitmap.Config.Argb8888!)!;
            bitmap.EraseColor(global::Android.Graphics.Color.White);
            page.Render(bitmap, null, null, PdfRenderMode.ForDisplay);
            using var output = new MemoryStream();
            bitmap.Compress(Bitmap.CompressFormat.Png!, 100, output);
            return (output.ToArray(), renderer.PageCount);
        }
        finally { if (fd >= 0) close(fd); }
    }
}
