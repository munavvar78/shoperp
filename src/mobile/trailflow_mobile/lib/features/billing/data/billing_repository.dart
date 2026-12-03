import 'dart:math';
import 'package:dio/dio.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/network/api_client.dart';

class CheckoutItem {
  final String productId;
  final String productName;
  final double quantity;
  final double unitPrice;
  final double discountAmount;
  final double taxRate;
  final String unitSymbol;

  CheckoutItem({
    required this.productId,
    required this.productName,
    required this.quantity,
    required this.unitPrice,
    this.discountAmount = 0.0,
    this.taxRate = 0.0,
    this.unitSymbol = 'pcs',
  });

  bool get isLooseUnit {
    final s = unitSymbol.trim().toLowerCase();
    return s == 'kg' || s == 'l';
  }

  CheckoutItem copyWith({
    double? quantity,
    double? unitPrice,
    double? discountAmount,
  }) {
    return CheckoutItem(
      productId: productId,
      productName: productName,
      quantity: quantity ?? this.quantity,
      unitPrice: unitPrice ?? this.unitPrice,
      discountAmount: discountAmount ?? this.discountAmount,
      taxRate: taxRate,
      unitSymbol: unitSymbol,
    );
  }

  double get gross => quantity * unitPrice;
  double get taxable => gross - discountAmount;
  double get taxAmount => taxable * (taxRate / 100);
  double get lineTotal => taxable + taxAmount;
}

class CheckoutResult {
  final bool isSuccess;
  final String? saleId;
  final String? invoiceNumber;
  final String? customerName;
  final String? customerPhone;
  final double totalAmount;
  final double paidAmount;
  final double balanceAmount;
  final String? receipt58mm;
  final String? receipt80mm;
  final String? whatsAppShareText;
  final String? whatsAppUrl;
  final String? error;

  CheckoutResult({
    required this.isSuccess,
    this.saleId,
    this.invoiceNumber,
    this.customerName,
    this.customerPhone,
    this.totalAmount = 0.0,
    this.paidAmount = 0.0,
    this.balanceAmount = 0.0,
    this.receipt58mm,
    this.receipt80mm,
    this.whatsAppShareText,
    this.whatsAppUrl,
    this.error,
  });
}

class SaleSummaryModel {
  final String id;
  final String invoiceNumber;
  final String? customerId;
  final String customerName;
  final String? customerPhone;
  final double totalAmount;
  final double paidAmount;
  final double balanceAmount;
  final String paymentStatus;
  final String status;
  final DateTime createdAtUtc;

  SaleSummaryModel({
    required this.id,
    required this.invoiceNumber,
    this.customerId,
    required this.customerName,
    this.customerPhone,
    required this.totalAmount,
    required this.paidAmount,
    required this.balanceAmount,
    required this.paymentStatus,
    required this.status,
    required this.createdAtUtc,
  });

  factory SaleSummaryModel.fromJson(Map<String, dynamic> json) {
    return SaleSummaryModel(
      id: json['id']?.toString() ?? '',
      invoiceNumber: json['invoiceNumber']?.toString() ?? '',
      customerId: json['customerId']?.toString(),
      customerName: json['customerName']?.toString() ?? 'Walk-in Customer',
      customerPhone: json['customerPhone']?.toString(),
      totalAmount: (json['totalAmount'] as num?)?.toDouble() ?? 0.0,
      paidAmount: (json['paidAmount'] as num?)?.toDouble() ?? 0.0,
      balanceAmount: (json['balanceAmount'] as num?)?.toDouble() ?? 0.0,
      paymentStatus: json['paymentStatus']?.toString() ?? 'Paid',
      status: json['status']?.toString() ?? 'Completed',
      createdAtUtc: DateTime.tryParse(json['createdAtUtc']?.toString() ?? '') ?? DateTime.now(),
    );
  }
}

class SaleDetailItemModel {
  final String productName;
  final double quantity;
  final double unitPrice;
  final double taxRatePercentage;
  final double totalAmount;

  SaleDetailItemModel({
    required this.productName,
    required this.quantity,
    required this.unitPrice,
    required this.taxRatePercentage,
    required this.totalAmount,
  });

  factory SaleDetailItemModel.fromJson(Map<String, dynamic> json) {
    return SaleDetailItemModel(
      productName: json['productName']?.toString() ?? '',
      quantity: (json['quantity'] as num?)?.toDouble() ?? 0.0,
      unitPrice: (json['unitPrice'] as num?)?.toDouble() ?? 0.0,
      taxRatePercentage: (json['taxRatePercentage'] as num?)?.toDouble() ?? 0.0,
      totalAmount: (json['totalAmount'] as num?)?.toDouble() ?? 0.0,
    );
  }
}

