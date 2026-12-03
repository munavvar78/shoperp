import 'package:dio/dio.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/network/api_client.dart';

class CustomerModel {
  final String id;
  final String name;
  final String phoneNumber;
  final String? email;
  final String? address;
  final String? gstin;
  final String? stateCode;
  final double creditLimit;
  final double currentBalance;
  final bool hasOverdue;

  CustomerModel({
    required this.id,
    required this.name,
    required this.phoneNumber,
    this.email,
    this.address,
    this.gstin,
    this.stateCode,
    required this.creditLimit,
    required this.currentBalance,
    required this.hasOverdue,
  });

  factory CustomerModel.fromJson(Map<String, dynamic> json) {
    final bal = (json['currentBalance'] as num?)?.toDouble() ?? 0.0;
    final lim = (json['creditLimit'] as num?)?.toDouble() ?? 0.0;
    return CustomerModel(
      id: json['id']?.toString() ?? '',
      name: json['name']?.toString() ?? '',
      phoneNumber: json['phoneNumber']?.toString() ?? '',
      email: json['email']?.toString(),
      address: json['address']?.toString(),
      gstin: json['gstin']?.toString(),
      stateCode: json['stateCode']?.toString(),
      creditLimit: lim,
      currentBalance: bal,
      hasOverdue: json['hasOverdue'] as bool? ?? (lim > 0 && bal > lim),
    );
  }
}

class CustomerListResult {
  final int totalCount;
  final double totalPendingUdhar;
  final int pendingCustomerCount;
  final List<CustomerModel> items;

  CustomerListResult({
    required this.totalCount,
    required this.totalPendingUdhar,
    required this.pendingCustomerCount,
    required this.items,
  });
}

class CustomerLedgerEntry {
  final String id;
  final double debitAmount;
  final double creditAmount;
  final double balanceAfterTransaction;
  final String description;
  final DateTime createdAtUtc;

  CustomerLedgerEntry({
    required this.id,
    required this.debitAmount,
    required this.creditAmount,
    required this.balanceAfterTransaction,
    required this.description,
    required this.createdAtUtc,
  });

  factory CustomerLedgerEntry.fromJson(Map<String, dynamic> json) {
    return CustomerLedgerEntry(
      id: json['id']?.toString() ?? '',
      debitAmount: (json['debitAmount'] as num?)?.toDouble() ?? 0.0,
      creditAmount: (json['creditAmount'] as num?)?.toDouble() ?? 0.0,
      balanceAfterTransaction: (json['balanceAfterTransaction'] as num?)?.toDouble() ?? 0.0,
      description: json['description']?.toString() ?? '',
      createdAtUtc: DateTime.tryParse(json['createdAtUtc']?.toString() ?? '') ?? DateTime.now(),
    );
  }
}

class CustomerRepository {
  final ApiClient _apiClient;

  CustomerRepository({ApiClient? apiClient})
      : _apiClient = apiClient ?? ApiClient.instance;

  Future<CustomerListResult> getCustomers({
    String? search,
    bool? hasOutstandingBalance,
  }) async {
    try {
      final params = <String, dynamic>{'page': 1, 'pageSize': 100};
      if (search != null && search.trim().isNotEmpty) {
        params['search'] = search.trim();
      }
      if (hasOutstandingBalance == true) {
        params['hasOutstandingBalance'] = true;
      }

      final response = await _apiClient.dio.get(
        ApiConstants.customers,
        queryParameters: params,
      );

      final data = response.data as Map<String, dynamic>;
      final rawItems = (data['items'] as List<dynamic>?) ?? [];
      return CustomerListResult(
        totalCount: (data['totalCount'] as num?)?.toInt() ?? rawItems.length,
        totalPendingUdhar: (data['totalPendingUdhar'] as num?)?.toDouble() ?? 0.0,
        pendingCustomerCount: (data['pendingCustomerCount'] as num?)?.toInt() ?? 0,
        items: rawItems.map((e) => CustomerModel.fromJson(e as Map<String, dynamic>)).toList(),
      );
    } catch (_) {
      return CustomerListResult(totalCount: 0, totalPendingUdhar: 0, pendingCustomerCount: 0, items: []);
    }
  }

