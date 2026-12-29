using ClosedXML.Excel;
using Pariksha.Application.Dtos;
using Pariksha.Infrastructure.Reports;

namespace Pariksha.Infrastructure.Tests;

public sealed class ReportWorkbookTests
{
    private static readonly string[] AmountColumns = ["Amount", "Count"];

    private static IReadOnlyList<IReadOnlyList<string>> Rows(params string[][] rows) => rows;

    private static IXLWorksheet Open(byte[] bytes, out XLWorkbook workbook)
    {
        workbook = new XLWorkbook(new MemoryStream(bytes));
        return workbook.Worksheet(1);
    }

    [Fact]
    public void Number_columns_are_numbers_and_the_rest_is_text()
    {
        var bytes = new ReportWorkbook().Write(
            "Payments",
            Rows(
                ["Name", "Phone", "Amount", "Count"],
                ["Aarav", "09876543210", "12345.50", "3"],
                ["Diya", "007", "", "x"]),
            AmountColumns);

        var sheet = Open(bytes, out var workbook);
        using (workbook)
        {
            Assert.Equal("Payments", sheet.Name);
            Assert.Equal("Name", sheet.Cell(1, 1).GetString());

            Assert.True(sheet.Cell(2, 3).Value.IsNumber);
            Assert.Equal(12345.5, sheet.Cell(2, 3).Value.GetNumber(), 2);
            Assert.True(sheet.Cell(2, 4).Value.IsNumber);
            Assert.Equal(3, sheet.Cell(2, 4).Value.GetNumber());

            // A phone number and a code with leading zeros stay exactly as written.
            Assert.True(sheet.Cell(2, 2).Value.IsText);
            Assert.Equal("09876543210", sheet.Cell(2, 2).GetString());
            Assert.Equal("007", sheet.Cell(3, 2).GetString());

            // An empty number cell stays empty, and a cell that is not a number in a number column is left empty, not guessed.
            Assert.True(sheet.Cell(3, 3).IsEmpty());
            Assert.True(sheet.Cell(3, 4).IsEmpty());
        }
    }

    [Fact]
    public void A_text_that_looks_like_a_formula_is_kept_as_text()
    {
        var bytes = new ReportWorkbook().Write(
            "Leads",
            Rows(["Name"], ["=HYPERLINK(\"http://example.com\",\"x\")"], ["+1+1"], ["-2+3"], ["@SUM(A1)"]),
            Array.Empty<string>());

        var sheet = Open(bytes, out var workbook);
        using (workbook)
        {
            for (var row = 2; row <= 5; row++)
            {
                Assert.False(sheet.Cell(row, 1).HasFormula);
                Assert.True(sheet.Cell(row, 1).Value.IsText);
            }

            Assert.Equal("=HYPERLINK(\"http://example.com\",\"x\")", sheet.Cell(2, 1).GetString());
            Assert.Equal("+1+1", sheet.Cell(3, 1).GetString());
        }
    }

    [Fact]
    public void The_header_is_bold_and_a_filter_is_set_when_there_is_data()
    {
        var bytes = new ReportWorkbook().Write("Students", Rows(["Name", "Tests taken"], ["Aarav", "4"], ["Diya", "2"]), ["Tests taken"]);

        var sheet = Open(bytes, out var workbook);
        using (workbook)
        {
            Assert.True(sheet.Cell(1, 1).Style.Font.Bold);
            Assert.True(sheet.AutoFilter.IsEnabled);
        }
    }

    [Fact]
    public void A_report_with_only_a_header_is_still_a_valid_file()
    {
        var bytes = new ReportWorkbook().Write("Students", Rows(["Name", "Email"]), Array.Empty<string>());

        var sheet = Open(bytes, out var workbook);
        using (workbook)
        {
            Assert.Equal("Email", sheet.Cell(1, 2).GetString());
            Assert.False(sheet.AutoFilter.IsEnabled);
        }
    }

    [Fact]
    public void An_empty_report_is_still_a_valid_file()
    {
        var bytes = new ReportWorkbook().Write("Students", Rows(), Array.Empty<string>());

        var sheet = Open(bytes, out var workbook);
        using (workbook)
        {
            Assert.True(sheet.IsEmpty());
        }
    }

    [Theory]
    [InlineData("GST summary", "GST summary")]
    [InlineData("Payments (ledger)", "Payments (ledger)")]
    [InlineData("a/b\\c?d*e[f]g:h", "abcdefgh")]
    [InlineData("", "Report")]
    [InlineData("   ", "Report")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", "ABCDEFGHIJKLMNOPQRSTUVWXYZ01234")]
    public void The_sheet_name_is_one_that_excel_accepts(string name, string expected)
    {
        var bytes = new ReportWorkbook().Write(name, Rows(["A"], ["1"]), Array.Empty<string>());

        var sheet = Open(bytes, out var workbook);
        using (workbook)
        {
            Assert.Equal(expected, sheet.Name);
        }
    }
}

public sealed class ReceiptPdfRendererTests
{
    private static ReceiptDto Receipt(string docType, decimal cgst = 0m, decimal sgst = 0m, decimal igst = 0m) => new()
    {
        Id = Guid.NewGuid(),
        DocType = docType,
        Number = "RCT/2026-27/0001",
        IssuedOn = new DateOnly(2026, 12, 5),
        StudentId = Guid.NewGuid(),
        StudentName = "Aarav Sharma",
        Description = "Instalment 2 of 4: JEE Main 2028 batch",
        Total = 118000m,
        Taxable = 100000m,
        GstRate = 18m,
        Cgst = cgst,
        Sgst = sgst,
        Igst = igst,
        PlaceOfSupply = "27 Maharashtra",
        Mode = "upi",
        Method = "Google Pay",
        Reference = "UPI-12345",
        RelatedNumber = docType == "credit-note" ? "RCT/2026-27/0001" : null,
        Seller = new ReceiptSellerDto
        {
            Name = "Pariksha Demo Institute Pvt Ltd",
            Gstin = docType == "receipt" ? null : "27ABCDE1234F1Z5",
            Address = "12 MG Road, Pune 411001",
            StateCode = "27",
            SacCode = "999293",
        },
    };

    [Theory]
    [InlineData("receipt")]
    [InlineData("tax-invoice")]
    [InlineData("credit-note")]
    public void Every_kind_of_document_is_drawn_as_a_pdf(string docType)
    {
        var bytes = new ReceiptPdfRenderer().Render(Receipt(docType, cgst: 9000m, sgst: 9000m));

        Assert.True(bytes.Length > 500);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void An_interstate_invoice_with_igst_is_drawn()
    {
        var bytes = new ReceiptPdfRenderer().Render(Receipt("tax-invoice", igst: 18000m));

        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void A_receipt_with_little_detail_is_drawn()
    {
        var receipt = Receipt("receipt") with { Method = null, Reference = null, PlaceOfSupply = string.Empty, Seller = new ReceiptSellerDto { Name = "Small Classes" } };

        var bytes = new ReceiptPdfRenderer().Render(receipt);

        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }
}
