import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class SecureStorageService {
  final FlutterSecureStorage _storage;

  SecureStorageService({FlutterSecureStorage? storage})
      : _storage = storage ?? const FlutterSecureStorage();

  static const String _keyAccessToken = 'jwt_access_token';
  static const String _keyRefreshToken = 'jwt_refresh_token';
  static const String _keyActiveShopId = 'active_shop_id';
  static const String _keyUserRole = 'user_role';
  static const String _keyDeviceId = 'device_id';

  Future<void> saveTokens({
    required String accessToken,
    required String refreshToken,
    String? activeShopId,
    String? userRole,
  }) async {
    await _storage.write(key: _keyAccessToken, value: accessToken);
    await _storage.write(key: _keyRefreshToken, value: refreshToken);
    if (activeShopId != null) {
      await _storage.write(key: _keyActiveShopId, value: activeShopId);
    }
    if (userRole != null) {
      await _storage.write(key: _keyUserRole, value: userRole);
    }
  }

  Future<String?> getAccessToken() => _storage.read(key: _keyAccessToken);
  Future<String?> getRefreshToken() => _storage.read(key: _keyRefreshToken);
  Future<String?> getActiveShopId() => _storage.read(key: _keyActiveShopId);
  Future<String?> getUserRole() => _storage.read(key: _keyUserRole);
  Future<String?> getDeviceId() => _storage.read(key: _keyDeviceId);

  Future<void> setDeviceId(String deviceId) => _storage.write(key: _keyDeviceId, value: deviceId);

  Future<void> clearAll() async {
    await _storage.deleteAll();
  }
}

