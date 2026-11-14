# TrailFlow Retail – Task Tracker

Tracking statuses:
- `NOT_STARTED`
- `IN_PROGRESS`
- `BLOCKED`
- `COMPLETED`
- `NEEDS_VERIFICATION`

---

## Phase 1: Product Architecture, Specifications & Requirements
- [x] **Task 1.1**: Inspect development environment, verify toolchains and available runtimes. `[COMPLETED]`
  - *Verification Details:* Dotnet 10/9/8 SDK verified; Docker 28.3.2 verified; Git verified. Git initialized.
- [x] **Task 1.2**: Author comprehensive architectural design document (`ARCHITECTURE.md`). `[COMPLETED]`
  - *Verification Details:* System overview, multi-tenancy, ER schema, GST math, inventory ledger invariants, sync engine, security.
- [x] **Task 1.3**: Author complete development plan (`DEVELOPMENT_PLAN.md`). `[COMPLETED]`
  - *Verification Details:* 14 distinct phases with detailed objectives and deliverables.
- [x] **Task 1.4**: Author task tracker (`TASK_TRACKER.md`) and session persistence documentation (`DEVELOPMENT_LOG.md`, `CURRENT_PROGRESS.md`, `NEXT_STEPS.md`, `KNOWN_ISSUES.md`). `[COMPLETED]`
  - *Verification Details:* All 7 session persistence files created and aligned.

---

## Phase 2: Database Schema & Backend Foundation
- [ ] **Task 2.1**: Initialize ASP.NET Core Clean Architecture solution and projects (`Domain`, `Application`, `Infrastructure`, `Api`, `UnitTests`). `[NOT_STARTED]`
  - *Verification Details:* Solution builds cleanly with `dotnet build`.
- [ ] **Task 2.2**: Implement core Domain entities, enums, value objects, and domain exceptions. `[NOT_STARTED]`
  - *Verification Details:* Unit tests verify entity creation, invariants, and validation.
- [ ] **Task 2.3**: Implement Entity Framework Core `ApplicationDbContext` with `ShopId` tenant isolation query filters and audited base classes. `[NOT_STARTED]`
  - *Verification Details:* Multi-tenant query isolation verified via unit/integration tests.
- [ ] **Task 2.4**: Create `docker-compose.yml` for PostgreSQL 16 and Redis. `[NOT_STARTED]`
  - *Verification Details:* Containers launch cleanly and pass health checks.
- [ ] **Task 2.5**: Generate initial EF Core database migrations and verify schema against PostgreSQL. `[NOT_STARTED]`
  - *Verification Details:* Database migrations apply successfully.

---

## Phase 3: Authentication, Authorization & Multi-Shop Architecture
- [ ] **Task 3.1**: Implement User entity, password hashing (Argon2id/BCrypt), and Phone + OTP service. `[NOT_STARTED]`
  - *Verification Details:* OTP generation, verification, and expiration tests pass.
- [ ] **Task 3.2**: Implement JWT token generator with access token, refresh token rotation, and device/session tracking. `[NOT_STARTED]`
  - *Verification Details:* Token issuance, refresh rotation, and revocation tests pass.
- [ ] **Task 3.3**: Implement Shop onboarding and multi-shop membership switching. `[NOT_STARTED]`
  - *Verification Details:* User can create shop, switch active shop, and obtain scoped claims.
- [ ] **Task 3.4**: Implement Role-based & Permission-based authorization middleware/handlers. `[NOT_STARTED]`
  - *Verification Details:* Forbidden requests appropriately return 403.

---

## Phase 4: Flutter Project Foundation & Design System
- [ ] **Task 4.1**: Initialize Flutter project structure with Clean Architecture & feature-first folders. `[NOT_STARTED]`
  - *Verification Details:* Flutter project compiles and runs test harness.
- [ ] **Task 4.2**: Implement Material 3 Indian retail theme (Light & Dark), colors, typography, and responsive layouts. `[NOT_STARTED]`
  - *Verification Details:* Theme toggle and widget test verification.
- [ ] **Task 4.3**: Set up Riverpod state management and GoRouter navigation with auth guards. `[NOT_STARTED]`
  - *Verification Details:* Route redirection tests for authenticated vs. unauthenticated state.
