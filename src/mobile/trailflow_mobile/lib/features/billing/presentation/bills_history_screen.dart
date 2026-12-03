import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:intl/intl.dart';
import 'package:url_launcher/url_launcher.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';
import '../../customers/presentation/udhar_settlement_sheet.dart';
import '../data/billing_repository.dart';

class BillsHistoryScreen extends StatefulWidget {
  const BillsHistoryScreen({super.key});

  @override
  State<BillsHistoryScreen> createState() => _BillsHistoryScreenState();
}

class _BillsHistoryScreenState extends State<BillsHistoryScreen> {
  final _billingRepo = BillingRepository();
  final _searchCtrl = TextEditingController();
  Timer? _debounce;

  List<SaleSummaryModel> _sales = [];
  bool _isLoading = true;
  String _filter = 'all'; // 'all', 'udhar', 'paid'

  @override
  void initState() {
    super.initState();
    _loadSales();
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _searchCtrl.dispose();
    super.dispose();
  }

  Future<void> _loadSales() async {
    setState(() => _isLoading = true);
    final items = await _billingRepo.getSales(
      search: _searchCtrl.text.trim().isNotEmpty ? _searchCtrl.text.trim() : null,
    );
    if (!mounted) return;
    setState(() {
      _sales = switch (_filter) {
        'udhar' => items.where((s) => s.balanceAmount > 0 && s.status != 'Cancelled').toList(),
        'paid' => items.where((s) => s.balanceAmount <= 0 && s.status != 'Cancelled').toList(),
        _ => items,
      };
      _isLoading = false;
    });
  }

