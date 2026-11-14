# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 9 Execution)

1. **Implement Expenses & Financial Reports APIs (`TrailFlow.Api/Endpoints/ExpenseAndReportEndpoints.cs`)**:
   - `GET /api/v1/expenses/categories` & `POST /api/v1/expenses/categories` (Rent, Electricity, Salary, Transport, Maintenance, Packaging, Miscellaneous).
   - `GET /api/v1/expenses` & `POST /api/v1/expenses` (Date, amount, payment mode, description, optional receipt URL).
   - `GET /api/v1/reports/profit-and-loss`:
     - Revenue calculation: `GrossSales - TotalDiscounts - TotalReturns = NetRevenue`.
     - Cost of Goods Sold (COGS): `Sum(saleItem.Quantity * saleItem.PurchaseCostPerUnit)`.
     - Gross Profit: `NetRevenue - COGS`.
     - Operating Expenses: `Sum(expenses.Amount)`.
     - Estimated Net Operating Profit: `GrossProfit - OperatingExpenses`.
     - Profit Margin Percentage: `(GrossProfit / NetRevenue) * 100`.
   - `GET /api/v1/reports/gst-summary`:
     - Taxable turnover, CGST collected, SGST collected, IGST collected, breakdown by tax rate slab (0%, 5%, 12%, 18%, 28%) for easy Indian GSTR-1 and GSTR-3B monthly filing.
   - `GET /api/v1/reports/inventory-valuation`:
     - Total current stock quantity, total inventory purchase value, and potential sales value.

2. **Automated Unit & Integration Tests**:
   - P&L calculation accuracy and accounting assumptions.
   - Distinction between total sales turnover and net operating profit.
   - Expense categorization and date filtering.

3. **Proceed to Phase 10**:
   - Offline-First Functionality and Synchronization Engine (Local SQLite/Drift, Durable Outbox Sync Queue, `/api/v1/sync/batch`, and conflict resolution).
