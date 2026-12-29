namespace Pariksha.Application.Common;

/// <summary>A file the API made for the person to download: a PDF receipt or an Excel report.</summary>
public sealed record GeneratedFile(string FileName, string ContentType, byte[] Bytes)
{
    public const string PdfType = "application/pdf";
    public const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
}
