using ClosedXML.Excel;
using InventraAI.Contracts;

namespace InventraAI.Infrastructure.Reporting;

public static class StockWorkbook
{
    public static byte[] Create(IReadOnlyList<StockRow> rows, bool english)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(english ? "Stock" : "Stok");
        string[] headings = english
            ? ["SKU", "Product", "Warehouse", "Quantity", "Minimum"]
            : ["SKU", "Ürün", "Depo", "Adet", "Alt sınır"];
        for (var i = 0; i < headings.Length; i++)
            sheet.Cell(1, i + 1).Value = headings[i];
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            sheet.Cell(i + 2, 1).Value = row.Sku;
            sheet.Cell(i + 2, 2).Value = row.Product;
            sheet.Cell(i + 2, 3).Value = row.Warehouse;
            sheet.Cell(i + 2, 4).Value = row.Quantity;
            sheet.Cell(i + 2, 5).Value = row.Minimum;
        }
        sheet.Range(1, 1, 1, headings.Length).Style.Font.Bold = true;
        sheet.Range(1, 1, 1, headings.Length).Style.Fill.BackgroundColor = XLColor.LightGreen;
        sheet.Columns(1, 3).Width = 28;
        sheet.Columns(4, 5).Width = 14;
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()?.SetAutoFilter();
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }
}
