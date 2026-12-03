import 'package:dio/dio.dart';
import 'package:image_picker/image_picker.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/network/api_client.dart';
import '../../../core/storage/secure_storage_service.dart';

class ShopProfileModel {
  final String id;
  final String name;
  final int businessType;
  final String? gstin;
  final String addressLine1;
  final String? addressLine2;
  final String city;
  final String state;
  final String stateCode;
  final String pincode;
  final String phone;
  final String? email;
  final String invoicePrefix;
  final int nextInvoiceNumber;
  final String? termsAndConditions;
  final bool isGstRegistered;
  final String? upiId;
  final String? upiPayeeName;
  final String? upiQrImageUrl;
  final String preferredQrMode; // 'Dynamic' | 'Uploaded'

  ShopProfileModel({
    required this.id,
    required this.name,
    required this.businessType,
    this.gstin,
    required this.addressLine1,
    this.addressLine2,
    required this.city,
    required this.state,
    required this.stateCode,
    required this.pincode,
    required this.phone,
    this.email,
    required this.invoicePrefix,
    required this.nextInvoiceNumber,
    this.termsAndConditions,
    required this.isGstRegistered,
    this.upiId,
    this.upiPayeeName,
    this.upiQrImageUrl,
    this.preferredQrMode = 'Dynamic',
  });

  bool get hasUpiConfigured =>
      (upiId != null && upiId!.trim().isNotEmpty) ||
      (upiQrImageUrl != null && upiQrImageUrl!.trim().isNotEmpty);

  String get effectivePayeeName =>
      (upiPayeeName != null && upiPayeeName!.trim().isNotEmpty)
          ? upiPayeeName!.trim()
          : name;

  factory ShopProfileModel.fromJson(Map<String, dynamic> json) {
    return ShopProfileModel(
      id: json['id']?.toString() ?? '',
      name: json['name']?.toString() ?? '',
      businessType: (json['businessType'] as num?)?.toInt() ?? 1,
      gstin: json['gstin']?.toString(),
      addressLine1: json['addressLine1']?.toString() ?? '',
      addressLine2: json['addressLine2']?.toString(),
      city: json['city']?.toString() ?? '',
      state: json['state']?.toString() ?? '',
      stateCode: json['stateCode']?.toString() ?? '24',
      pincode: json['pincode']?.toString() ?? '',
      phone: json['phone']?.toString() ?? '',
      email: json['email']?.toString(),
      invoicePrefix: json['invoicePrefix']?.toString() ?? 'INV-',
      nextInvoiceNumber: (json['nextInvoiceNumber'] as num?)?.toInt() ?? 1,
      termsAndConditions: json['termsAndConditions']?.toString(),
      isGstRegistered: json['isGstRegistered'] as bool? ?? false,
      upiId: json['upiId']?.toString(),
      upiPayeeName: json['upiPayeeName']?.toString(),
      upiQrImageUrl: json['upiQrImageUrl']?.toString(),
      preferredQrMode: json['preferredQrMode']?.toString() ?? 'Dynamic',
    );
  }
}

class ShopRepository {
  final ApiClient _apiClient;
  final SecureStorageService _storage;

  ShopRepository({ApiClient? apiClient, SecureStorageService? storage})
      : _apiClient = apiClient ?? ApiClient.instance,
        _storage = storage ?? SecureStorageService();

  Future<ShopProfileModel?> getShopProfile() async {
    final res = await getShopProfileWithError();
    return res.profile;
  }

  Future<({ShopProfileModel? profile, String? error})> getShopProfileWithError() async {
    try {
      final response = await _apiClient.dio.get(ApiConstants.shopProfile);
      return (
        profile: ShopProfileModel.fromJson(response.data as Map<String, dynamic>),
        error: null,
      );
    } on DioException catch (e) {
      final data = e.response?.data;
      final msg = data is Map
          ? (data['error']?.toString() ?? data['detail']?.toString())
          : null;
      return (
        profile: null,
        error: msg ?? e.message ?? 'Could not load shop settings from server',
      );
    } catch (e) {
      return (profile: null, error: e.toString());
    }
  }