class SaleDetailModel {
  final String id;
  final String invoiceNumber;
  final String? customerId;
  final String customerName;
  final String? customerPhone;
  final double subTotal;
  final double discountAmount;
  final double totalGst;
  final double totalAmount;
  final double paidAmount;
  final double balanceAmount;
  final String paymentStatus;
  final String status;
  final DateTime createdAtUtc;
  final String? receipt58mm;
  final String? receipt80mm;
  final String? whatsAppShareText;
  final String? whatsAppUrl;
  final List<SaleDetailItemModel> items;

  SaleDetailModel({
    required this.id,
    required this.invoiceNumber,
    this.customerId,
    required this.customerName,
    this.customerPhone,
    required this.subTotal,
    required this.discountAmount,
    required this.totalGst,
    required this.totalAmount,
    required this.paidAmount,
    required this.balanceAmount,
    required this.paymentStatus,
    required this.status,
    required this.createdAtUtc,
    this.receipt58mm,
    this.receipt80mm,
    this.whatsAppShareText,
    this.whatsAppUrl,
    required this.items,
  });

  factory SaleDetailModel.fromJson(Map<String, dynamic> json) {
    final cgst = (json['cgstAmount'] as num?)?.toDouble() ?? 0.0;
    final sgst = (json['sgstAmount'] as num?)?.toDouble() ?? 0.0;
    final igst = (json['igstAmount'] as num?)?.toDouble() ?? 0.0;
    final rawItems = (json['items'] as List<dynamic>?) ?? [];

    return SaleDetailModel(
      id: json['id']?.toString() ?? '',
      invoiceNumber: json['invoiceNumber']?.toString() ?? '',
      customerId: json['customerId']?.toString(),
      customerName: json['customerName']?.toString() ?? 'Walk-in Customer',
      customerPhone: json['customerPhone']?.toString(),
      subTotal: (json['subTotal'] as num?)?.toDouble() ?? 0.0,
      discountAmount: (json['discountAmount'] as num?)?.toDouble() ?? 0.0,
      totalGst: cgst + sgst + igst,
      totalAmount: (json['totalAmount'] as num?)?.toDouble() ?? 0.0,
      paidAmount: (json['paidAmount'] as num?)?.toDouble() ?? 0.0,
      balanceAmount: (json['balanceAmount'] as num?)?.toDouble() ?? 0.0,
      paymentStatus: json['paymentStatus']?.toString() ?? 'Paid',
      status: json['status']?.toString() ?? 'Completed',
      createdAtUtc: DateTime.tryParse(json['createdAtUtc']?.toString() ?? '') ?? DateTime.now(),
      receipt58mm: json['receipt58mm']?.toString(),
      receipt80mm: json['receipt80mm']?.toString(),
      whatsAppShareText: json['whatsAppShareText']?.toString(),
      whatsAppUrl: json['whatsAppUrl']?.toString(),
      items: rawItems.map((e) => SaleDetailItemModel.fromJson(e as Map<String, dynamic>)).toList(),
    );
  }
}

class BillingRepository {
  final ApiClient _apiClient;

  BillingRepository({ApiClient? apiClient})
      : _apiClient = apiClient ?? ApiClient.instance;

