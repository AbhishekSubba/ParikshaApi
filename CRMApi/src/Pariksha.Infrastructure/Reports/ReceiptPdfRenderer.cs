using System.Globalization;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Reports;
using Fmt = Pariksha.Domain.Reports.DocumentFormat;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Pariksha.Infrastructure.Reports;

/// <summary>
/// Draws a receipt, a tax invoice or a credit note as one A4 page with QuestPDF. QuestPDF's Community license is free for a business with
/// an annual gross revenue below USD 1,000,000 (and for non-profits and open source); a larger business needs a paid license from QuestPDF.
/// The license is chosen below, in one place. Amounts are written as "INR 5,000.00": the letters, not the rupee sign, so no font can
/// leave a box on a receipt.
/// </summary>
public sealed class ReceiptPdfRenderer : IReceiptPdfRenderer
{
    static ReceiptPdfRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Render(ReceiptDto receipt)
    {
        var title = Title(receipt.DocType);
        var hasTax = receipt.DocType != ReceiptTypes.Receipt;

        var document = Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(style => style.FontSize(10).FontColor(Colors.Grey.Darken4));

            page.Header().Element(header => ComposeHeader(header, receipt, title));
            page.Content().PaddingVertical(18).Element(content => ComposeBody(content, receipt, hasTax));
            page.Footer().Column(footer =>
            {
                footer.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);
                footer.Item().PaddingTop(6).Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(8).FontColor(Colors.Grey.Darken1));
                    text.Span("This is a computer-generated document and needs no signature.  ");
                    text.Span($"{receipt.Number}  |  page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        }))
        .WithMetadata(new DocumentMetadata
        {
            Title = $"{title} {receipt.Number}",
            Author = receipt.Seller.Name,
            Creator = "Pariksha4U",
        });

        return document.GeneratePdf();
    }

    private static string Title(string docType) => docType switch
    {
        ReceiptTypes.TaxInvoice => "TAX INVOICE",
        ReceiptTypes.CreditNote => "CREDIT NOTE",
        _ => "RECEIPT",
    };

    private static void ComposeHeader(IContainer container, ReceiptDto receipt, string title)
    {
        container.Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text(receipt.Seller.Name).FontSize(16).Bold();
                if (!string.IsNullOrWhiteSpace(receipt.Seller.Address))
                {
                    column.Item().PaddingTop(2).Text(receipt.Seller.Address).FontColor(Colors.Grey.Darken1);
                }

                if (!string.IsNullOrWhiteSpace(receipt.Seller.Gstin))
                {
                    column.Item().PaddingTop(2).Text($"GSTIN: {receipt.Seller.Gstin}").SemiBold();
                }
            });

