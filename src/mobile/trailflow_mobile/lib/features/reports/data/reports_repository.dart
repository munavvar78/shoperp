import '../../../core/constants/api_constants.dart';
import '../../../core/network/api_client.dart';

class PnLSummary {
  final double netRevenue;
  final double cogs;
  final double grossProfit;
  final double operatingExpenses;
  final double netProfit;
  final int totalInvoices;

  PnLSummary({
    required this.netRevenue,
    required this.cogs,
    required this.grossProfit,
    required this.operatingExpenses,
    required this.netProfit,
    required this.totalInvoices,
  });

  factory PnLSummary.fromJson(Map<String, dynamic> json) {
    return PnLSummary(
      netRevenue: (json['netRevenue'] as num?)?.toDouble() ?? 0.0,
      cogs: (json['costOfGoodsSold'] as num?)?.toDouble() ?? 0.0,
      grossProfit: (json['grossProfit'] as num?)?.toDouble() ?? 0.0,
      operatingExpenses: (json['totalOperatingExpenses'] as num?)?.toDouble() ?? 0.0,
      netProfit: (json['estimatedNetProfit'] as num?)?.toDouble() ?? 0.0,
      totalInvoices: (json['totalInvoices'] as num?)?.toInt() ?? 0,
    );
  }

  factory PnLSummary.empty() => PnLSummary(
        netRevenue: 0,
        cogs: 0,
        grossProfit: 0,
        operatingExpenses: 0,
        netProfit: 0,
        totalInvoices: 0,
      );
}

class GstSummaryData {
  final double taxableTurnover;
  final double totalCgst;
  final double totalSgst;
  final double totalIgst;
  final double totalGstCollected;
  final int totalInvoices;

  GstSummaryData({
    required this.taxableTurnover,
    required this.totalCgst,
    required this.totalSgst,
    required this.totalIgst,
    required this.totalGstCollected,
    required this.totalInvoices,
  });

  factory GstSummaryData.fromJson(Map<String, dynamic> json) {
    return GstSummaryData(
      taxableTurnover: (json['taxableTurnover'] as num?)?.toDouble() ?? 0.0,
      totalCgst: (json['totalCgst'] as num?)?.toDouble() ?? 0.0,
      totalSgst: (json['totalSgst'] as num?)?.toDouble() ?? 0.0,
      totalIgst: (json['totalIgst'] as num?)?.toDouble() ?? 0.0,
      totalGstCollected: (json['totalGstCollected'] as num?)?.toDouble() ?? 0.0,
      totalInvoices: (json['totalInvoices'] as num?)?.toInt() ?? 0,
    );
  }

  factory GstSummaryData.empty() => GstSummaryData(
        taxableTurnover: 0,
        totalCgst: 0,
        totalSgst: 0,
        totalIgst: 0,
        totalGstCollected: 0,
        totalInvoices: 0,
      );
}

class ReportsRepository {
  final ApiClient _apiClient;

  ReportsRepository({ApiClient? apiClient})
      : _apiClient = apiClient ?? ApiClient.instance;

  Future<PnLSummary> getPnLReport() async {
    try {
      final response = await _apiClient.dio.get(ApiConstants.profitAndLoss);
      return PnLSummary.fromJson(response.data as Map<String, dynamic>);
    } catch (_) {
      return PnLSummary.empty();
    }
  }

  Future<GstSummaryData> getGstSummary() async {
    try {
      final response = await _apiClient.dio.get(ApiConstants.gstSummary);
      return GstSummaryData.fromJson(response.data as Map<String, dynamic>);
    } catch (_) {
      return GstSummaryData.empty();
    }
  }
}

