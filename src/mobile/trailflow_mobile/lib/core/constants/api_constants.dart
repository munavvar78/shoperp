import 'package:flutter/foundation.dart' show kIsWeb;

class ApiConstants {
  // Local Development Backend URL (default for desktop/web)
  static const String localDesktopBaseUrl = 'http://localhost:5242/api/v1';

  // Local Wi-Fi Network URL (default for Android APK on same Wi-Fi; editable in Login/Settings)
  static const String localWifiUrl = 'http://192.168.5.154:5242/api/v1';

  // Platform-aware Default Base URL
  static String get baseUrl => kIsWeb ? localDesktopBaseUrl : localWifiUrl;

  // Authentication Endpoints
  static const String sendOtp = '/auth/otp/send';
  static const String verifyOtp = '/auth/otp/verify';
  static const String quickPinLogin = '/auth/quick-pin-login';
  static const String refreshToken = '/auth/refresh';
  static const String logout = '/auth/logout';
  static const String registerShop = '/auth/shop/register';
  static const String switchShop = '/auth/shop/switch';
  static const String currentUser = '/auth/me';

  // Shop & Settings
  static const String shopProfile = '/shop/profile';
  static const String shopUploadQr = '/shop/upload-qr';
  static const String staff = '/staff';
  static const String expenseCategories = '/expenses/categories';

  /// Converts an API base URL (e.g. http://192.168.5.154:5242/api/v1) into its /api/health URL.
  static String healthUrlFor(String apiBaseUrl) {
    final trimmed = apiBaseUrl.trim().replaceAll(RegExp(r'/+$'), '');
    if (trimmed.endsWith('/api/v1')) {
      return '${trimmed.substring(0, trimmed.length - '/api/v1'.length)}/api/health';
    }
    if (trimmed.endsWith('/v1')) {
      return '${trimmed.substring(0, trimmed.length - '/v1'.length)}/health';
    }
    return '$trimmed/api/health';
  }

  // Catalog & Inventory Endpoints
  static const String products = '/products';
  static const String suggestProductImage = '/products/suggest-image';
  static const String uploadProductImage = '/products/upload-image';
  static const String categories = '/categories';
  static const String units = '/units';
  static const String taxRates = '/tax-rates';
  static const String stockMovements = '/inventory/movements';
  static const String adjustStock = '/inventory/adjust';

  // Sales & Billing Endpoints
  static const String sales = '/sales';
  static const String checkout = '/sales/checkout';

  // Partners & Expenses
  static const String customers = '/customers';
  static const String suppliers = '/suppliers';
  static const String expenses = '/expenses';

  // Reports & Offline Sync
  static const String dashboardSummary = '/reports/dashboard-summary';
  static const String profitAndLoss = '/reports/profit-and-loss';
  static const String gstSummary = '/reports/gst-summary';
  static const String inventoryValuation = '/reports/inventory-valuation';
  static const String syncBatch = '/sync/batch';
  static const String syncPull = '/sync/pull';
}
