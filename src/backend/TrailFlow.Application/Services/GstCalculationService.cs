namespace TrailFlow.Application.Services;

public record GstItemInput(
    Guid ProductId,
    string ProductName,
    string? HsnCode,
    decimal Quantity,
    decimal UnitPrice,
    decimal ItemDiscount,
    decimal TaxRatePercentage,
    decimal PurchaseCostPerUnit);

public record GstItemOutput(
    Guid ProductId,
    string ProductName,
    string? HsnCode,
    decimal Quantity,
    decimal UnitPrice,
    decimal GrossAmount,
    decimal ItemDiscount,
    decimal ProportionalBillDiscount,
    decimal TotalDiscount,
    decimal TaxableAmount,
    decimal TaxRatePercentage,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal TotalTaxAmount,
    decimal LineTotal,
    decimal PurchaseCostPerUnit);

public record GstCalculationResult(
    List<GstItemOutput> Items,
    decimal SubTotal,
    decimal TotalDiscount,
    decimal TaxableAmount,
    decimal TotalCgst,
    decimal TotalSgst,
    decimal TotalIgst,
    decimal TotalTax,
    decimal ExactTotal,
    decimal RoundOff,
    decimal FinalPayableAmount);

public interface IGstCalculationService
{
    GstCalculationResult CalculateInvoice(
        string shopStateCode,
        string? customerStateCode,
        List<GstItemInput> items,
        decimal billDiscount = 0m);
}

public class GstCalculationService : IGstCalculationService
{
    public GstCalculationResult CalculateInvoice(
        string shopStateCode,
        string? customerStateCode,
        List<GstItemInput> items,
        decimal billDiscount = 0m)
    {
        if (items == null || items.Count == 0)
        {
            return new GstCalculationResult(
                new List<GstItemOutput>(), 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);
        }

        // Intra-state if customer state is same as shop state, or not specified (B2C local)
        bool isIntraState = string.IsNullOrWhiteSpace(customerStateCode) ||
                            string.Equals(shopStateCode.Trim(), customerStateCode.Trim(), StringComparison.OrdinalIgnoreCase);

        decimal rawSubTotal = items.Sum(i => i.Quantity * i.UnitPrice);
        decimal totalItemDiscounts = items.Sum(i => i.ItemDiscount);
        decimal totalGrossAfterItemDiscount = rawSubTotal - totalItemDiscounts;

        var outputItems = new List<GstItemOutput>();

        foreach (var item in items)
        {
            decimal gross = item.Quantity * item.UnitPrice;
            decimal itemDiscount = item.ItemDiscount;

            // Apportion bill-level discount proportionally across items
            decimal propBillDiscount = 0m;
            if (billDiscount > 0 && totalGrossAfterItemDiscount > 0)
            {
                decimal itemNetPortion = gross - itemDiscount;
                propBillDiscount = Math.Round((itemNetPortion / totalGrossAfterItemDiscount) * billDiscount, 2, MidpointRounding.AwayFromZero);
            }

            decimal totalDiscount = itemDiscount + propBillDiscount;
            decimal taxable = Math.Max(0m, gross - totalDiscount);
            decimal taxRate = item.TaxRatePercentage;

            decimal cgst = 0m;
            decimal sgst = 0m;
            decimal igst = 0m;

            if (taxRate > 0)
            {
                if (isIntraState)
                {
                    decimal halfRate = taxRate / 2m;
                    cgst = Math.Round(taxable * (halfRate / 100m), 2, MidpointRounding.AwayFromZero);
                    sgst = Math.Round(taxable * (halfRate / 100m), 2, MidpointRounding.AwayFromZero);
                }
                else
                {
                    igst = Math.Round(taxable * (taxRate / 100m), 2, MidpointRounding.AwayFromZero);
                }
            }

            decimal totalTax = cgst + sgst + igst;
            decimal lineTotal = taxable + totalTax;

            outputItems.Add(new GstItemOutput(
                item.ProductId,
                item.ProductName,
                item.HsnCode,
                item.Quantity,
                item.UnitPrice,
                gross,
                itemDiscount,
                propBillDiscount,
                totalDiscount,
                taxable,
                taxRate,
                cgst,
                sgst,
                igst,
                totalTax,
                lineTotal,
                item.PurchaseCostPerUnit));
        }

        decimal subTotal = outputItems.Sum(i => i.GrossAmount);
        decimal sumTotalDiscount = outputItems.Sum(i => i.TotalDiscount);
        decimal sumTaxable = outputItems.Sum(i => i.TaxableAmount);
        decimal sumCgst = outputItems.Sum(i => i.CgstAmount);
        decimal sumSgst = outputItems.Sum(i => i.SgstAmount);
        decimal sumIgst = outputItems.Sum(i => i.IgstAmount);
        decimal sumTax = sumCgst + sumSgst + sumIgst;

        decimal exactTotal = sumTaxable + sumTax;
        decimal roundedTotal = Math.Round(exactTotal, 0, MidpointRounding.AwayFromZero);
        decimal roundOff = Math.Round(roundedTotal - exactTotal, 2);

        return new GstCalculationResult(
            outputItems,
            subTotal,
            sumTotalDiscount,
            sumTaxable,
            sumCgst,
            sumSgst,
            sumIgst,
            sumTax,
            exactTotal,
            roundOff,
            roundedTotal);
    }
}

