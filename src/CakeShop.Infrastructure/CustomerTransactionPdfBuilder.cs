using System.Globalization;
using System.Text;
using CakeShop.Application.Storefront;

namespace CakeShop.Infrastructure;

internal static class CustomerTransactionPdfBuilder
{
    public static byte[] Build(CustomerTransactionDetailResponse detail)
    {
        var transaction = detail.Transaction;
        var lines = new[]
        {
            "Cake Shop - Transaction Receipt",
            $"Reference: {transaction.Reference}",
            $"Type: {transaction.Type}",
            $"Status: {transaction.Status}",
            $"Amount: {transaction.Currency} {transaction.Amount.ToString("N2", CultureInfo.InvariantCulture)}",
            $"Date: {transaction.AtUtc.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)}",
            $"Order: {transaction.OrderNumber ?? "Wallet transaction"}",
            $"Description: {transaction.Description}",
            $"Method: {detail.PaymentMethod ?? "N/A"}",
            $"Provider: {detail.Provider ?? "N/A"}",
            $"Receipt: {detail.ReceiptNumber ?? transaction.Reference}"
        };
        var commands = new StringBuilder("BT\n/F1 16 Tf\n50 790 Td\n");
        commands.Append('(').Append(Escape(lines[0])).Append(") Tj\n/F1 10 Tf\n");
        foreach (var line in lines.Skip(1)) commands.Append("0 -26 Td\n(").Append(Escape(line)).Append(") Tj\n");
        commands.Append("ET\n");
        var content = Encoding.ASCII.GetBytes(commands.ToString());
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
        };
        using var output = new MemoryStream();
        Write(output, "%PDF-1.4\n");
        var offsets = new List<long> { 0 };
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(output.Position);
            Write(output, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        offsets.Add(output.Position);
        Write(output, $"5 0 obj\n<< /Length {content.Length} >>\nstream\n");
        output.Write(content);
        Write(output, "endstream\nendobj\n");
        var xref = output.Position;
        Write(output, $"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1)) Write(output, $"{offset:0000000000} 00000 n \n");
        Write(output, $"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return output.ToArray();
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal)
        .Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);

    private static void Write(Stream stream, string value) => stream.Write(Encoding.ASCII.GetBytes(value));
}
