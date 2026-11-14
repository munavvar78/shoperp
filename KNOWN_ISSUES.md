# TrailFlow Retail – Known Issues & Environmental Mitigations

## Environment Tracking

| Tool / Dependency | Host Status | Mitigation / Strategy |
| :--- | :--- | :--- |
| **.NET SDK** | `10.0.400` installed | Projects can target `net9.0` or `net8.0` with full C# 12/13 feature set for broad cross-platform stability. |
| **Docker** | `28.3.2` installed | Used for running PostgreSQL 16, Redis, and multi-stage container builds. |
| **Git** | `2.52.0` installed | Active git repository initialized at project root. |
| **Flutter SDK** | Not in host system PATH | Flutter mobile client codebase will be created with standard Flutter 3 project structure, clean-architecture directory layout, pubspec specifications, Dart unit tests, and widget tests. If host lacks Flutter CLI directly in PATH, Docker/Dart tooling or environment path addition will be used. |

## Technical Considerations & Invariants to Watch
1. **GST Calculation Rounding:**
   - Rounding differences can accumulate if item-level taxes are rounded before summing. TrailFlow follows the standard CBIC guideline: calculate tax per tax-slab line item, sum taxes, and perform a single final bill round-off to the nearest rupee, preserving the `RoundOff` delta on the invoice.
2. **Concurrent Cashier Checkouts:**
   - Database transactions must lock product inventory rows using `SELECT FOR UPDATE` or atomic decrement statements (`UPDATE products SET current_stock = current_stock - @qty WHERE id = @id`) to prevent race conditions during high-speed Kirana checkouts.
3. **Multi-Tenant Leak Prevention:**
   - Never accept `ShopId` blindly from client JSON bodies. Always extract `ShopId` from validated JWT claims and enforce it through EF Core Global Query Filters.