  Future<({bool isSuccess, CustomerModel? customer, String? error})> createCustomer({
    required String name,
    required String phoneNumber,
    String? address,
    String? gstin,
    double creditLimit = 5000.0,
  }) async {
    try {
      final response = await _apiClient.dio.post(
        ApiConstants.customers,
        data: {
          'name': name.trim(),
          'phoneNumber': phoneNumber.trim(),
          'address': address?.trim(),
          'gstin': gstin?.trim(),
          'creditLimit': creditLimit,
        },
      );
      if (response.statusCode == 200 || response.statusCode == 201) {
        final created = CustomerModel.fromJson(response.data as Map<String, dynamic>);
        return (isSuccess: true, customer: created, error: null);
      }
      return (isSuccess: false, customer: null, error: 'Failed to create customer');
    } on DioException catch (e) {
      return (isSuccess: false, customer: null, error: _extractError(e, 'Failed to create customer'));
    } catch (e) {
      return (isSuccess: false, customer: null, error: e.toString());
    }
  }

  Future<({bool isSuccess, String? error})> updateCustomer({
    required String id,
    required String name,
    required String phoneNumber,
    String? address,
    String? gstin,
    required double creditLimit,
  }) async {
    try {
      final response = await _apiClient.dio.put(
        '${ApiConstants.customers}/$id',
        data: {
          'name': name.trim(),
          'phoneNumber': phoneNumber.trim(),
          'address': address?.trim(),
          'gstin': gstin?.trim(),
          'creditLimit': creditLimit,
        },
      );
      if (response.statusCode == 200) {
        return (isSuccess: true, error: null);
      }
      return (isSuccess: false, error: 'Failed to update customer');
    } on DioException catch (e) {
      return (isSuccess: false, error: _extractError(e, 'Failed to update customer'));
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }

  Future<({bool isSuccess, double remainingBalance, String? error})> recordPayment({
    required String customerId,
    required double amount,
    required int paymentMode, // 1=Cash, 2=UPI, 3=Card
    String? referenceNumber,
    String? notes,
  }) async {
    try {
      final response = await _apiClient.dio.post(
        '${ApiConstants.customers}/$customerId/payments',
        data: {
          'amount': amount,
          'paymentMode': paymentMode,
          'referenceNumber': referenceNumber?.trim(),
          'notes': notes?.trim(),
        },
      );
      if (response.statusCode == 200) {
        final rem = (response.data['remainingBalance'] as num?)?.toDouble() ?? 0.0;
        return (isSuccess: true, remainingBalance: rem, error: null);
      }
      return (isSuccess: false, remainingBalance: 0.0, error: 'Failed to record payment');
    } on DioException catch (e) {
      return (isSuccess: false, remainingBalance: 0.0, error: _extractError(e, 'Failed to record payment'));
    } catch (e) {
      return (isSuccess: false, remainingBalance: 0.0, error: e.toString());
    }
  }

  Future<List<CustomerLedgerEntry>> getLedger(String customerId) async {
    try {
      final response = await _apiClient.dio.get('${ApiConstants.customers}/$customerId/ledger');
      final items = (response.data['items'] as List<dynamic>?) ?? [];
      return items.map((e) => CustomerLedgerEntry.fromJson(e as Map<String, dynamic>)).toList();
    } catch (_) {
      return [];
    }
  }

  Future<({String? whatsAppUrl, String? reminderText, String? error})> getWhatsAppReminder(String customerId) async {
    try {
      final response = await _apiClient.dio.get('${ApiConstants.customers}/$customerId/whatsapp-reminder');
      return (
        whatsAppUrl: response.data['whatsAppUrl']?.toString(),
        reminderText: response.data['reminderText']?.toString(),
        error: null,
      );
    } on DioException catch (e) {
      return (whatsAppUrl: null, reminderText: null, error: _extractError(e, 'Failed to generate reminder'));
    } catch (e) {
      return (whatsAppUrl: null, reminderText: null, error: e.toString());
    }
  }

  String _extractError(DioException e, String fallback) {
    final data = e.response?.data;
    if (data is Map) {
      final msg = data['error']?.toString() ?? data['detail']?.toString();
      if (msg != null && msg.isNotEmpty) return msg;
    }
    return e.message ?? fallback;
  }
}

