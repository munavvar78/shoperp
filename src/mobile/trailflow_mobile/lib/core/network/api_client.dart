import 'dart:async';
import 'package:dio/dio.dart';
import '../constants/api_constants.dart';
import '../storage/secure_storage_service.dart';

class ApiClient {
  late final Dio dio;
  final SecureStorageService secureStorage;

  /// Single-flight mutex preventing concurrent 401 responses from triggering
  /// duplicate refresh calls (which would activate backend token-family breach revocation).
  Completer<String?>? _refreshCompleter;

  static final ApiClient instance = ApiClient(secureStorage: SecureStorageService());

  ApiClient({required this.secureStorage, String? customBaseUrl}) {
    dio = Dio(
      BaseOptions(
        baseUrl: customBaseUrl ?? ApiConstants.baseUrl,
        connectTimeout: const Duration(seconds: 15),
        receiveTimeout: const Duration(seconds: 15),
        headers: {
          'Content-Type': 'application/json',
          'Accept': 'application/json',
        },
      ),
    );

    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) async {
          final configuredUrl = await secureStorage.getBaseUrl();
          if (options.baseUrl != configuredUrl) {
            options.baseUrl = configuredUrl;
          }

          final token = await secureStorage.getAccessToken();
          if (token != null && token.isNotEmpty) {
            options.headers['Authorization'] = 'Bearer $token';
          }
          return handler.next(options);
        },
        onError: (DioException error, handler) async {
          final alreadyRetried = error.requestOptions.extra['_retried'] == true;
          final isAuthEndpoint = error.requestOptions.path.contains('/auth/');

          if (error.response?.statusCode == 401 && !alreadyRetried && !isAuthEndpoint) {
            final newAccessToken = await _refreshAccessTokenSingleFlight();
            if (newAccessToken != null && newAccessToken.isNotEmpty) {
              error.requestOptions.extra['_retried'] = true;
              error.requestOptions.headers['Authorization'] = 'Bearer $newAccessToken';
              try {
                final retryResponse = await dio.fetch(error.requestOptions);
                return handler.resolve(retryResponse);
              } on DioException catch (retryError) {
                return handler.next(retryError);
              }
            }
          }
          return handler.next(error);
        },
      ),
    );
  }

  Future<String?> _refreshAccessTokenSingleFlight() async {
    if (_refreshCompleter != null) {
      return _refreshCompleter!.future;
    }

    final completer = Completer<String?>();
    _refreshCompleter = completer;

    try {
      final refreshToken = await secureStorage.getRefreshToken();
      final deviceId = await secureStorage.getDeviceId() ?? 'mobile-device-01';
      final currentBase = await secureStorage.getBaseUrl();

      if (refreshToken == null || refreshToken.isEmpty) {
        completer.complete(null);
        return null;
      }

      final refreshResponse = await Dio().post(
        '$currentBase${ApiConstants.refreshToken}',
        data: {
          'refreshToken': refreshToken,
          'deviceId': deviceId,
        },
      );

      if (refreshResponse.statusCode == 200) {
        final newAccessToken = refreshResponse.data['accessToken'] as String?;
        final newRefreshToken = refreshResponse.data['refreshToken'] as String?;

        if (newAccessToken != null && newRefreshToken != null) {
          await secureStorage.saveTokens(
            accessToken: newAccessToken,
            refreshToken: newRefreshToken,
          );
          completer.complete(newAccessToken);
          return newAccessToken;
        }
      }

      await secureStorage.clearSession();
      completer.complete(null);
      return null;
    } catch (_) {
      await secureStorage.clearSession();
      if (!completer.isCompleted) {
        completer.complete(null);
      }
      return null;
    } finally {
      _refreshCompleter = null;
    }
  }
}
