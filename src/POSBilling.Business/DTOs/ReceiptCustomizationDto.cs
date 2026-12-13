using System;
using System.Collections.Generic;

namespace POSBilling.Business.DTOs;

public class ReceiptCustomizationDto
{
    // Printer & Paper Profile
    public string PaperSize { get; set; } = "80mm"; // "58mm" or "80mm"
    public string FontFamily { get; set; } = "Courier New"; // Monospaced thermal font
    public float HeaderFontSize { get; set; } = 13.5f;
    public float BodyFontSize { get; set; } = 8.5f;
    public float TotalFontSize { get; set; } = 12f;
    public float FooterFontSize { get; set; } = 8.5f;

    // Visibility Checkboxes - Branding & Header
    public bool ShowLogo { get; set; } = true;
    public bool ShowStoreName { get; set; } = true;
    public bool ShowAddress { get; set; } = true;
    public bool ShowPhone { get; set; } = true;
    public bool ShowTaxNumber { get; set; } = true;
    public bool ShowHeaderNote { get; set; } = true;

    // Visibility Checkboxes - Invoice & Customer
    public bool ShowInvoiceNumber { get; set; } = true;
    public bool ShowDateTime { get; set; } = true;
    public bool ShowSalesman { get; set; } = true;
    public bool ShowCustomer { get; set; } = true;
    public bool ShowPaymentMethod { get; set; } = true;

    // Visibility Checkboxes - Line Items & Summary
    public bool ShowItemCode { get; set; } = false;
    public bool ShowItemDiscount { get; set; } = true;
    public bool ShowProductVariants { get; set; } = true;
    public bool ShowTaxSummary { get; set; } = true;
    public bool ShowChangeReturn { get; set; } = true;

    // Visibility Checkboxes - Footer & Policies
    public bool ShowBarcode { get; set; } = true;
    public bool ShowReturnPolicy { get; set; } = true;
    public bool ShowFooterNote { get; set; } = true;

    // Text Content
    public string HeaderNote { get; set; } = "Thank you for shopping!";
    public string FooterNote { get; set; } = "Please come again";
    public string ReturnPolicy { get; set; } = "Exchange possible within 7 days with receipt.";

    // Hardware Automation & Printing
    public bool AutoCutPaper { get; set; } = true;
    public bool OpenCashDrawer { get; set; } = false;
    public int PrintCopies { get; set; } = 1;

    // Layout, Margins & Spacing
    public int LeftMargin { get; set; } = 2; // Left padding / offset in pixels (0 to 30)
    public int PrintableWidth { get; set; } = 0; // 0 = Auto (185 for 58mm, 270 for 80mm)
    public int SectionSpacing { get; set; } = 4; // Space / gap between headings & sections (2 to 20)

    public static ReceiptCustomizationDto Get58mmDefault()
    {
        return new ReceiptCustomizationDto
        {
            PaperSize = "58mm",
            FontFamily = "Courier New",
            HeaderFontSize = 11f,
            BodyFontSize = 7.5f,
            TotalFontSize = 9.5f,
            FooterFontSize = 7.5f,
            LeftMargin = 2,
            PrintableWidth = 185,
            SectionSpacing = 4,
            ShowLogo = true,
            ShowStoreName = true,
            ShowAddress = true,
            ShowPhone = true,
            ShowTaxNumber = false,
            ShowHeaderNote = true,
            ShowInvoiceNumber = true,
            ShowDateTime = true,
            ShowSalesman = true,
            ShowCustomer = true,
            ShowPaymentMethod = true,
            ShowItemCode = false,
            ShowItemDiscount = false,
            ShowProductVariants = true,
            ShowTaxSummary = true,
            ShowChangeReturn = true,
            ShowBarcode = true,
            ShowReturnPolicy = false,
            ShowFooterNote = true,
            HeaderNote = "Thank you for shopping!",
            FooterNote = "Please come again",
            ReturnPolicy = "Exchange within 7 days with bill.",
            AutoCutPaper = true,
            OpenCashDrawer = false,
            PrintCopies = 1
        };
    }

    public static ReceiptCustomizationDto Get80mmDefault()
    {
        return new ReceiptCustomizationDto
        {
            PaperSize = "80mm",
            FontFamily = "Courier New",
            HeaderFontSize = 14f,
            BodyFontSize = 9f,
            TotalFontSize = 12f,
            FooterFontSize = 8.5f,
            LeftMargin = 4,
            PrintableWidth = 270,
            SectionSpacing = 5,
            ShowLogo = true,
            ShowStoreName = true,
            ShowAddress = true,
            ShowPhone = true,
            ShowTaxNumber = true,
            ShowHeaderNote = true,
            ShowInvoiceNumber = true,
            ShowDateTime = true,
            ShowSalesman = true,
            ShowCustomer = true,
            ShowPaymentMethod = true,
            ShowItemCode = false,
            ShowItemDiscount = true,
            ShowProductVariants = true,
            ShowTaxSummary = true,
            ShowChangeReturn = true,
            ShowBarcode = true,
            ShowReturnPolicy = true,
            ShowFooterNote = true,
            HeaderNote = "Thank you for shopping!",
            FooterNote = "Please come again",
            ReturnPolicy = "No return or exchange without original receipt within 7 days.",
            AutoCutPaper = true,
            OpenCashDrawer = false,
            PrintCopies = 1
        };
    }

