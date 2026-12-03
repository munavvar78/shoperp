import 'package:flutter/material.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';
import '../data/reports_repository.dart';

class ReportsScreen extends StatefulWidget {
  const ReportsScreen({super.key});

  @override
  State<ReportsScreen> createState() => _ReportsScreenState();
}

class _ReportsScreenState extends State<ReportsScreen> {
  final _reportsRepo = ReportsRepository();

  PnLSummary _pnl = PnLSummary.empty();
  GstSummaryData _gst = GstSummaryData.empty();
  bool _isLoading = true;

  @override
  void initState() {
    super.initState();
    _loadReports();
  }

  Future<void> _loadReports() async {
    setState(() => _isLoading = true);
    final pnl = await _reportsRepo.getPnLReport();
    final gst = await _reportsRepo.getGstSummary();

    if (mounted) {
      setState(() {
        _pnl = pnl;
        _gst = gst;
        _isLoading = false;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.backgroundLight,
      appBar: AppBar(
        title: const Text('Reports & P&L Analytics'),
        actions: [
          IconButton(
            icon: const Icon(Icons.refresh),
            tooltip: 'Refresh Reports',
            onPressed: _loadReports,
          ),
        ],
      ),
      body: _isLoading
          ? const Center(child: CircularProgressIndicator())
          : RefreshIndicator(
              onRefresh: _loadReports,
              child: SingleChildScrollView(
                physics: const AlwaysScrollableScrollPhysics(),
                padding: const EdgeInsets.all(16.0),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    // P&L Overview Card
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.all(16.0),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              mainAxisAlignment: MainAxisAlignment.spaceBetween,
                              children: [
                                const Text('Profit & Loss Summary', style: TextStyle(fontWeight: FontWeight.bold, fontSize: 16)),
                                Container(
                                  padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                                  decoration: BoxDecoration(color: Colors.blue.shade50, borderRadius: BorderRadius.circular(4)),
                                  child: Text('${_pnl.totalInvoices} Invoices', style: const TextStyle(fontSize: 12, fontWeight: FontWeight.bold, color: Colors.blue)),
                                ),
                              ],
                            ),
                            const SizedBox(height: 12),
                            _buildRow('Gross Revenue / Sales', _pnl.netRevenue, Colors.black87),
                            _buildRow('Cost of Goods Sold (COGS)', _pnl.cogs, Colors.grey),
                            const Divider(),
                            _buildRow('Gross Profit', _pnl.grossProfit, AppColors.success, isBold: true),
                            _buildRow('Operating Expenses', _pnl.operatingExpenses, AppColors.error),
                            const Divider(),
                            _buildRow('Estimated Net Profit', _pnl.netProfit, AppColors.primary, isBold: true, isLarge: true),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(height: 16),

                    // GST Summary Card
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.all(16.0),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text('GST Outward Tax (GSTR-1 Ready)', style: TextStyle(fontWeight: FontWeight.bold, fontSize: 16)),
                            const SizedBox(height: 12),
                            _buildRow('Taxable Turnover', _gst.taxableTurnover, Colors.black87),
                            _buildRow('CGST Output', _gst.totalCgst, Colors.grey),
                            _buildRow('SGST Output', _gst.totalSgst, Colors.grey),
                            _buildRow('IGST Output', _gst.totalIgst, Colors.grey),
                            const Divider(),
                            _buildRow('Total GST Collected', _gst.totalGstCollected, AppColors.secondary, isBold: true),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(height: 16),

                    // Compliance Info Card
                    Card(
                      color: Colors.grey.shade50,
                      child: const Padding(
                        padding: EdgeInsets.all(14.0),
                        child: Row(
                          children: [
                            Icon(Icons.verified, color: AppColors.success, size: 24),
                            SizedBox(width: 10),
                            Expanded(
                              child: Text(
                                'All records comply with Indian GST rules and are synchronized live with your ShopERP database.',
                                style: TextStyle(fontSize: 12, color: Colors.black87),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ),
    );
  }

  Widget _buildRow(String title, double amount, Color color, {bool isBold = false, bool isLarge = false}) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4.0),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Text(
            title,
            style: TextStyle(
              fontSize: isLarge ? 16 : 14,
              fontWeight: isBold ? FontWeight.bold : FontWeight.normal,
            ),
          ),
          Text(
            CurrencyFormatter.format(amount),
            style: TextStyle(
              fontSize: isLarge ? 18 : 14,
              fontWeight: isBold ? FontWeight.bold : FontWeight.w600,
              color: color,
            ),
          ),
        ],
      ),
    );
  }
}
