import 'package:dio/dio.dart';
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
  });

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
    try {
      final response = await _apiClient.dio.get(ApiConstants.shopProfile);
      return ShopProfileModel.fromJson(response.data as Map<String, dynamic>);
    } catch (_) {
      return null;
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
}

