using System.Text;
using TrailFlow.Domain.Entities;

namespace TrailFlow.Application.Services;

public enum ReceiptWidth
{
    Width58mm = 32,
    Width80mm = 48
}

public static class ThermalReceiptFormatter
{
    public static string FormatReceipt(
        Shop shop,
        Sale sale,
        Customer? customer,
        ReceiptWidth width = ReceiptWidth.Width58mm)
    {
        int lineWidth = (int)width;
        var sb = new StringBuilder();

        // Header - Center aligned
        sb.AppendLine(CenterText(shop.Name, lineWidth));
        if (!string.IsNullOrWhiteSpace(shop.AddressLine1))
            sb.AppendLine(CenterText(shop.AddressLine1, lineWidth));
        if (!string.IsNullOrWhiteSpace(shop.City))
            sb.AppendLine(CenterText($"{shop.City}, {shop.State} - {shop.Pincode}", lineWidth));
        if (!string.IsNullOrWhiteSpace(shop.Phone))
            sb.AppendLine(CenterText($"Ph: {shop.Phone}", lineWidth));
        if (!string.IsNullOrWhiteSpace(shop.Gstin))
            sb.AppendLine(CenterText($"GSTIN: {shop.Gstin}", lineWidth));

        sb.AppendLine(new string('=', lineWidth));

        // Invoice metadata
        sb.AppendLine($"Invoice: {sale.InvoiceNumber}");
        sb.AppendLine($"Date: {sale.CreatedAtUtc.ToLocalTime():dd/MM/yyyy hh:mm tt}");
        if (customer != null)
        {
            sb.AppendLine($"Customer: {customer.Name}");
            if (!string.IsNullOrWhiteSpace(customer.PhoneNumber))
                sb.AppendLine($"Mobile: {customer.PhoneNumber}");
        }

        sb.AppendLine(new string('-', lineWidth));

        // Items Header
        if (width == ReceiptWidth.Width58mm)
        {
            // 32 chars: Item (16) Qty (4) Total (12)
            sb.AppendLine("Item            Qty       Total ");
            sb.AppendLine(new string('-', lineWidth));

            foreach (var item in sale.Items)
            {
                var name = item.ProductName.Length > 14 ? item.ProductName[..14] : item.ProductName;
                sb.AppendLine($"{name,-14} {item.Quantity,5:0.##} {item.TotalAmount,10:0.00}");
            }
        }
        else
        {
            // 48 chars: Item (22) Rate (8) Qty (6) Total (12)
            sb.AppendLine("Item                  Rate    Qty         Total ");
            sb.AppendLine(new string('-', lineWidth));

            foreach (var item in sale.Items)
            {
                var name = item.ProductName.Length > 20 ? item.ProductName[..20] : item.ProductName;
                sb.AppendLine($"{name,-20} {item.UnitPrice,7:0.00} {item.Quantity,6:0.##} {item.TotalAmount,11:0.00}");
            }
        }

        sb.AppendLine(new string('-', lineWidth));

        // Financial Summary
        sb.AppendLine(FormatLine("Subtotal:", $"{sale.SubTotal:N2}", lineWidth));
        if (sale.DiscountAmount > 0)
            sb.AppendLine(FormatLine("Discount:", $"-{sale.DiscountAmount:N2}", lineWidth));

        if (sale.CgstAmount > 0)
            sb.AppendLine(FormatLine("CGST:", $"{sale.CgstAmount:N2}", lineWidth));
        if (sale.SgstAmount > 0)
            sb.AppendLine(FormatLine("SGST:", $"{sale.SgstAmount:N2}", lineWidth));
        if (sale.IgstAmount > 0)
            sb.AppendLine(FormatLine("IGST:", $"{sale.IgstAmount:N2}", lineWidth));

        if (sale.RoundOff != 0)
            sb.AppendLine(FormatLine("Round Off:", $"{sale.RoundOff:N2}", lineWidth));

        sb.AppendLine(new string('=', lineWidth));
        sb.AppendLine(FormatLine("TOTAL PAYABLE:", $"Rs. {sale.TotalAmount:N2}", lineWidth));
        sb.AppendLine(new string('=', lineWidth));

        // Payment Details
        foreach (var p in sale.Payments)
        {
            sb.AppendLine(FormatLine($"Paid via {p.PaymentMode}:", $"Rs. {p.Amount:N2}", lineWidth));
        }

        if (sale.BalanceAmount > 0)
        {
            sb.AppendLine(FormatLine("Udhar (Balance):", $"Rs. {sale.BalanceAmount:N2}", lineWidth));
        }

        if (!string.IsNullOrWhiteSpace(shop.UpiId))
        {
            sb.AppendLine(new string('-', lineWidth));
            sb.AppendLine(CenterText($"UPI: {shop.UpiId}", lineWidth));
        }

        sb.AppendLine(new string('-', lineWidth));
        sb.AppendLine(CenterText("Thank you! Visit again.", lineWidth));
        sb.AppendLine(CenterText(shop.TermsAndConditions ?? "Goods once sold will not be taken back without bill.", lineWidth));

        return sb.ToString();
    }

    private static string CenterText(string text, int width)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        if (text.Length >= width) return text[..width];
        int leftPadding = (width - text.Length) / 2;
        return text.PadLeft(leftPadding + text.Length).PadRight(width);
    }

    private static string FormatLine(string left, string right, int width)
    {
        int availableSpace = width - left.Length - right.Length;
        if (availableSpace < 1)
            return $"{left} {right}";
        return left + new string(' ', availableSpace) + right;
    }
}

