# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 7 Execution)

1. **Implement Customer & Udhar (Credit) Backend APIs (`TrailFlow.Api/Endpoints/CustomerEndpoints.cs`)**:
   - `GET /api/v1/customers`: Paginated customer directory with search by name or mobile, filter by outstanding Udhar.
   - `GET /api/v1/customers/{id}`: Detailed customer profile, credit limit, current balance, and purchase summary.
   - `POST /api/v1/customers`: Create customer with name, phone, address, optional GSTIN, and credit limit.
   - `PUT /api/v1/customers/{id}`: Update customer profile and credit limit.
   - `GET /api/v1/customers/{id}/ledger`: Append-only statement of credit sales, repayments, running balance, and date range filters.
   - `POST /api/v1/customers/{id}/payments`: Record repayment (Cash or UPI) against outstanding Udhar, reducing balance and inserting running balance record into `CustomerLedger`.
   - `GET /api/v1/customers/{id}/whatsapp-reminder`: Generates formatted text message with shop name, outstanding amount, invoice references, and dynamic UPI payment string (`upi://pay?pa=...`) for instant 1-click sharing on WhatsApp.

2. **Automated Unit & Integration Tests**:
   - Ledger debit/credit balance integrity.
   - Credit limit enforcement warnings.
   - Repayment calculation and running balance snapshot correctness.

3. **Proceed to Phase 8**:
   - Supplier & Purchase Management (procurement bills, supplier ledger, and purchase cost preservation).