  Future<void> _openBillDetail(SaleSummaryModel summary) async {
    final detail = await _billingRepo.getSaleDetail(summary.id);
    if (!mounted || detail == null) return;

    final phoneCtrl = TextEditingController(text: detail.customerPhone ?? '');

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20))),
      builder: (ctx) => Padding(
        padding: EdgeInsets.only(
          left: 16,
          right: 16,
          top: 16,
          bottom: MediaQuery.of(ctx).viewInsets.bottom + 18,
        ),
        child: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(detail.invoiceNumber, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                      Text(
                        '${detail.customerName}${detail.customerPhone != null ? " • ${detail.customerPhone}" : ""}',
                        style: const TextStyle(color: AppColors.primary, fontWeight: FontWeight.w600, fontSize: 13),
                      ),
                    ],
                  ),
                  IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                ],
              ),
              const Divider(),
              ...detail.items.map(
                (i) => Padding(
                  padding: const EdgeInsets.symmetric(vertical: 3),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      Expanded(
                        child: Text(
                          '${i.productName} × ${i.quantity == i.quantity.roundToDouble() ? i.quantity.toInt().toString() : i.quantity.toStringAsFixed(3).replaceAll(RegExp(r'0+$'), '').replaceAll(RegExp(r'\.$'), '')}',
                        ),
                      ),
                      Text(CurrencyFormatter.format(i.totalAmount), style: const TextStyle(fontWeight: FontWeight.w600)),
                    ],
                  ),
                ),
              ),
              const Divider(),
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const Text('Grand Total', style: TextStyle(fontWeight: FontWeight.bold)),
                  Text(CurrencyFormatter.format(detail.totalAmount), style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 16)),
                ],
              ),
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const Text('Paid'),
                  Text(CurrencyFormatter.format(detail.paidAmount), style: const TextStyle(color: AppColors.success, fontWeight: FontWeight.bold)),
                ],
              ),
              if (detail.balanceAmount > 0)
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    const Text('Pending Udhar', style: TextStyle(color: AppColors.error, fontWeight: FontWeight.bold)),
                    Text(CurrencyFormatter.format(detail.balanceAmount), style: const TextStyle(color: AppColors.error, fontWeight: FontWeight.bold)),
                  ],
                ),
              if (detail.balanceAmount > 0 && detail.customerId != null && detail.status != 'Cancelled') ...[
                const SizedBox(height: 12),
                SizedBox(
                  height: 44,
                  child: ElevatedButton.icon(
                    icon: const Icon(Icons.payments_outlined, size: 18),
                    label: Text(
                      'Settle Pending Udhar (${CurrencyFormatter.format(detail.balanceAmount)})',
                      style: const TextStyle(fontWeight: FontWeight.bold),
                    ),
                    style: ElevatedButton.styleFrom(
                      backgroundColor: AppColors.success,
                      foregroundColor: Colors.white,
                      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                    ),
                    onPressed: () async {
                      Navigator.pop(ctx);
                      final settled = await showUdharSettlementSheet(
                        context: context,
                        customerId: detail.customerId!,
                        customerName: detail.customerName,
                        customerPhone: detail.customerPhone ?? '',
                        pendingUdhar: detail.balanceAmount,
                        targetSaleId: detail.id,
                        targetInvoiceNumber: detail.invoiceNumber,
                        targetBillBalance: detail.balanceAmount,
                      );
                      if (settled && mounted) {
                        _loadSales();
                      }
                    },
                  ),
                ),
              ],
              const SizedBox(height: 14),

              // Send Bill to Particular Recipient Section
              TextField(
                controller: phoneCtrl,
                keyboardType: TextInputType.phone,
                decoration: const InputDecoration(
                  labelText: 'Recipient WhatsApp Mobile Number',
                  hintText: 'Enter 10-digit mobile number to send bill',
                  prefixIcon: Icon(Icons.phone),
                  border: OutlineInputBorder(),
                ),
              ),
              const SizedBox(height: 10),
              Row(
                children: [
                  Expanded(
                    child: ElevatedButton.icon(
                      icon: const Icon(Icons.send, size: 16),
                      label: const Text('Send on WhatsApp'),
                      style: ElevatedButton.styleFrom(
                        backgroundColor: const Color(0xFF25D366),
                        foregroundColor: Colors.white,
                        padding: const EdgeInsets.symmetric(vertical: 12),
                      ),
                      onPressed: () async {
                        final targetPhone = phoneCtrl.text.trim();
                        if (targetPhone.length < 10) {
                          ScaffoldMessenger.of(context).showSnackBar(
                            const SnackBar(content: Text('Enter a valid 10-digit recipient mobile number'), backgroundColor: AppColors.error),
                          );
                          return;
                        }
                        final shareRes = await _billingRepo.getShareBill(detail.id, recipientPhone: targetPhone);
                        if (shareRes.whatsAppUrl != null) {
                          await launchUrl(Uri.parse(shareRes.whatsAppUrl!), mode: LaunchMode.externalApplication);
                        } else if (mounted) {
                          ScaffoldMessenger.of(context).showSnackBar(
                            SnackBar(content: Text(shareRes.error ?? 'Could not open WhatsApp'), backgroundColor: AppColors.error),
                          );
                        }
                      },
                    ),
                  ),
                  const SizedBox(width: 8),
                  OutlinedButton.icon(
                    icon: const Icon(Icons.copy, size: 16),
                    label: const Text('Copy Bill'),
                    style: OutlinedButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 14)),
                    onPressed: () async {
                      final text = detail.whatsAppShareText ?? detail.receipt58mm ?? '';
                      await Clipboard.setData(ClipboardData(text: text));
                      if (mounted) {
                        ScaffoldMessenger.of(context).showSnackBar(
                          const SnackBar(content: Text('Bill text copied to clipboard!'), backgroundColor: AppColors.success),
                        );
                      }
                    },
                  ),
                ],
              ),
              if (detail.status != 'Cancelled') ...[
                const SizedBox(height: 8),
                TextButton.icon(
                  icon: const Icon(Icons.cancel_outlined, color: AppColors.error, size: 18),
                  label: const Text('Cancel Invoice & Restore Stock', style: TextStyle(color: AppColors.error)),
                  onPressed: () async {
                    Navigator.pop(ctx);
                    final res = await _billingRepo.cancelSale(detail.id);
                    if (!mounted) return;
                    ScaffoldMessenger.of(context).showSnackBar(
                      SnackBar(
                        content: Text(res.isSuccess ? 'Invoice cancelled and stock restored!' : (res.error ?? 'Failed')),
                        backgroundColor: res.isSuccess ? AppColors.success : AppColors.error,
                      ),
                    );
                    if (res.isSuccess) _loadSales();
                  },
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    return Scaffold(
      appBar: AppBar(
        title: const Text('Bills & Invoices History'),
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _loadSales),
        ],
      ),
      body: Column(
        children: [
          Container(
            color: cs.surface,
            padding: const EdgeInsets.all(12),
            child: Column(
              children: [
                TextField(
                  controller: _searchCtrl,
                  onChanged: (_) {
                    _debounce?.cancel();
                    _debounce = Timer(const Duration(milliseconds: 280), _loadSales);
                  },
                  decoration: InputDecoration(
                    hintText: 'Search by invoice # or customer name...',
                    prefixIcon: const Icon(Icons.search),
                    filled: true,
                    fillColor: cs.surfaceContainerHighest,
                    contentPadding: const EdgeInsets.symmetric(vertical: 10),
                    border: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: BorderSide.none),
                  ),
                ),
                const SizedBox(height: 8),
                Row(
                  children: [
                    _chip('All Bills', 'all'),
                    const SizedBox(width: 8),
                    _chip('Udhar Pending', 'udhar'),
                    const SizedBox(width: 8),
                    _chip('Fully Paid', 'paid'),
                  ],
                ),
              ],
            ),
          ),
          Expanded(
            child: _isLoading
                ? const Center(child: CircularProgressIndicator())
                : _sales.isEmpty
                    ? const Center(child: Text('No invoices found', style: TextStyle(color: Colors.grey)))
                    : RefreshIndicator(
                        onRefresh: _loadSales,
                        child: ListView.separated(
                          padding: const EdgeInsets.all(12),
                          itemCount: _sales.length,
                          separatorBuilder: (_, __) => const SizedBox(height: 8),
                          itemBuilder: (_, idx) {
                            final s = _sales[idx];
                            final isCancelled = s.status == 'Cancelled';
                            final hasUdhar = s.balanceAmount > 0 && !isCancelled;

                            return Card(
                              shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
                              child: ListTile(
                                onTap: () => _openBillDetail(s),
                                leading: CircleAvatar(
                                  backgroundColor: isCancelled
                                      ? Colors.grey.shade200
                                      : (hasUdhar ? Colors.orange.shade50 : Colors.green.shade50),
                                  child: Icon(
                                    Icons.receipt_long,
                                    color: isCancelled
                                        ? Colors.grey
                                        : (hasUdhar ? AppColors.secondary : AppColors.success),
                                  ),
                                ),
                                title: Text(
                                  '${s.invoiceNumber} • ${s.customerName}',
                                  style: TextStyle(
                                    fontWeight: FontWeight.bold,
                                    fontSize: 14,
                                    decoration: isCancelled ? TextDecoration.lineThrough : null,
                                  ),
                                ),
                                subtitle: Text(
                                  '${DateFormat('dd MMM, hh:mm a').format(s.createdAtUtc.toLocal())}${s.customerPhone != null ? " • ${s.customerPhone}" : ""}',
                                  style: const TextStyle(fontSize: 12),
                                ),
                                trailing: Column(
                                  mainAxisAlignment: MainAxisAlignment.center,
                                  crossAxisAlignment: CrossAxisAlignment.end,
                                  children: [
                                    Text(CurrencyFormatter.format(s.totalAmount), style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
                                    Text(
                                      isCancelled
                                          ? 'Cancelled'
                                          : (hasUdhar ? 'Udhar: ${CurrencyFormatter.format(s.balanceAmount)}' : 'Paid'),
                                      style: TextStyle(
                                        fontSize: 11,
                                        fontWeight: FontWeight.bold,
                                        color: isCancelled
                                            ? Colors.grey
                                            : (hasUdhar ? AppColors.error : AppColors.success),
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            );
                          },
                        ),
                      ),
          ),
        ],
      ),
    );
  }

  Widget _chip(String label, String key) {
    final selected = _filter == key;
    final cs = Theme.of(context).colorScheme;
    return ChoiceChip(
      label: Text(label),
      selected: selected,
      selectedColor: AppColors.primary,
      labelStyle: TextStyle(color: selected ? Colors.white : cs.onSurface, fontSize: 12, fontWeight: FontWeight.w600),
      onSelected: (v) {
        if (v) {
          setState(() => _filter = key);
          _loadSales();
        }
      },
    );
  }
}