- [ ] **Task 4.4**: Configure localization infrastructure (English, Hindi, Gujarati). `[NOT_STARTED]`
  - *Verification Details:* Strings render accurately across all 3 locales.
- [ ] **Task 4.5**: Implement Dio HTTP network client with JWT refresh interceptor and error handlers. `[NOT_STARTED]`
  - *Verification Details:* Mock network test verifying automatic 401 token refresh.

---

## Phase 5: Product & Inventory Management
- [ ] **Task 5.1**: Build Product & Category backend APIs with SKU, barcode, unit, HSN, and tax rate. `[NOT_STARTED]`
  - *Verification Details:* CRUD endpoints pass automated validation and integration tests.
- [ ] **Task 5.2**: Implement strict double-entry stock movement ledger on backend (`StockMovement`). `[NOT_STARTED]`
  - *Verification Details:* Concurrency and stock adjustment unit tests verify ledger balance.
- [ ] **Task 5.3**: Build mobile Product catalog screen with search, category filtering, and barcode scanner integration. `[NOT_STARTED]`
  - *Verification Details:* Widget tests for product list, search, and detail screens.
- [ ] **Task 5.4**: Implement low-stock alert notifications and bulk product import (CSV/Excel). `[NOT_STARTED]`
  - *Verification Details:* CSV parsing and import validation tests.

---

## Phase 6: Billing & POS Engine (Sub-Second Invoicing)
- [ ] **Task 6.1**: Implement GST calculation service on backend and client (CGST, SGST, IGST, discounts, round-off). `[NOT_STARTED]`
  - *Verification Details:* Comprehensive unit tests against real Indian tax invoice test vectors.
- [ ] **Task 6.2**: Implement atomic Sale checkout API with idempotency lock and stock decrement. `[NOT_STARTED]`
  - *Verification Details:* Concurrent sale checkout tests pass without stock corruption.
- [ ] **Task 6.3**: Build mobile POS billing screen (fast product search, quick qty adjustment, payment modal). `[NOT_STARTED]`
  - *Verification Details:* POS widget test verifies cart calculation and order placement flow.
- [ ] **Task 6.4**: Implement professional invoice PDF generation (GST Invoice, Bill of Supply, Non-GST). `[NOT_STARTED]`
  - *Verification Details:* PDF generation test creates valid, well-formatted documents.
- [ ] **Task 6.5**: Implement Bluetooth and Network ESC/POS thermal printing (58mm / 80mm). `[NOT_STARTED]`
  - *Verification Details:* Thermal byte stream formatting unit tests pass.

---

## Phase 7: Customer & Udhar (Credit Ledger) Management
- [ ] **Task 7.1**: Build Customer CRUD APIs with GSTIN, address, and credit limits. `[NOT_STARTED]`
  - *Verification Details:* API tests verify customer persistence and validation.
- [ ] **Task 7.2**: Implement Customer Udhar ledger backend service (credit sales, payments, running balance). `[NOT_STARTED]`
  - *Verification Details:* Ledger debit/credit balance tests pass.
- [ ] **Task 7.3**: Build mobile Customer & Udhar screens with balance statements and WhatsApp payment reminder sharing. `[NOT_STARTED]`
  - *Verification Details:* UI tests for Udhar ledger and reminder text generation.

---

## Phase 8: Supplier & Purchase Management
- [ ] **Task 8.1**: Build Supplier CRUD and Purchase bill receiving APIs. `[NOT_STARTED]`
  - *Verification Details:* Stock increases correctly and purchase price updates.
- [ ] **Task 8.2**: Implement Purchase return workflow and supplier ledger. `[NOT_STARTED]`
  - *Verification Details:* Supplier balance and stock adjustment tests pass.
- [ ] **Task 8.3**: Build mobile Purchase management and Supplier ledger screens. `[NOT_STARTED]`
  - *Verification Details:* Mobile purchase workflow widget tests.

---

## Phase 9: Expenses & Financial Reports (P&L, COGS, Tax Reports)
- [ ] **Task 9.1**: Implement Expense tracker APIs with categories, dates, and receipts. `[NOT_STARTED]`
  - *Verification Details:* Expense recording and summary tests.
