using System;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace POSBilling.Desktop.Helpers;

public static class WhatsAppHelper
{
    /// <summary>
    /// Normalizes a phone number to international WhatsApp format (e.g., 03001234567 -> 923001234567).
    /// </summary>
    public static string NormalizePhoneNumber(string rawPhone)
    {
        if (string.IsNullOrWhiteSpace(rawPhone)) return string.Empty;

        // Keep only digits
        var digits = Regex.Replace(rawPhone, @"[^\d]", "");
        if (string.IsNullOrEmpty(digits)) return string.Empty;

        // Convert Pakistan local format (03xx / 3xx) to 923xx
        if (digits.StartsWith("0092"))
        {
            digits = digits.Substring(2); // Remove leading 00
        }
        else if (digits.StartsWith("03") && digits.Length == 11)
        {
            digits = "92" + digits.Substring(1);
        }
        else if (digits.StartsWith("3") && digits.Length == 10)
        {
            digits = "92" + digits;
        }

        return digits;
    }

    /// <summary>
    /// Opens WhatsApp Web or WhatsApp Desktop application with a pre-filled message.
    /// </summary>
    public static bool OpenChat(string rawPhone, string? message = null)
    {
        var cleanPhone = NormalizePhoneNumber(rawPhone);
        if (string.IsNullOrWhiteSpace(cleanPhone))
        {
            UIHelper.ShowWarning("Please enter a valid phone / WhatsApp number.");
            return false;
        }

        try
        {
            string url = string.IsNullOrWhiteSpace(message)
                ? $"https://wa.me/{cleanPhone}"
                : $"https://wa.me/{cleanPhone}?text={Uri.EscapeDataString(message)}";

            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            UIHelper.ShowError($"Could not launch WhatsApp: {ex.Message}");
            return false;
        }
    }
}
