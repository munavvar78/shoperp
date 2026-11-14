class ApiConstants {
  // Use 10.0.2.2 for Android emulator, localhost for Windows/Web, or actual host IP
  static const String baseUrl = 'http://10.0.2.2:5000/api/v1';
  static const String localDesktopBaseUrl = 'https://localhost:7001/api/v1';

  // Endpoints
  static const String sendOtp = '/auth/otp/send';
  static const String verifyOtp = '/auth/otp/verify';
  static const String quickPinLogin = '/auth/quick-pin-login';
  static const String refreshToken = '/auth/refresh';
  static const String registerShop = '/auth/shop/register';
  static const String switchShop = '/auth/shop/switch';
  static const String currentUser = '/auth/me';

  static const String products = '/products';
  static const String categories = '/categories';
  static const String stockMovements = '/inventory/movements';
  static const String sales = '/sales';
  static const String customers = '/customers';
  static const String suppliers = '/suppliers';
  static const String expenses = '/expenses';
  static const String reports = '/reports';
  static const String syncBatch = '/sync/batch';
}

