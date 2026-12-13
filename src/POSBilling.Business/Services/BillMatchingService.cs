using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using POSBilling.Business.DTOs;
using POSBilling.Business.Interfaces;
using POSBilling.Data.Context;
using POSBilling.Data.Models;

namespace POSBilling.Business.Services;

public class BillMatchingService : IBillMatchingService
{
    private readonly POSBillingDbContext _context;

    public BillMatchingService(POSBillingDbContext context)
    {
        _context = context;
    }

    public async Task MatchOcrItemsWithProductsAsync(List<OcrParsedItemDto> items, int? supplierId = null)
    {
        if (items == null || !items.Any()) return;

        var products = await _context.Products
            .Include(p => p.Variants)
            .Where(p => p.IsActive)
            .AsNoTracking()
            .ToListAsync();

        var aliases = await _context.ProductAliases
            .AsNoTracking()
            .ToListAsync();

        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.RawDescription))
            {
                item.MatchStatus = "SELECT";
                item.Confidence = 0.0;
                continue;
            }

            string cleanDesc = NormalizeString(item.RawDescription);
            if (cleanDesc.StartsWith("sports goods item", StringComparison.OrdinalIgnoreCase) ||
                cleanDesc.StartsWith("sports item", StringComparison.OrdinalIgnoreCase))
            {
                item.MatchStatus = "SELECT";
                item.Confidence = 0.0;
                continue;
            }

            // 1. Alias match (Highest priority)
            var aliasMatch = aliases.FirstOrDefault(a =>
                (supplierId == null || a.SupplierId == null || a.SupplierId == supplierId) &&
                !a.AliasText.StartsWith("sports goods item", StringComparison.OrdinalIgnoreCase) &&
                !a.AliasText.StartsWith("sports item", StringComparison.OrdinalIgnoreCase) &&
                NormalizeString(a.AliasText).Equals(cleanDesc, StringComparison.OrdinalIgnoreCase));

            if (aliasMatch != null)
            {
                var matchedProd = products.FirstOrDefault(p => p.Id == aliasMatch.ProductId);
                if (matchedProd != null)
                {
                    item.MatchedProductId = matchedProd.Id;
                    item.MatchedProductName = matchedProd.Name;
                    item.Confidence = 0.98;
                    item.MatchStatus = "OK";
                    continue;
                }
            }

            // 2. Exact Name or SKU Match
            var exactProd = products.FirstOrDefault(p =>
                NormalizeString(p.Name).Equals(cleanDesc, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(p.Barcode) && p.Barcode.Equals(cleanDesc, StringComparison.OrdinalIgnoreCase)));

            if (exactProd != null)
            {
                item.MatchedProductId = exactProd.Id;
                item.MatchedProductName = exactProd.Name;
                item.Confidence = 0.95;
                item.MatchStatus = "OK";
                continue;
            }

            // 3. Fuzzy Keyword Matching
            var scoredProducts = products.Select(p => new
            {
                Product = p,
                Score = ComputeSimilarityScore(cleanDesc, NormalizeString(p.Name))
            })
            .OrderByDescending(x => x.Score)
            .FirstOrDefault();

            if (scoredProducts != null && scoredProducts.Score >= 0.65)
            {
                item.MatchedProductId = scoredProducts.Product.Id;
                item.MatchedProductName = scoredProducts.Product.Name;
                item.Confidence = scoredProducts.Score;
                item.MatchStatus = scoredProducts.Score >= 0.75 ? "OK" : "REVIEW";
            }
            else
            {
                item.Confidence = 0.0;
                item.MatchStatus = "SELECT";
            }
        }
    }

    public async Task MemorizeProductAliasAsync(int productId, string aliasText, int? supplierId = null)
    {
        if (productId <= 0 || string.IsNullOrWhiteSpace(aliasText)) return;

        string cleanText = aliasText.Trim();
        if (cleanText.StartsWith("sports goods item", StringComparison.OrdinalIgnoreCase) ||
            cleanText.StartsWith("sports item", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        bool exists = await _context.ProductAliases.AnyAsync(a =>
            a.ProductId == productId &&
            a.AliasText.ToLower() == cleanText.ToLower() &&
            a.SupplierId == supplierId);

        if (!exists)
        {
            _context.ProductAliases.Add(new ProductAlias
            {
                ProductId = productId,
                AliasText = cleanText,
                SupplierId = supplierId,
                CreatedAt = DateTime.Now
            });

            await _context.SaveChangesAsync();
        }
    }

    private static string NormalizeString(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var lower = input.Trim().ToLowerInvariant();
        return Regex.Replace(lower, @"\s+", " ");
    }

    private static double ComputeSimilarityScore(string source, string target)
    {
        if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(target)) return 0.0;
        if (source == target) return 1.0;

        if (source.Contains(target) || target.Contains(source))
        {
            double minLen = Math.Min(source.Length, target.Length);
            double maxLen = Math.Max(source.Length, target.Length);
            return 0.75 + (0.25 * (minLen / maxLen));
        }

        var sourceTokens = source.Split(new[] { ' ', '-', '_', '/' }, StringSplitOptions.RemoveEmptyEntries);
        var targetTokens = target.Split(new[] { ' ', '-', '_', '/' }, StringSplitOptions.RemoveEmptyEntries);

        int matches = sourceTokens.Count(st => targetTokens.Any(tt => tt == st || tt.Contains(st) || st.Contains(tt)));
        if (matches > 0)
        {
            return (double)matches / Math.Max(sourceTokens.Length, targetTokens.Length);
        }

        int dist = ComputeLevenshteinDistance(source, target);
        int maxLenTotal = Math.Max(source.Length, target.Length);
        return Math.Max(0.0, 1.0 - ((double)dist / maxLenTotal));
    }

    private static int ComputeLevenshteinDistance(string s, string t)
    {
        int n = s.Length;
        int m = t.Length;
        int[,] d = new int[n + 1, m + 1];

        if (n == 0) return m;
        if (m == 0) return n;

        for (int i = 0; i <= n; d[i, 0] = i++) { }
        for (int j = 0; j <= m; d[0, j] = j++) { }

        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= m; j++)
            {
                int cost = (t[j - 1] == s[i - 1]) ? 0 : 1;
                d[i, j] = Math.Min(
                    Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                    d[i - 1, j - 1] + cost);
            }
        }
        return d[n, m];
    }
}
