import '../../../core/constants/api_constants.dart';
import '../../../core/network/api_client.dart';

class DashboardSummary {
  final double totalSales;
  final int billCount;
  final double grossProfit;
  final double cashInHand;
  final double upiOnline;
  final double totalCreditDue;
  final int lowStockCount;

  DashboardSummary({
    required this.totalSales,
    required this.billCount,
    required this.grossProfit,
    required this.cashInHand,
    required this.upiOnline,
    required this.totalCreditDue,
    required this.lowStockCount,
  });

  factory DashboardSummary.fromJson(Map<String, dynamic> json) {
    return DashboardSummary(
      totalSales: (json['totalSales'] as num?)?.toDouble() ?? 0.0,
      billCount: (json['billCount'] as num?)?.toInt() ?? 0,
      grossProfit: (json['grossProfit'] as num?)?.toDouble() ?? 0.0,
      cashInHand: (json['cashInHand'] as num?)?.toDouble() ?? 0.0,
      upiOnline: (json['upiOnline'] as num?)?.toDouble() ?? 0.0,
      totalCreditDue: (json['totalCreditDue'] as num?)?.toDouble() ?? 0.0,
      lowStockCount: (json['lowStockCount'] as num?)?.toInt() ?? 0,
    );
  }

  factory DashboardSummary.empty() {
    return DashboardSummary(
      totalSales: 0.0,
      billCount: 0,
      grossProfit: 0.0,
      cashInHand: 0.0,
      upiOnline: 0.0,
      totalCreditDue: 0.0,
      lowStockCount: 0,
    );
  }
}

class DashboardRepository {
  final ApiClient _apiClient;

  DashboardRepository({ApiClient? apiClient})
      : _apiClient = apiClient ?? ApiClient.instance;

  Future<DashboardSummary> getDashboardSummary({String? period}) async {
    try {
      final response = await _apiClient.dio.get(
        ApiConstants.dashboardSummary,
        queryParameters: period != null ? {'period': period} : null,
      );

      return DashboardSummary.fromJson(response.data as Map<String, dynamic>);
    } catch (_) {
      return DashboardSummary.empty();
    }
  }
}

