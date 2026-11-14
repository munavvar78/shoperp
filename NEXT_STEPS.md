# TrailFlow Retail – Next Steps

## Immediate Next Actions (Phase 4 Execution)

1. **Initialize Flutter Mobile Project Foundation (`src/mobile/trailflow_mobile`)**:
   - Establish Clean Architecture & Feature-First Directory Structure:
     - `lib/core/` (constants, network, theme, router, local_db, utils)
     - `lib/features/auth/` (presentation, domain, data)
     - `lib/features/dashboard/`
     - `lib/features/billing/` (rapid POS cart, barcode scan, GST calculation)
     - `lib/features/products/` (catalog, stock alerts)
     - `lib/features/inventory/` (stock adjustments, ledger)
     - `lib/features/customers/` (Udhar ledger, WhatsApp reminders)
     - `lib/features/reports/` (P&L, GST summary)
     - `lib/features/settings/` (thermal printer, shop profile, language)
     - `lib/l10n/` (English, Hindi, Gujarati translations)

2. **Design System & Material 3 Indian Retail Theme**:
   - Primary palette: Indian deep saffron / emerald green / navy blue for trust and high contrast.
   - Large touch targets (minimum 48dp) suitable for dusty shop environments and rapid Kirana checkout.
   - Light and Dark themes supporting accessible contrast.

3. **Riverpod State Management & GoRouter**:
   - Auth state provider and route redirection (redirect unauthenticated users to `/login`, users without shop to `/shop-setup`, and active cashiers to `/billing` or `/dashboard`).
   - Bottom navigation shell with 5 key tabs: Home, Billing (prominent FAB/action), Inventory, Reports, More.

4. **Localization Setup (English, Hindi, Gujarati)**:
   - Currency formatters for Indian numbering system (₹ 1,23,456.78).
   - Localized strings for POS, Udhar, stock alerts, and receipt printing.

5. **Dio Network Client**:
   - JWT interceptor with auto-refresh mechanism using `RefreshToken` endpoint.
   - Exponential backoff and offline detection.
