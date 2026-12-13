using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using POSBilling.Common.Helpers;

namespace POSBilling.Desktop.Helpers;

public static class ImageHelper
{
    private const int MaxDimension = 320;
    private const long JpegQuality = 85L;

    /// <summary>
    /// Safely imports, resizes, and compresses an image into the dedicated internal ProductImages folder.
    /// Returns the standardized relative filename (e.g. "prod_12_20260915_a1b2c3.jpg") to store in the database.
    /// </summary>
    public static string? SaveAndOptimizeProductImage(string? sourceFilePath, int? productId = null)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath)) return null;

        var imagesDir = AppPathHelper.GetProductImagesDirectory();

        // 1. If it's already a relative filename in the internal storage, keep it
        var filenameOnly = Path.GetFileName(sourceFilePath);
        var existingInStorage = Path.Combine(imagesDir, filenameOnly);
        if (string.Equals(sourceFilePath, filenameOnly, StringComparison.OrdinalIgnoreCase) && File.Exists(existingInStorage))
        {
            return filenameOnly;
        }

        if (!File.Exists(sourceFilePath))
        {
            return null;
        }

        try
        {
            // Read bytes into MemoryStream to avoid holding file locks on source file
            byte[] fileBytes = File.ReadAllBytes(sourceFilePath);
            using var ms = new MemoryStream(fileBytes);
            using var originalImage = Image.FromStream(ms);

            int originalWidth = originalImage.Width;
            int originalHeight = originalImage.Height;

            // Calculate resized dimensions keeping aspect ratio (max 320px)
            int targetWidth = originalWidth;
            int targetHeight = originalHeight;

            if (originalWidth > MaxDimension || originalHeight > MaxDimension)
            {
                if (originalWidth > originalHeight)
                {
                    targetWidth = MaxDimension;
                    targetHeight = (int)Math.Round((double)originalHeight * MaxDimension / originalWidth);
                }
                else
                {
                    targetHeight = MaxDimension;
                    targetWidth = (int)Math.Round((double)originalWidth * MaxDimension / originalHeight);
                }
            }

            if (targetWidth < 1) targetWidth = 1;
            if (targetHeight < 1) targetHeight = 1;

            using var optimizedBitmap = new Bitmap(targetWidth, targetHeight, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(optimizedBitmap))
            {
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.White);
                g.DrawImage(originalImage, new Rectangle(0, 0, targetWidth, targetHeight));
            }

            // Generate unique, clean filename: prod_{id}_{timestamp}_{guid}.jpg
            var pId = productId.HasValue && productId.Value > 0 ? productId.Value.ToString() : "new";
            var uniqueSuffix = Guid.NewGuid().ToString("N").Substring(0, 6);
            var newFileName = $"prod_{pId}_{DateTime.Now:yyyyMMdd_HHmmss}_{uniqueSuffix}.jpg";
            var targetPath = Path.Combine(imagesDir, newFileName);

            // Save as optimized JPEG
            var encoder = GetEncoder(ImageFormat.Jpeg);
            using var encoderParams = new EncoderParameters(1);
            encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, JpegQuality);

            if (encoder != null)
            {
                optimizedBitmap.Save(targetPath, encoder, encoderParams);
            }
            else
            {
                optimizedBitmap.Save(targetPath, ImageFormat.Jpeg);
            }

            return newFileName;
        }
        catch
        {
            // If image processing fails, fallback to standard copy
            try
            {
                var fallbackExt = Path.GetExtension(sourceFilePath);
                var pId = productId.HasValue && productId.Value > 0 ? productId.Value.ToString() : "new";
                var uniqueSuffix = Guid.NewGuid().ToString("N").Substring(0, 6);
                var newFileName = $"prod_{pId}_{DateTime.Now:yyyyMMdd_HHmmss}_{uniqueSuffix}{fallbackExt}";
                var targetPath = Path.Combine(imagesDir, newFileName);
                File.Copy(sourceFilePath, targetPath, true);
                return newFileName;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Safely deletes a product image from the internal ProductImages directory.
    /// </summary>
    public static void DeleteProductImage(string? relativeOrFullPath)
    {
        if (string.IsNullOrWhiteSpace(relativeOrFullPath)) return;

        try
        {
            var fullPath = AppPathHelper.ResolveProductImagePath(relativeOrFullPath);
            if (!string.IsNullOrEmpty(fullPath) && File.Exists(fullPath))
            {
                // Only delete if it resides inside the internal ProductImages directory
                var imagesDir = AppPathHelper.GetProductImagesDirectory();
                if (fullPath.StartsWith(imagesDir, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(fullPath);
                }
            }
        }
        catch { }
    }

    private static ImageCodecInfo? GetEncoder(ImageFormat format)
    {
        var codecs = ImageCodecInfo.GetImageEncoders();
        foreach (var codec in codecs)
        {
            if (codec.FormatID == format.Guid)
            {
                return codec;
            }
        }
        return null;
    }
}