  Future<CheckoutResult> checkout({
    required List<CheckoutItem> items,
    required String paymentMode, // CASH, UPI, PARTIAL, CREDIT
    required double totalAmount,
    double? paidAmountOverride,
    String? customerId,
    String? idempotencyKey,
    double billDiscount = 0.0,
    String? referenceTransactionNumber,
    String? notes,
  }) async {
    try {
      final effectiveIdempotencyKey = (idempotencyKey != null && idempotencyKey.trim().isNotEmpty)
          ? idempotencyKey.trim()
          : 'POS-${DateTime.now().millisecondsSinceEpoch}-${Random().nextInt(99999)}';

      final normalizedMode = paymentMode.toUpperCase();
      final isCreditSale = normalizedMode == 'CREDIT' || normalizedMode == 'UDHAR';

      int modeInt = 1; // Cash
      if (normalizedMode == 'UPI') {
        modeInt = 2;
      } else if (normalizedMode == 'CARD') {
        modeInt = 3;
      } else if (isCreditSale) {
        modeInt = 4;
      }

      final itemsPayload = items.map((i) => {
        'productId': i.productId,
        'quantity': i.quantity,
        'unitPrice': i.unitPrice,
        'discountAmount': i.discountAmount,
      }).toList();

      final double amountToPayNow = isCreditSale
          ? 0.0
          : (paidAmountOverride != null ? paidAmountOverride.clamp(0.0, totalAmount) : totalAmount);

      final refText = (referenceTransactionNumber != null && referenceTransactionNumber.trim().isNotEmpty)
          ? referenceTransactionNumber.trim()
          : '$normalizedMode-PAY';

      final paymentsPayload = amountToPayNow <= 0
          ? <Map<String, dynamic>>[]
          : [
              {
                'paymentMode': modeInt,
                'amount': amountToPayNow,
                'referenceTransactionNumber': refText,
              }
            ];

      final response = await _apiClient.dio.post(
        ApiConstants.checkout,
        data: {
          'idempotencyKey': effectiveIdempotencyKey,
          if (customerId != null && customerId.isNotEmpty) 'customerId': customerId,
          'invoiceType': 1, // GstInvoice
          'items': itemsPayload,
          'billDiscount': billDiscount,
          'payments': paymentsPayload,
          'notes': notes ?? 'Mobile POS Sale',
        },
      );

      final data = response.data;
      return CheckoutResult(
        isSuccess: true,
        saleId: data['id']?.toString(),
        invoiceNumber: data['invoiceNumber']?.toString(),
        customerName: data['customerName']?.toString(),
        customerPhone: data['customerPhone']?.toString(),
        totalAmount: (data['totalAmount'] as num?)?.toDouble() ?? totalAmount,
        paidAmount: (data['paidAmount'] as num?)?.toDouble() ?? amountToPayNow,
        balanceAmount: (data['balanceAmount'] as num?)?.toDouble() ?? 0.0,
        receipt58mm: data['receipt58mm']?.toString(),
        receipt80mm: data['receipt80mm']?.toString(),
        whatsAppShareText: data['whatsAppShareText']?.toString(),
        whatsAppUrl: data['whatsAppUrl']?.toString(),
      );
    } on DioException catch (e) {
      final data = e.response?.data;
      final errorMsg = (data is Map ? (data['error'] ?? data['detail']) : null)?.toString() ??
          e.message ??
          'Checkout failed';
      return CheckoutResult(isSuccess: false, error: errorMsg);
    } catch (e) {
      return CheckoutResult(isSuccess: false, error: e.toString());
    }
  }

  Future<List<SaleSummaryModel>> getSales({String? search, String? customerId}) async {
    try {
      final params = <String, dynamic>{'page': 1, 'pageSize': 50};
      if (search != null && search.trim().isNotEmpty) params['search'] = search.trim();
      if (customerId != null && customerId.isNotEmpty) params['customerId'] = customerId;

      final response = await _apiClient.dio.get(ApiConstants.sales, queryParameters: params);
      final items = (response.data['items'] as List<dynamic>?) ?? [];
      return items.map((e) => SaleSummaryModel.fromJson(e as Map<String, dynamic>)).toList();
    } catch (_) {
      return [];
    }
  }

  Future<SaleDetailModel?> getSaleDetail(String saleId) async {
    try {
      final response = await _apiClient.dio.get('${ApiConstants.sales}/$saleId');
      return SaleDetailModel.fromJson(response.data as Map<String, dynamic>);
    } catch (_) {
      return null;
    }
  }

  Future<({String? whatsAppUrl, String? shareText, String? error})> getShareBill(
    String saleId, {
    String? recipientPhone,
  }) async {
    try {
      final response = await _apiClient.dio.get(
        '${ApiConstants.sales}/$saleId/share',
        queryParameters: (recipientPhone != null && recipientPhone.trim().isNotEmpty)
            ? {'phone': recipientPhone.trim()}
            : null,
      );
      return (
        whatsAppUrl: response.data['whatsAppUrl']?.toString(),
        shareText: response.data['shareText']?.toString(),
        error: null,
      );
    } on DioException catch (e) {
      final data = e.response?.data;
      final msg = data is Map ? (data['error'] ?? data['detail'])?.toString() : null;
      return (whatsAppUrl: null, shareText: null, error: msg ?? e.message ?? 'Could not prepare bill share');
    } catch (e) {
      return (whatsAppUrl: null, shareText: null, error: e.toString());
    }
  }

  Future<({bool isSuccess, String? error})> cancelSale(String saleId, {String? reason}) async {
    try {
      final response = await _apiClient.dio.post(
        '${ApiConstants.sales}/$saleId/cancel',
        data: {'reason': reason ?? 'Cancelled by shopkeeper'},
      );
      if (response.statusCode == 200) {
        return (isSuccess: true, error: null);
      }
      return (isSuccess: false, error: 'Failed to cancel invoice');
    } on DioException catch (e) {
      final data = e.response?.data;
      final msg = data is Map ? (data['error'] ?? data['detail'])?.toString() : null;
      return (isSuccess: false, error: msg ?? e.message ?? 'Failed to cancel invoice');
    } catch (e) {
      return (isSuccess: false, error: e.toString());
    }
  }
}
