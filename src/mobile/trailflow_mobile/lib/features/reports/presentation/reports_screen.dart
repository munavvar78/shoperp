import 'package:flutter/material.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';

class ReportsScreen extends StatelessWidget {
  const ReportsScreen({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.backgroundLight,
      appBar: AppBar(
        title: const Text('Reports & P&L Analytics'),
        actions: [
          IconButton(icon: const Icon(Icons.download), tooltip: 'Export PDF', onPressed: () {}),
        ],
      ),
      body: SingleChildScrollView(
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
                    const Text('Profit & Loss Summary (This Month)', style: TextStyle(fontWeight: FontWeight.bold, fontSize: 16)),
                    const SizedBox(height: 12),
                    _buildRow('Total Net Sales', 142500.0, Colors.black87),
                    _buildRow('Cost of Goods Sold (COGS)', 114000.0, Colors.grey),
                    const Divider(),
                    _buildRow('Gross Profit', 28500.0, AppColors.success, isBold: true),
                    _buildRow('Operating Expenses', 8200.0, AppColors.error),
                    const Divider(),
                    _buildRow('Estimated Net Profit', 20300.0, AppColors.primary, isBold: true, isLarge: true),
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
                    const Text('GST Summary (GSTR-1 Ready)', style: TextStyle(fontWeight: FontWeight.bold, fontSize: 16)),
                    const SizedBox(height: 12),
                    _buildRow('Taxable Turnover', 128000.0, Colors.black87),
                    _buildRow('CGST Output', 7250.0, Colors.grey),
                    _buildRow('SGST Output', 7250.0, Colors.grey),
                    _buildRow('IGST Output', 0.0, Colors.grey),
                    const Divider(),
                    _buildRow('Total GST Collected', 14500.0, AppColors.secondary, isBold: true),
                  ],
                ),
              ),
            ),
          ],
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