    public static ReceiptCustomizationDto FromDictionary(IDictionary<string, string?> settings)
    {
        var dto = new ReceiptCustomizationDto();
        if (settings.TryGetValue("ReceiptPaperSize", out var ps) && !string.IsNullOrEmpty(ps)) dto.PaperSize = ps;
        if (settings.TryGetValue("ReceiptFontFamily", out var ff) && !string.IsNullOrEmpty(ff)) dto.FontFamily = ff;
        if (settings.TryGetValue("ReceiptHeaderFontSize", out var hfs) && float.TryParse(hfs, out var hfv)) dto.HeaderFontSize = hfv;
        if (settings.TryGetValue("ReceiptBodyFontSize", out var bfs) && float.TryParse(bfs, out var bfv)) dto.BodyFontSize = bfv;
        if (settings.TryGetValue("ReceiptTotalFontSize", out var tfs) && float.TryParse(tfs, out var tfv)) dto.TotalFontSize = tfv;
        if (settings.TryGetValue("ReceiptFooterFontSize", out var ffs) && float.TryParse(ffs, out var ffv)) dto.FooterFontSize = ffv;

        if (settings.TryGetValue("ReceiptLeftMargin", out var lm) && int.TryParse(lm, out var lmv)) dto.LeftMargin = lmv;
        if (settings.TryGetValue("ReceiptPrintableWidth", out var pw) && int.TryParse(pw, out var pwv)) dto.PrintableWidth = pwv;
        if (settings.TryGetValue("ReceiptSectionSpacing", out var ss) && int.TryParse(ss, out var ssv)) dto.SectionSpacing = ssv;

        if (settings.TryGetValue("ReceiptShowLogo", out var sl) && bool.TryParse(sl, out var slv)) dto.ShowLogo = slv;
        if (settings.TryGetValue("ReceiptShowStoreName", out var ssn) && bool.TryParse(ssn, out var ssnv)) dto.ShowStoreName = ssnv;
        if (settings.TryGetValue("ReceiptShowAddress", out var sa) && bool.TryParse(sa, out var sav)) dto.ShowAddress = sav;
        if (settings.TryGetValue("ReceiptShowPhone", out var sp) && bool.TryParse(sp, out var spv)) dto.ShowPhone = spv;
        if (settings.TryGetValue("ReceiptShowTaxNo", out var stn) && bool.TryParse(stn, out var stnv)) dto.ShowTaxNumber = stnv;
        if (settings.TryGetValue("ReceiptShowHeaderNote", out var shn) && bool.TryParse(shn, out var shnv)) dto.ShowHeaderNote = shnv;

        if (settings.TryGetValue("ReceiptShowInvoiceNo", out var sin) && bool.TryParse(sin, out var sinv)) dto.ShowInvoiceNumber = sinv;
        if (settings.TryGetValue("ReceiptShowDateTime", out var sdt) && bool.TryParse(sdt, out var sdtv)) dto.ShowDateTime = sdtv;
        if (settings.TryGetValue("ReceiptShowSalesman", out var ssm) && bool.TryParse(ssm, out var ssmv)) dto.ShowSalesman = ssmv;
        if (settings.TryGetValue("ReceiptShowCustomer", out var sc) && bool.TryParse(sc, out var scv)) dto.ShowCustomer = scv;
        if (settings.TryGetValue("ReceiptShowPaymentMethod", out var spm) && bool.TryParse(spm, out var spmv)) dto.ShowPaymentMethod = spmv;

        if (settings.TryGetValue("ReceiptShowItemCode", out var sic) && bool.TryParse(sic, out var sicv)) dto.ShowItemCode = sicv;
        if (settings.TryGetValue("ReceiptShowItemDiscount", out var sid) && bool.TryParse(sid, out var sidv)) dto.ShowItemDiscount = sidv;
        if (settings.TryGetValue("ReceiptShowProductVariants", out var spvar) && bool.TryParse(spvar, out var spvarVal)) dto.ShowProductVariants = spvarVal;
        if (settings.TryGetValue("ReceiptShowTaxSummary", out var sts) && bool.TryParse(sts, out var stsv)) dto.ShowTaxSummary = stsv;
        if (settings.TryGetValue("ReceiptShowChangeReturn", out var scr) && bool.TryParse(scr, out var scrv)) dto.ShowChangeReturn = scrv;

        if (settings.TryGetValue("ReceiptShowBarcode", out var sb) && bool.TryParse(sb, out var sbv)) dto.ShowBarcode = sbv;
        if (settings.TryGetValue("ReceiptShowPolicy", out var srp) && bool.TryParse(srp, out var srpv)) dto.ShowReturnPolicy = srpv;
        if (settings.TryGetValue("ReceiptShowFooterNote", out var sfn) && bool.TryParse(sfn, out var sfnv)) dto.ShowFooterNote = sfnv;

        if (settings.TryGetValue("ReceiptHeader", out var hn) && !string.IsNullOrEmpty(hn)) dto.HeaderNote = hn;
        if (settings.TryGetValue("ReceiptFooter", out var fn) && !string.IsNullOrEmpty(fn)) dto.FooterNote = fn;
        if (settings.TryGetValue("ReceiptReturnPolicy", out var rp) && !string.IsNullOrEmpty(rp)) dto.ReturnPolicy = rp;

        if (settings.TryGetValue("ReceiptAutoCut", out var ac) && bool.TryParse(ac, out var acv)) dto.AutoCutPaper = acv;
        if (settings.TryGetValue("ReceiptOpenCashDrawer", out var cd) && bool.TryParse(cd, out var cdv)) dto.OpenCashDrawer = cdv;
        if (settings.TryGetValue("ReceiptCopies", out var rc) && int.TryParse(rc, out var rcv) && rcv >= 1 && rcv <= 5) dto.PrintCopies = rcv;

        return dto;
    }
}
