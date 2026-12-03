import 'package:dio/dio.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/network/api_client.dart';
import '../../../core/storage/secure_storage_service.dart';

class SendOtpResult {
  final bool isSuccess;
  final String message;
  final String? devOtp;
  final String? error;

  SendOtpResult({
    required this.isSuccess,
    required this.message,
    this.devOtp,
    this.error,
  });
}

class VerifyOtpResult {
  final bool isSuccess;
  final String? shopName;
  final String? error;

  VerifyOtpResult({
    required this.isSuccess,
    this.shopName,
    this.error,
  });
}

class AuthRepository {
  final ApiClient _apiClient;
  final SecureStorageService _storage;

  AuthRepository({ApiClient? apiClient, SecureStorageService? storage})
      : _apiClient = apiClient ?? ApiClient.instance,
        _storage = storage ?? SecureStorageService();

  Future<SendOtpResult> sendOtp(String phoneNumber) async {
    try {
      final response = await _apiClient.dio.post(
        ApiConstants.sendOtp,
        data: {'phoneNumber': phoneNumber.trim()},
      );

      final data = response.data;
      return SendOtpResult(
        isSuccess: true,
        message: data['message'] ?? 'OTP sent successfully',
        devOtp: data['devOtp']?.toString(),
      );
    } on DioException catch (e) {
      final errorMsg = e.response?.data?['error'] ?? e.message ?? 'Failed to send OTP';
      return SendOtpResult(
        isSuccess: false,
        message: errorMsg,
        error: errorMsg,
      );
    } catch (e) {
      return SendOtpResult(
        isSuccess: false,
        message: e.toString(),
        error: e.toString(),
      );
    }
  }

  Future<VerifyOtpResult> verifyOtp(String phoneNumber, String otpCode) async {
    try {
      final deviceId = await _storage.getDeviceId() ?? 'mobile-device-01';
      final response = await _apiClient.dio.post(
        ApiConstants.verifyOtp,
        data: {
          'phoneNumber': phoneNumber.trim(),
          'otpCode': otpCode.trim(),
          'deviceId': deviceId,
          'deviceName': 'Android Mobile',
        },
      );

      final data = response.data;
      final accessToken = data['accessToken'] as String?;
      final refreshToken = data['refreshToken'] as String?;
      final activeShopId = data['activeShopId'] as String?;
      final shopName = data['shopName'] as String? ?? 'Kirana Store';
      final role = data['role'] as String? ?? 'Owner';

      if (accessToken != null && refreshToken != null) {
        await _storage.saveTokens(
          accessToken: accessToken,
          refreshToken: refreshToken,
          activeShopId: activeShopId,
          shopName: shopName,
          phoneNumber: phoneNumber.trim(),
          userRole: role,
        );
      }

      return VerifyOtpResult(isSuccess: true, shopName: shopName);
    } on DioException catch (e) {
      final errorMsg = e.response?.data?['error'] ?? e.message ?? 'Invalid OTP code';
      return VerifyOtpResult(isSuccess: false, error: errorMsg);
    } catch (e) {
      return VerifyOtpResult(isSuccess: false, error: e.toString());
    }
  }

  Future<bool> isLoggedIn() async {
    final token = await _storage.getAccessToken();
    return token != null && token.isNotEmpty;
  }

  Future<String?> getShopName() => _storage.getShopName();
  Future<String?> getPhoneNumber() => _storage.getPhoneNumber();
  Future<String?> getUserRole() => _storage.getUserRole();

  Future<void> logout() async {
    try {
      final refreshToken = await _storage.getRefreshToken();
      if (refreshToken != null && refreshToken.isNotEmpty) {
        await _apiClient.dio.post(
          ApiConstants.logout,
          data: {'refreshToken': refreshToken},
        );
      }
    } catch (_) {
      // Best-effort server token revocation; always clear local session
    } finally {
      await _storage.clearSession();
    }
  }
}

