using CoreGraphics;
using UIKit;

namespace SecureWallet.Platforms.iOS;

internal static class PdfPreview
{
    public static (byte[] Image, int PageCount) Render(byte[] bytes, int pageNumber)
    {
        using var provider = new CGDataProvider(bytes);
        using var pdf = new CGPDFDocument(provider);
        var count = checked((int)pdf.Pages);
        if (count == 0 || pageNumber < 0 || pageNumber >= count) throw new InvalidDataException("Invalid PDF page.");
        using var page = pdf.GetPage(pageNumber + 1) ?? throw new InvalidDataException("PDF page unavailable.");
        var bounds = page.GetBoxRect(CGPDFBox.Media);
        if (bounds.Width <= 0 || bounds.Height <= 0) throw new InvalidDataException("Invalid PDF page size.");
        var scale = Math.Min(2.0, 1800.0 / Math.Max((double)bounds.Width, (double)bounds.Height));
        var size = new CGSize(Math.Max(1, (double)bounds.Width * scale), Math.Max(1, (double)bounds.Height * scale));
        using var format = new UIGraphicsImageRendererFormat { Scale = 1, Opaque = true };
        using var renderer = new UIGraphicsImageRenderer(size, format);
        using var image = renderer.CreateImage(rendererContext =>
        {
            var context = rendererContext.CGContext;
            context.SetFillColor(UIColor.White.CGColor);
            context.FillRect(new CGRect(CGPoint.Empty, size));
            context.TranslateCTM(0, size.Height);
            context.ScaleCTM(1, -1);
            context.ConcatCTM(page.GetDrawingTransform(CGPDFBox.Media, new CGRect(CGPoint.Empty, size), 0, true));
            context.DrawPDFPage(page);
        });
        using var data = image.AsPNG() ?? throw new InvalidDataException("Could not render PDF.");
        return (data.ToArray(), count);
    }
}
