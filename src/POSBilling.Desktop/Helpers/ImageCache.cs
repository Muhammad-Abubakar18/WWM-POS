using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using POSBilling.Common.Helpers;

namespace POSBilling.Desktop.Helpers;

public static class ImageCache
{
    private static readonly ConcurrentDictionary<string, Image?> _cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns a cached Image from memory in 0ms, or loads it once from disk into memory.
    /// Safely handles relative filenames, missing files, and non-blocking reads.
    /// </summary>
    public static Image? GetThumbnail(string? rawImagePath)
    {
        if (string.IsNullOrWhiteSpace(rawImagePath)) return null;

        var fullPath = AppPathHelper.ResolveProductImagePath(rawImagePath);
        if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
        {
            return null;
        }

        return _cache.GetOrAdd(fullPath, path =>
        {
            try
            {
                // Read into MemoryStream to avoid file locking
                byte[] bytes = File.ReadAllBytes(path);
                using var ms = new MemoryStream(bytes);
                using var orig = Image.FromStream(ms);

                if (orig.Width <= 240 && orig.Height <= 180)
                {
                    return new Bitmap(orig);
                }

                int maxW = 200, maxH = 150;
                float ratio = Math.Min((float)maxW / orig.Width, (float)maxH / orig.Height);
                int targetW = Math.Max(1, (int)(orig.Width * ratio));
                int targetH = Math.Max(1, (int)(orig.Height * ratio));

                var thumb = new Bitmap(targetW, targetH);
                using (var g = Graphics.FromImage(thumb))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(orig, 0, 0, targetW, targetH);
                }
                return thumb;
            }
            catch
            {
                return null;
            }
        });
    }

    /// <summary>
    /// Evicts an image from the memory cache (e.g. when a product image is updated).
    /// </summary>
    public static void Invalidate(string? rawImagePath)
    {
        if (string.IsNullOrWhiteSpace(rawImagePath)) return;

        var fullPath = AppPathHelper.ResolveProductImagePath(rawImagePath);
        if (!string.IsNullOrEmpty(fullPath) && _cache.TryRemove(fullPath, out var oldImage))
        {
            try { oldImage?.Dispose(); } catch { }
        }
    }

    /// <summary>
    /// Clears all cached images from memory.
    /// </summary>
    public static void Clear()
    {
        foreach (var kvp in _cache)
        {
            try { kvp.Value?.Dispose(); } catch { }
        }
        _cache.Clear();
    }
}
