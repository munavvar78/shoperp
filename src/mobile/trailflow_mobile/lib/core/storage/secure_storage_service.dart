import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import '../constants/api_constants.dart';

class SecureStorageService {
  final FlutterSecureStorage _storage;

  SecureStorageService({FlutterSecureStorage? storage})
      : _storage = storage ?? const FlutterSecureStorage();

  static const String _keyAccessToken = 'jwt_access_token';
  static const String _keyRefreshToken = 'jwt_refresh_token';
  static const String _keyActiveShopId = 'active_shop_id';
  static const String _keyShopName = 'shop_name';
  static const String _keyPhoneNumber = 'user_phone';
  static const String _keyUserRole = 'user_role';
  static const String _keyDeviceId = 'device_id';
  static const String _keyCustomBaseUrl = 'custom_base_url';

  Future<void> saveTokens({
    required String accessToken,
    required String refreshToken,
    String? activeShopId,
    String? shopName,
    String? phoneNumber,
    String? userRole,
  }) async {
    await _storage.write(key: _keyAccessToken, value: accessToken);
    await _storage.write(key: _keyRefreshToken, value: refreshToken);
    if (activeShopId != null) {
      await _storage.write(key: _keyActiveShopId, value: activeShopId);
    }
    if (shopName != null) {
      await _storage.write(key: _keyShopName, value: shopName);
    }
    if (phoneNumber != null) {
      await _storage.write(key: _keyPhoneNumber, value: phoneNumber);
    }
    if (userRole != null) {
      await _storage.write(key: _keyUserRole, value: userRole);
    }
  }

  Future<String?> getAccessToken() => _storage.read(key: _keyAccessToken);
  Future<String?> getRefreshToken() => _storage.read(key: _keyRefreshToken);
  Future<String?> getActiveShopId() => _storage.read(key: _keyActiveShopId);
  Future<String?> getShopName() => _storage.read(key: _keyShopName);
  Future<String?> getPhoneNumber() => _storage.read(key: _keyPhoneNumber);
  Future<String?> getUserRole() => _storage.read(key: _keyUserRole);
  Future<String?> getDeviceId() => _storage.read(key: _keyDeviceId);

  Future<void> setDeviceId(String deviceId) => _storage.write(key: _keyDeviceId, value: deviceId);

  Future<String> getBaseUrl() async {
    final customUrl = await _storage.read(key: _keyCustomBaseUrl);
    if (customUrl != null && customUrl.isNotEmpty) {
      return customUrl;
    }
    return ApiConstants.baseUrl;
  }

  Future<void> setBaseUrl(String url) => _storage.write(key: _keyCustomBaseUrl, value: url);

  /// Clears authenticated user session while preserving device ID and custom server URL.
  Future<void> clearSession() async {
    await _storage.delete(key: _keyAccessToken);
    await _storage.delete(key: _keyRefreshToken);
    await _storage.delete(key: _keyActiveShopId);
    await _storage.delete(key: _keyShopName);
    await _storage.delete(key: _keyPhoneNumber);
    await _storage.delete(key: _keyUserRole);
  }

  Future<void> clearAll() async {
    await _storage.deleteAll();
  }
}