  Future<({bool isSuccess, String? error})> updateShopProfile({
    required String name,
    required int businessType,
    String? gstin,
    required String addressLine1,
    String? addressLine2,
    required String city,
    required String state,
    required String stateCode,
    required String pincode,
    required String phone,
    String? email,
    required String invoicePrefix,
    String? termsAndConditions,
    required bool isGstRegistered,
    String? upiId,
    String? upiPayeeName,
    String? upiQrImageUrl,
    String? preferredQrMode,
    int? nextInvoiceNumber,
  }) async {
    try {
      final response = await _apiClient.dio.put(
        ApiConstants.shopProfile,
        data: {
          'name': name.trim(),
          'businessType': businessType,
          'gstin': gstin?.trim(),
          'addressLine1': addressLine1.trim(),
          'addressLine2': addressLine2?.trim(),
          'city': city.trim(),
          'state': state.trim(),
          'stateCode': stateCode.trim(),
          'pincode': pincode.trim(),
          'phone': phone.trim(),
          'email': email?.trim(),
          'invoicePrefix': invoicePrefix.trim(),
          'termsAndConditions': termsAndConditions?.trim(),
          'isGstRegistered': isGstRegistered,
          'upiId': upiId?.trim(),
          'upiPayeeName': upiPayeeName?.trim(),
          if (upiQrImageUrl != null) 'upiQrImageUrl': upiQrImageUrl.trim(),
          if (preferredQrMode != null) 'preferredQrMode': preferredQrMode,
          if (nextInvoiceNumber != null) 'nextInvoiceNumber': nextInvoiceNumber,
        },
      );
      if (response.statusCode == 200) {
        final token = await _storage.getAccessToken();
        final refresh = await _storage.getRefreshToken();
        if (token != null && refresh != null) {
          await _storage.saveTokens(
            accessToken: token,
            refreshToken: refresh,
            shopName: name.trim(),
          );
        }
        return (isSuccess: true, error: null);
      }
      return (isSuccess: false, error: 'Failed to save shop settings');
    } on DioException catch (e) {
      final data = e.response?.data;
      final msg = data is Map
          ? (data['error']?.toString() ?? data['detail']?.toString())
          : null;
      return (isSuccess: false, error: msg ?? e.message ?? 'Failed to save shop settings');
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  Future<({bool isSuccess, String? imageUrl, String? error})> uploadUpiQrImage(XFile file) async {
    try {
      final bytes = await file.readAsBytes();
      final formData = FormData.fromMap({
        'file': MultipartFile.fromBytes(
          bytes,
          filename: file.name.isNotEmpty ? file.name : 'upi_qr.png',
        ),
      });

      final response = await _apiClient.dio.post(
        ApiConstants.shopUploadQr,
        data: formData,
        options: Options(contentType: 'multipart/form-data'),
      );

      if (response.statusCode == 200) {
        return (
          isSuccess: true,
          imageUrl: response.data['imageUrl']?.toString(),
          error: null,
        );
      }
      return (isSuccess: false, imageUrl: null, error: 'Failed to upload QR image');
    } on DioException catch (e) {
      final data = e.response?.data;
      final msg = data is Map ? (data['error']?.toString() ?? data['detail']?.toString()) : null;
      return (isSuccess: false, imageUrl: null, error: msg ?? e.message ?? 'Upload failed');
    } catch (e) {
      return (isSuccess: false, imageUrl: null, error: e.toString());
    }
  }

  Future<({bool isSuccess, String? error})> removeUpiQrImage() async {
    try {
      final response = await _apiClient.dio.delete(ApiConstants.shopUploadQr);
      if (response.statusCode == 200) {
        return (isSuccess: true, error: null);
      }
      return (isSuccess: false, error: 'Failed to remove QR image');
    } on DioException catch (e) {
      final data = e.response?.data;
      final msg = data is Map ? (data['error']?.toString() ?? data['detail']?.toString()) : null;
      return (isSuccess: false, error: msg ?? e.message ?? 'Failed to remove QR image');
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  Future<({bool isHealthy, int latencyMs, String message})> testServerConnection(String apiBaseUrl) async {
    final healthUrl = ApiConstants.healthUrlFor(apiBaseUrl);
    final stopwatch = Stopwatch()..start();
    try {
      final res = await Dio(
        BaseOptions(
          connectTimeout: const Duration(seconds: 6),
          receiveTimeout: const Duration(seconds: 6),
        ),
      ).get(healthUrl);
      stopwatch.stop();
      if (res.statusCode == 200) {
        final dbStatus = res.data is Map ? (res.data['database']?.toString() ?? 'Connected') : 'Connected';
        return (
          isHealthy: true,
          latencyMs: stopwatch.elapsedMilliseconds,
          message: 'Healthy • DB: $dbStatus (${stopwatch.elapsedMilliseconds} ms)',
        );
      }
      return (
        isHealthy: false,
        latencyMs: stopwatch.elapsedMilliseconds,
        message: 'Server returned HTTP ${res.statusCode}',
      );
    } on DioException catch (e) {
      stopwatch.stop();
      return (
        isHealthy: false,
        latencyMs: stopwatch.elapsedMilliseconds,
        message: e.message ?? 'Could not reach $healthUrl',
      );
    } catch (e) {
      stopwatch.stop();
      return (isHealthy: false, latencyMs: stopwatch.elapsedMilliseconds, message: e.toString());
    }
  }
}
