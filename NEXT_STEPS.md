# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 6 Execution)

1. **Implement Atomic Sale Checkout API (`POST /api/v1/sales/checkout`)**:
   - Idempotency key lock to prevent double clicks / network retry duplications.
   - Fetch shop and customer state codes (for intra-state CGST+SGST vs. inter-state IGST).
   - Calculate line taxes using `IGstCalculationService`.
   - Atomically decrement product stocks and create outbound `StockMovement` records (MovementType.Sale).
   - If payment contains Udhar (Credit), record in `CustomerLedger` and update `customer.CurrentBalance`.
   - Generate unique sequential invoice number (e.g. `INV-001001`).
   - Commit all operations in an ACID database transaction.

2. **Implement Sales History & Returns APIs**:
   - `GET /api/v1/sales` (date filters, customer filter, search by invoice #).
   - `GET /api/v1/sales/{id}` (full bill breakdown).
   - `POST /api/v1/sales/{id}/return` (full or partial return, marking whether items are physically restocked, generating refund/reversal).

3. **ESC/POS Thermal Printing & PDF Invoicing Engine**:
   - 58mm and 80mm ESC/POS byte sequence generation for Bluetooth/Network receipt printers.
   - Vector PDF generation template.

4. **Automated Unit & Integration Tests**:
   - Double-tap / idempotency key deduplication test.
   - Multi-cashier concurrent checkout test.
   - Partial return with selective restocking.