            row.ConstantItem(190).Column(column =>
            {
                column.Item().AlignRight().Text(title).FontSize(16).Bold();
                column.Item().AlignRight().PaddingTop(4).Text($"No. {receipt.Number}").SemiBold();
                column.Item().AlignRight().Text($"Date: {receipt.IssuedOn.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}");
                if (!string.IsNullOrWhiteSpace(receipt.RelatedNumber))
                {
                    column.Item().AlignRight().Text($"Against receipt {receipt.RelatedNumber}").FontColor(Colors.Grey.Darken1);
                }
            });
        });
    }

    private static void ComposeBody(IContainer container, ReceiptDto receipt, bool hasTax)
    {
        container.Column(column =>
        {
            column.Spacing(14);

            // Who it is for.
            column.Item().Row(row =>
            {
                row.RelativeItem().Column(billTo =>
                {
                    billTo.Item().Text("BILLED TO").FontSize(8).FontColor(Colors.Grey.Darken1).SemiBold();
                    billTo.Item().PaddingTop(2).Text(receipt.StudentName).SemiBold();
                });

                if (hasTax && !string.IsNullOrWhiteSpace(receipt.PlaceOfSupply))
                {
                    row.RelativeItem().Column(place =>
                    {
                        place.Item().Text("PLACE OF SUPPLY").FontSize(8).FontColor(Colors.Grey.Darken1).SemiBold();
                        place.Item().PaddingTop(2).Text(receipt.PlaceOfSupply);
                    });
                }
            });

            // The one line of the document.
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(5);
                    if (hasTax)
                    {
                        columns.RelativeColumn(1.5f);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(1.2f);
                    }

                    columns.RelativeColumn(2);
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderCell).Text("Description");
                    if (hasTax)
                    {
                        header.Cell().Element(HeaderCell).Text("SAC");
                        header.Cell().Element(HeaderCell).AlignRight().Text("Taxable value");
                        header.Cell().Element(HeaderCell).AlignRight().Text("GST");
                    }

                    header.Cell().Element(HeaderCell).AlignRight().Text(hasTax ? "Total" : "Amount");
                });

                table.Cell().Element(BodyCell).Text(receipt.Description);
                if (hasTax)
                {
                    table.Cell().Element(BodyCell).Text(receipt.Seller.SacCode);
                    table.Cell().Element(BodyCell).AlignRight().Text(Fmt.Inr(receipt.Taxable));
                    table.Cell().Element(BodyCell).AlignRight().Text(
                        $"{receipt.GstRate.ToString("0.##", CultureInfo.InvariantCulture)}%");
                }

                table.Cell().Element(BodyCell).AlignRight().Text(Fmt.Inr(receipt.Total));
            });

            // The tax split and the total, on the right.
            column.Item().AlignRight().Width(250).Column(totals =>
            {
                if (hasTax)
                {
                    TotalLine(totals, "Taxable value", receipt.Taxable, bold: false);
                    if (receipt.Cgst != 0m)
                    {
                        TotalLine(totals, "CGST", receipt.Cgst, bold: false);
                    }

                    if (receipt.Sgst != 0m)
                    {
                        TotalLine(totals, "SGST", receipt.Sgst, bold: false);
                    }

                    if (receipt.Igst != 0m)
                    {
                        TotalLine(totals, "IGST", receipt.Igst, bold: false);
                    }

                    totals.Item().PaddingVertical(3).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);
                }

                TotalLine(totals, receipt.DocType == ReceiptTypes.CreditNote ? "Amount given back" : "Total", receipt.Total, bold: true);
            });

            // How it was paid.
            column.Item().Column(payment =>
            {
                payment.Item().Text("PAYMENT").FontSize(8).FontColor(Colors.Grey.Darken1).SemiBold();
                payment.Item().PaddingTop(2).Text(PaymentText(receipt));
            });
        });
    }

    private static string PaymentText(ReceiptDto receipt)
    {
        var parts = new List<string> { ModeText(receipt.Mode) };
        if (!string.IsNullOrWhiteSpace(receipt.Method))
        {
            parts.Add(receipt.Method!);
        }

        if (!string.IsNullOrWhiteSpace(receipt.Reference))
        {
            parts.Add($"ref. {receipt.Reference}");
        }

        return string.Join("  |  ", parts);
    }

    private static string ModeText(string mode) => mode switch
    {
        PaymentModes.Online => "Online",
        "cash" => "Cash",
        "upi" => "UPI",
        "card" => "Card",
        "bank-transfer" => "Bank transfer",
        "cheque" => "Cheque",
        _ => mode,
    };

    private static void TotalLine(ColumnDescriptor totals, string label, decimal amount, bool bold)
    {
        totals.Item().PaddingVertical(1.5f).Row(row =>
        {
            if (bold)
            {
                row.RelativeItem().Text(label).Bold();
                row.ConstantItem(110).AlignRight().Text(Fmt.Inr(amount)).Bold();
            }
            else
            {
                row.RelativeItem().Text(label);
                row.ConstantItem(110).AlignRight().Text(Fmt.Inr(amount));
            }
        });
    }

    private static IContainer HeaderCell(IContainer container) =>
        container.Background(Colors.Grey.Lighten3).PaddingVertical(6).PaddingHorizontal(8).DefaultTextStyle(style => style.SemiBold().FontSize(9));

    private static IContainer BodyCell(IContainer container) =>
        container.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(8).PaddingHorizontal(8);
}
