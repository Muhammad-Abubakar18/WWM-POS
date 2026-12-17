using System.Text;
using System.Text.RegularExpressions;

namespace POSBilling.Business.Services;

/// <summary>
/// Offline Urdu-to-English retail &amp; wholesale translator, numeral normalizer,
/// and phonetic transliterator for handwritten/printed Pakistani bills.
/// </summary>
public static class UrduRetailTranslator
{
    private static readonly Dictionary<string, string> PhraseMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["واش اینڈ ویئر"] = "Wash & Wear",
        ["فری سائز"] = "Free Size",
        ["ڈبل ایکس ایل"] = "XXL",
        ["ایکس ایل"] = "XL",
        ["ٹی شرٹ"] = "T-Shirt",
        ["پولو شرٹ"] = "Polo Shirt",
        ["فارمل شرٹ"] = "Formal Shirt",
        ["کیژول شرٹ"] = "Casual Shirt",
        ["لیدر جیکٹ"] = "Leather Jacket",
        ["ڈینم جیکٹ"] = "Denim Jacket",
        ["ونٹر جیکٹ"] = "Winter Jacket",
        ["گرینڈ ٹوٹل"] = "Grand Total"
    };

    private static readonly Dictionary<string, string> WordMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // Garments & Footwear
        ["جیکٹ"] = "Jacket", ["جیکٹس"] = "Jacket", ["جیکٹیں"] = "Jacket",
        ["لیدر"] = "Leather", ["چمڑا"] = "Leather",
        ["شرٹ"] = "Shirt", ["شرٹس"] = "Shirt", ["قمیض"] = "Shirt",
        ["پولو"] = "Polo",
        ["کیژول"] = "Casual", ["کیجول"] = "Casual",
        ["فارمل"] = "Formal",
        ["شوز"] = "Shoes", ["جوتا"] = "Shoes", ["جوتے"] = "Shoes",
        ["بوٹ"] = "Boot", ["بوٹس"] = "Boot",
        ["لوفر"] = "Loafer", ["لوفرز"] = "Loafer",
        ["چپل"] = "Slipper", ["سلیپر"] = "Slipper", ["سینڈل"] = "Sandal",
        ["پینٹ"] = "Pant", ["پینٹس"] = "Pant",
        ["جینز"] = "Jeans",
        ["ٹراؤزر"] = "Trouser", ["ٹراوزر"] = "Trouser",
        ["ہوڈی"] = "Hoodie", ["ہڈ"] = "Hood",
        ["سویٹر"] = "Sweater", ["جرسی"] = "Jersey",
        ["کوٹ"] = "Coat", ["اپر"] = "Upper", ["ویسٹ"] = "Vest",
        ["سوٹ"] = "Suit", ["شلوار"] = "Shalwar", ["کرتا"] = "Kurta",
        ["بیلٹ"] = "Belt", ["کیپ"] = "Cap", ["ٹوپی"] = "Cap",
        ["مفلر"] = "Muffler", ["ساکس"] = "Socks", ["جراب"] = "Socks", ["جرابیں"] = "Socks",

        // Materials & Styles
        ["کیمرہ"] = "Camera", ["کیمرا"] = "Camera",
        ["سلف"] = "Self", ["سیلف"] = "Self",
        ["کاٹن"] = "Cotton", ["سوتی"] = "Cotton",
        ["ڈینم"] = "Denim",
        ["فلیس"] = "Fleece",
        ["وول"] = "Wool", ["اون"] = "Wool", ["اونی"] = "Wool",
        ["پیراشوٹ"] = "Parachute",
        ["مخمل"] = "Velvet", ["ویلوٹ"] = "Velvet",
        ["رکسین"] = "Rexine",
        ["لینن"] = "Linen",
        ["کھدر"] = "Khaddar",
        ["امپورٹڈ"] = "Imported", ["چائنا"] = "China", ["ترکش"] = "Turkish",
        ["ونٹر"] = "Winter", ["سردی"] = "Winter",
        ["سمر"] = "Summer", ["گرمی"] = "Summer",
        ["فیشن"] = "Fashion", ["کلاسک"] = "Classic",
        ["سادہ"] = "Plain", ["پلین"] = "Plain",
        ["پرنٹ"] = "Printed", ["پرنٹڈ"] = "Printed",
        ["چیک"] = "Check", ["لائننگ"] = "Lining",
        ["زپ"] = "Zip", ["پاکٹ"] = "Pocket", ["بٹن"] = "Button",
        ["وی آئی پی"] = "VIP", ["سپیشل"] = "Special", ["نیو"] = "New", ["نیا"] = "New",
        ["بڑا"] = "Large", ["چھوٹا"] = "Small",

        // Colors
        ["براؤن"] = "Brown", ["براون"] = "Brown", ["بھورا"] = "Brown",
        ["بلیک"] = "Black", ["کالا"] = "Black", ["کالی"] = "Black", ["سیاہ"] = "Black",
        ["وائٹ"] = "White", ["سفید"] = "White",
        ["بلیو"] = "Blue", ["نیلا"] = "Blue", ["نیلی"] = "Blue",
        ["نیوی"] = "Navy",
        ["گرے"] = "Grey", ["سلیٹی"] = "Grey",
        ["گرین"] = "Green", ["سبز"] = "Green", ["ہرا"] = "Green",
        ["ریڈ"] = "Red", ["لال"] = "Red", ["سرخ"] = "Red",
        ["میرون"] = "Maroon", ["مرون"] = "Maroon",
        ["بیج"] = "Beige", ["کریم"] = "Cream", ["خاکی"] = "Khaki",
        ["آلیو"] = "Olive", ["زیتونی"] = "Olive",
        ["یلو"] = "Yellow", ["پیلا"] = "Yellow",
        ["آرنج"] = "Orange", ["مالٹا"] = "Orange",
        ["پرپل"] = "Purple", ["جامنی"] = "Purple",
        ["ٹین"] = "Tan", ["کافی"] = "Coffee", ["چاکلیٹ"] = "Chocolate",
        ["سکن"] = "Skin", ["فان"] = "Fawn", ["مسٹرڈ"] = "Mustard",
        ["ڈارک"] = "Dark", ["لائٹ"] = "Light",

        // Sizes & Units
        ["سمال"] = "Small", ["میڈیم"] = "Medium", ["لارج"] = "Large",
        ["پیس"] = "Pcs", ["عدد"] = "Pcs", ["نگ"] = "Pcs",
        ["جوڑا"] = "Pair", ["جوڑے"] = "Pair", ["پیئر"] = "Pair",
        ["درجن"] = "Dozen",

        // Common bill header/footer words
        ["ٹوٹل"] = "Total", ["کل"] = "Total", ["میزان"] = "Total",
        ["بل"] = "Bill", ["تاریخ"] = "Date", ["ریٹ"] = "Price", ["قیمت"] = "Price",
        ["تعداد"] = "Qty", ["تفصیل"] = "Description", ["نام"] = "Name",
        ["بقایا"] = "Balance", ["نقد"] = "Cash", ["وصول"] = "Received", ["رقم"] = "Amount"
    };

    private static readonly Dictionary<char, string> TranslitMap = new()
    {
        ['ا'] = "a", ['آ'] = "aa", ['ب'] = "b", ['پ'] = "p", ['ت'] = "t", ['ٹ'] = "t",
        ['ث'] = "s", ['ج'] = "j", ['چ'] = "ch", ['ح'] = "h", ['خ'] = "kh", ['د'] = "d",
        ['ڈ'] = "d", ['ذ'] = "z", ['ر'] = "r", ['ڑ'] = "r", ['ز'] = "z", ['ژ'] = "zh",
        ['س'] = "s", ['ش'] = "sh", ['ص'] = "s", ['ض'] = "z", ['ط'] = "t", ['ظ'] = "z",
        ['ع'] = "a", ['غ'] = "gh", ['ف'] = "f", ['ق'] = "q", ['ک'] = "k", ['گ'] = "g",
        ['ل'] = "l", ['م'] = "m", ['ن'] = "n", ['ں'] = "n", ['و'] = "o", ['ہ'] = "h",
        ['ھ'] = "h", ['ء'] = "", ['ی'] = "i", ['ے'] = "e", ['ئ'] = "i", ['ؤ'] = "o"
    };

    public static string NormalizeDigits(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        var sb = new StringBuilder(input.Length);
        foreach (char c in input)
        {
            if (c >= '\u06F0' && c <= '\u06F9') // Urdu / Persian digits ۰-۹
                sb.Append((char)('0' + (c - '\u06F0')));
            else if (c >= '\u0660' && c <= '\u0669') // Arabic-Indic digits ٠-٩
                sb.Append((char)('0' + (c - '\u0660')));
            else if (c == '٬')
                sb.Append(',');
            else if (c == '٫')
                sb.Append('.');
            else if (c == '،')
                sb.Append(' ');
            else
                sb.Append(c);
        }
        return sb.ToString();
    }

    public static bool ContainsUrduScript(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return false;

        foreach (char c in input)
        {
            if ((c >= '\u0600' && c <= '\u06FF') || (c >= '\u0750' && c <= '\u077F'))
                return true;
        }
        return false;
    }

    public static string TranslateToEnglish(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        string normalized = NormalizeDigits(input).Trim();
        if (!ContainsUrduScript(normalized))
            return CollapseSpaces(normalized);

        foreach (var kv in PhraseMap)
        {
            if (normalized.Contains(kv.Key, StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Replace(kv.Key, $" {kv.Value} ", StringComparison.OrdinalIgnoreCase);
        }

        var tokens = Regex.Split(normalized, @"(\s+|[\(\)\[\],\-/]+)");
        var sb = new StringBuilder();

        foreach (var token in tokens)
        {
            if (string.IsNullOrEmpty(token)) continue;
            if (!ContainsUrduScript(token))
            {
                sb.Append(token);
                continue;
            }

            string clean = token.Trim();
            if (WordMap.TryGetValue(clean, out var mapped))
            {
                sb.Append(mapped);
            }
            else
            {
                sb.Append(TransliterateUrduWord(clean));
            }
        }

        // Remove duplicate adjacent words (e.g., "VIP Camera Brown (VIP Camera Brown)")
        return CollapseSpaces(sb.ToString());
    }

    public static string InferCategory(string productName)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return string.Empty;

        string lower = productName.ToLowerInvariant();
        if (lower.Contains("shoe") || lower.Contains("boot") || lower.Contains("loafer") || lower.Contains("slipper") || lower.Contains("sandal"))
            return "Shoes";
        if (lower.Contains("jacket") || lower.Contains("hoodie") || lower.Contains("coat") || lower.Contains("upper") || lower.Contains("leather"))
            return "Jackets";
        if (lower.Contains("polo"))
            return "Polo Shirt";
        if (lower.Contains("formal"))
            return "Formal Shirts";
        if (lower.Contains("shirt") || lower.Contains("kurta"))
            return "Casual Shirt";
        return string.Empty;
    }

    public static string InferUnit(string productName)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return "Pcs";

        string lower = productName.ToLowerInvariant();
        if (lower.Contains("shoe") || lower.Contains("boot") || lower.Contains("loafer") ||
            lower.Contains("slipper") || lower.Contains("sandal") || lower.Contains("pair") ||
            lower.Contains("socks"))
        {
            return "Pair";
        }
        return "Pcs";
    }

    private static string TransliterateUrduWord(string urduWord)
    {
        var sb = new StringBuilder();
        foreach (char c in urduWord)
        {
            if (TranslitMap.TryGetValue(c, out var latin))
                sb.Append(latin);
            else if (char.IsLetterOrDigit(c) && c < 128)
                sb.Append(c);
        }

        string result = sb.ToString();
        if (result.Length == 0) return string.Empty;
        return char.ToUpperInvariant(result[0]) + (result.Length > 1 ? result[1..] : string.Empty);
    }

    private static string CollapseSpaces(string text)
    {
        return Regex.Replace(text, @"\s+", " ").Trim();
    }
}