- [ ] **Task 9.2**: Implement Financial calculation engine: Revenue, Discounts, Returns, COGS, Gross Profit, Operating Expenses, Net Profit. `[NOT_STARTED]`
  - *Verification Details:* Accounting calculation unit tests verify exact P&L formula compliance.
- [ ] **Task 9.3**: Implement GST Summary reports (Taxable value, CGST, SGST, IGST) and sales analytics. `[NOT_STARTED]`
  - *Verification Details:* Report export tests (PDF and Excel/CSV).
- [ ] **Task 9.4**: Build mobile Reports dashboard with charts, date filters, and export options. `[NOT_STARTED]`
  - *Verification Details:* Dashboard widget tests.

---

## Phase 10: Offline-First Functionality & Synchronization Engine
- [ ] **Task 10.1**: Implement local SQLite / Drift database schema on mobile. `[NOT_STARTED]`
  - *Verification Details:* Local CRUD operations pass in test environment.
- [ ] **Task 10.2**: Implement durable Outbox Sync Queue on mobile. `[NOT_STARTED]`
  - *Verification Details:* Offline transaction queue persistence tests.
- [ ] **Task 10.3**: Implement backend sync batch endpoint (`/api/v1/sync/batch`) with idempotency and conflict handling. `[NOT_STARTED]`
  - *Verification Details:* Idempotent batch sync integration tests pass.
- [ ] **Task 10.4**: Implement multi-cashier stock discrepancy detection and user alert UI. `[NOT_STARTED]`
  - *Verification Details:* Conflict simulation tests pass.

---

## Phase 11: Staff Management & Granular Permissions
- [ ] **Task 11.1**: Build Staff management APIs (Invite, assign role, revoke access). `[NOT_STARTED]`
  - *Verification Details:* Staff invitation and role validation tests.
- [ ] **Task 11.2**: Implement granular UI and API permission barriers (e.g. Cashier restricted from seeing purchase costs/profits). `[NOT_STARTED]`
  - *Verification Details:* Permission barrier tests pass.
- [ ] **Task 11.3**: Implement security audit logging for sensitive actions. `[NOT_STARTED]`
  - *Verification Details:* Audit log query and creation tests.

---

## Phase 12: Security Hardening, Audit & Performance Optimization
- [ ] **Task 12.1**: Perform input validation, SQL injection prevention, and tenant boundary penetration tests. `[NOT_STARTED]`
  - *Verification Details:* Cross-tenant access attempt tests strictly return 403/404.
- [ ] **Task 12.2**: Configure API rate limiting and security headers. `[NOT_STARTED]`
  - *Verification Details:* Rate limiter throttles excess requests.
- [ ] **Task 12.3**: Optimize database indexes and benchmark sub-second billing throughput. `[NOT_STARTED]`
  - *Verification Details:* Query execution plans verify index scans on high-cardinality queries.

---

## Phase 13: UI/UX Polishing & Localization (English, Hindi, Gujarati)
- [ ] **Task 13.1**: Complete Gujarati and Hindi translations for all UI screens. `[NOT_STARTED]`
  - *Verification Details:* Localization test verifies all translation keys exist.
- [ ] **Task 13.2**: Polish touch-friendly UI, empty states, error boundaries, and haptics for shopkeepers. `[NOT_STARTED]`
  - *Verification Details:* UI audit for small Kirana screen usability.

---

## Phase 14: Deployment Readiness, Docker, CI/CD & Final Verification
- [ ] **Task 14.1**: Build production multi-stage Dockerfiles and `docker-compose.yml`. `[NOT_STARTED]`
  - *Verification Details:* Docker build succeeds and services start healthy.
- [ ] **Task 14.2**: Configure GitHub Actions CI/CD workflows for automated build and testing. `[NOT_STARTED]`
  - *Verification Details:* Workflow yaml lint and test run pass.
- [ ] **Task 14.3**: Author production deployment documentation and operator handbook. `[NOT_STARTED]`
  - *Verification Details:* Documentation complete and validated.

