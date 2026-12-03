import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:intl/intl.dart';
import 'package:url_launcher/url_launcher.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';
import '../../billing/data/billing_repository.dart';
import '../data/customer_repository.dart';

class CustomersScreen extends StatefulWidget {
  const CustomersScreen({super.key});

  @override
  State<CustomersScreen> createState() => _CustomersScreenState();
}

class _CustomersScreenState extends State<CustomersScreen> {
  final _customerRepo = CustomerRepository();
  final _billingRepo = BillingRepository();
  final _searchCtrl = TextEditingController();
  Timer? _debounce;

  List<CustomerModel> _customers = [];
  double _totalPendingUdhar = 0.0;
  int _pendingCustomerCount = 0;
  bool _onlyUdharPending = false;
  bool _isLoading = true;

  @override
  void initState() {
    super.initState();
    _loadCustomers();
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _searchCtrl.dispose();
    super.dispose();
  }

  Future<void> _loadCustomers() async {
    setState(() => _isLoading = true);
    final res = await _customerRepo.getCustomers(
      search: _searchCtrl.text.trim().isNotEmpty ? _searchCtrl.text.trim() : null,
      hasOutstandingBalance: _onlyUdharPending ? true : null,
    );
    if (!mounted) return;
    setState(() {
      _customers = res.items;
      _totalPendingUdhar = res.totalPendingUdhar;
      _pendingCustomerCount = res.pendingCustomerCount;
      _isLoading = false;
    });
  }

  void _onSearchChanged(String _) {
    setState(() {});
    _debounce?.cancel();
    _debounce = Timer(const Duration(milliseconds: 280), _loadCustomers);
  }

  Future<void> _sendWhatsAppReminder(CustomerModel customer) async {
    final res = await _customerRepo.getWhatsAppReminder(customer.id);
    if (!mounted) return;

    if (res.whatsAppUrl != null) {
      final uri = Uri.parse(res.whatsAppUrl!);
      final launched = await launchUrl(uri, mode: LaunchMode.externalApplication);
      if (!launched && mounted && res.reminderText != null) {
        await Clipboard.setData(ClipboardData(text: res.reminderText!));
        if (mounted) {
          ScaffoldMessenger.of(context).showSnackBar(
            const SnackBar(content: Text('Reminder copied to clipboard! Paste in WhatsApp.')),
          );
        }
      }
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(res.error ?? 'Could not open WhatsApp reminder'), backgroundColor: AppColors.error),
      );
    }
  }

  void _showAddOrEditCustomerSheet({CustomerModel? existing}) {
    final isEdit = existing != null;
    final nameCtrl = TextEditingController(text: existing?.name ?? '');
    final phoneCtrl = TextEditingController(text: existing?.phoneNumber ?? '');
    final addressCtrl = TextEditingController(text: existing?.address ?? '');
    final gstinCtrl = TextEditingController(text: existing?.gstin ?? '');
    final limitCtrl = TextEditingController(
      text: existing != null ? existing.creditLimit.toStringAsFixed(0) : '5000',
    );
    bool isSaving = false;

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.white,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20))),
      builder: (ctx) => StatefulBuilder(
        builder: (modalCtx, setModalState) => Padding(
          padding: EdgeInsets.only(
            left: 20,
            right: 20,
            top: 18,
            bottom: MediaQuery.of(modalCtx).viewInsets.bottom + 20,
          ),
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    Text(
                      isEdit ? 'Edit Customer Khata' : 'Add New Customer (Khata)',
                      style: const TextStyle(fontSize: 18, fontWeight: FontWeight.bold),
                    ),
                    IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                  ],
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: nameCtrl,
                  decoration: const InputDecoration(
                    labelText: 'Customer Name *',
                    hintText: 'e.g., Rameshbhai Patel',
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: phoneCtrl,
                  keyboardType: TextInputType.phone,
                  decoration: const InputDecoration(
                    labelText: 'Mobile Number (WhatsApp) *',
                    hintText: '10-digit mobile number',
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: limitCtrl,
                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                  decoration: const InputDecoration(
                    labelText: 'Max Udhar Credit Limit (₹)',
                    hintText: '0 for unlimited',
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: addressCtrl,
                  decoration: const InputDecoration(
                    labelText: 'Address (optional)',
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: gstinCtrl,
                  decoration: const InputDecoration(
                    labelText: 'Customer GSTIN (optional, for B2B)',
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 18),
                SizedBox(
                  height: 48,
                  child: ElevatedButton(
                    onPressed: isSaving
                        ? null
                        : () async {
                            final name = nameCtrl.text.trim();
                            final phone = phoneCtrl.text.trim();
                            final limit = double.tryParse(limitCtrl.text.trim()) ?? 0.0;
                            if (name.isEmpty || phone.length < 10) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                const SnackBar(
                                  content: Text('Please enter customer name and valid 10-digit mobile number.'),
                                  backgroundColor: AppColors.error,
                                ),
                              );
                              return;
                            }
                            setModalState(() => isSaving = true);
                            final ok = isEdit
                                ? (await _customerRepo.updateCustomer(
                                    id: existing.id,
                                    name: name,
                                    phoneNumber: phone,
                                    address: addressCtrl.text,
                                    gstin: gstinCtrl.text,
                                    creditLimit: limit < 0 ? 0 : limit,
                                  ))
                                : await () async {
                                    final r = await _customerRepo.createCustomer(
                                      name: name,
                                      phoneNumber: phone,
                                      address: addressCtrl.text,
                                      gstin: gstinCtrl.text,
                                      creditLimit: limit < 0 ? 0 : limit,
                                    );
                                    return (isSuccess: r.isSuccess, error: r.error);
                                  }();

                            if (ctx.mounted) Navigator.pop(ctx);
                            if (!mounted) return;
                            if (ok.isSuccess) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                SnackBar(
                                  content: Text(isEdit ? 'Customer updated!' : 'Customer "$name" added!'),
                                  backgroundColor: AppColors.success,
                                ),
                              );
                              _loadCustomers();
                            } else {
                              ScaffoldMessenger.of(context).showSnackBar(
                                SnackBar(content: Text(ok.error ?? 'Failed'), backgroundColor: AppColors.error),
                              );
                            }
                          },
                    style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary, foregroundColor: Colors.white),
                    child: isSaving
                        ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2))
                        : Text(isEdit ? 'Save Changes' : 'Add Customer', style: const TextStyle(fontWeight: FontWeight.bold)),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  void _showReceivePaymentDialog(CustomerModel customer) {
    final amountCtrl = TextEditingController(text: customer.currentBalance.toStringAsFixed(0));
    final notesCtrl = TextEditingController();
    int paymentMode = 1; // 1=Cash, 2=UPI

    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (dialogCtx, setDialogState) {
          final amt = double.tryParse(amountCtrl.text.trim()) ?? 0.0;
          final invalid = amt <= 0 || amt > customer.currentBalance;
          final remaining = (customer.currentBalance - amt).clamp(0.0, double.infinity);

          return AlertDialog(
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
            title: Text('Receive Udhar: ${customer.name}', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.bold)),
            content: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Text(
                    'Pending Udhar: ${CurrencyFormatter.format(customer.currentBalance)}',
                    style: const TextStyle(color: AppColors.error, fontWeight: FontWeight.bold, fontSize: 14),
                  ),
                  const SizedBox(height: 10),
                  Wrap(
                    spacing: 6,
                    children: [
                      ActionChip(
                        label: const Text('Full Udhar'),
                        onPressed: () => setDialogState(() => amountCtrl.text = customer.currentBalance.toStringAsFixed(2)),
                      ),
                      if (customer.currentBalance >= 100)
                        ActionChip(
                          label: const Text('₹100'),
                          onPressed: () => setDialogState(() => amountCtrl.text = '100'),
                        ),
                      if (customer.currentBalance >= 500)
                        ActionChip(
                          label: const Text('₹500'),
                          onPressed: () => setDialogState(() => amountCtrl.text = '500'),
                        ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  TextField(
                    controller: amountCtrl,
                    keyboardType: const TextInputType.numberWithOptions(decimal: true),
                    onChanged: (_) => setDialogState(() {}),
                    decoration: const InputDecoration(
                      labelText: 'Amount Received (₹)',
                      border: OutlineInputBorder(),
                    ),
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Expanded(
                        child: ChoiceChip(
                          label: const Center(child: Text('CASH')),
                          selected: paymentMode == 1,
                          selectedColor: AppColors.primary,
                          labelStyle: TextStyle(color: paymentMode == 1 ? Colors.white : Colors.black),
                          onSelected: (_) => setDialogState(() => paymentMode = 1),
                        ),
                      ),
                      const SizedBox(width: 8),
                      Expanded(
                        child: ChoiceChip(
                          label: const Center(child: Text('UPI')),
                          selected: paymentMode == 2,
                          selectedColor: AppColors.primary,
                          labelStyle: TextStyle(color: paymentMode == 2 ? Colors.white : Colors.black),
                          onSelected: (_) => setDialogState(() => paymentMode = 2),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  TextField(
                    controller: notesCtrl,
                    decoration: const InputDecoration(
                      labelText: 'Notes / UPI Ref (optional)',
                      border: OutlineInputBorder(),
                    ),
                  ),
                  const SizedBox(height: 10),
                  Container(
                    padding: const EdgeInsets.all(10),
                    decoration: BoxDecoration(
                      color: invalid ? Colors.red.shade50 : Colors.green.shade50,
                      borderRadius: BorderRadius.circular(8),
                    ),
                    child: Text(
                      invalid
                          ? 'Enter an amount between ₹1 and ${CurrencyFormatter.format(customer.currentBalance)}'
                          : 'Balance after payment: ${CurrencyFormatter.format(remaining)}',
                      style: TextStyle(
                        fontSize: 12,
                        fontWeight: FontWeight.bold,
                        color: invalid ? AppColors.error : AppColors.success,
                      ),
                    ),
                  ),
                ],
              ),
            ),
            actions: [
              TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
              ElevatedButton(
                onPressed: invalid
                    ? null
                    : () async {
                        Navigator.pop(ctx);
                        final res = await _customerRepo.recordPayment(
                          customerId: customer.id,
                          amount: amt,
                          paymentMode: paymentMode,
                          notes: notesCtrl.text,
                        );
                        if (!mounted) return;
                        if (res.isSuccess) {
                          ScaffoldMessenger.of(context).showSnackBar(
                            SnackBar(
                              content: Text('Payment recorded! Remaining Udhar: ${CurrencyFormatter.format(res.remainingBalance)}'),
                              backgroundColor: AppColors.success,
                            ),
                          );
                          _loadCustomers();
                        } else {
                          ScaffoldMessenger.of(context).showSnackBar(
                            SnackBar(content: Text(res.error ?? 'Payment failed'), backgroundColor: AppColors.error),
                          );
                        }
                      },
                style: ElevatedButton.styleFrom(backgroundColor: AppColors.success, foregroundColor: Colors.white),
                child: const Text('Record Payment'),
              ),
            ],
          );
        },
      ),
    );
  }

  Future<void> _showCustomerKhataSheet(CustomerModel customer) async {
    final ledgerFuture = _customerRepo.getLedger(customer.id);
    final billsFuture = _billingRepo.getSales(customerId: customer.id);

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.white,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20))),
      builder: (ctx) => DefaultTabController(
        length: 2,
        child: SizedBox(
          height: MediaQuery.of(ctx).size.height * 0.78,
          child: Column(
            children: [
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 14, 10, 6),
                child: Row(
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(customer.name, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                          Text(
                            '${customer.phoneNumber} • Pending Udhar: ${CurrencyFormatter.format(customer.currentBalance)}',
                            style: TextStyle(
                              fontSize: 13,
                              color: customer.currentBalance > 0 ? AppColors.error : AppColors.success,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                        ],
                      ),
                    ),
                    IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                  ],
                ),
              ),
              const TabBar(
                labelColor: AppColors.primary,
                tabs: [
                  Tab(text: 'Udhar Ledger'),
                  Tab(text: 'Customer Bills'),
                ],
              ),
              Expanded(
                child: TabBarView(
                  children: [
                    FutureBuilder<List<CustomerLedgerEntry>>(
                      future: ledgerFuture,
                      builder: (_, snap) {
                        if (snap.connectionState == ConnectionState.waiting) {
                          return const Center(child: CircularProgressIndicator());
                        }
                        final items = snap.data ?? [];
                        if (items.isEmpty) {
                          return const Center(child: Text('No Udhar ledger transactions yet.', style: TextStyle(color: Colors.grey)));
                        }
                        return ListView.separated(
                          padding: const EdgeInsets.all(12),
                          itemCount: items.length,
                          separatorBuilder: (_, __) => const Divider(height: 1),
                          itemBuilder: (_, idx) {
                            final e = items[idx];
                            final isDebit = e.debitAmount > 0;
                            return ListTile(
                              dense: true,
                              leading: CircleAvatar(
                                backgroundColor: isDebit ? Colors.red.shade50 : Colors.green.shade50,
                                child: Icon(
                                  isDebit ? Icons.arrow_upward : Icons.arrow_downward,
                                  color: isDebit ? AppColors.error : AppColors.success,
                                  size: 18,
                                ),
                              ),
                              title: Text(e.description, style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600)),
                              subtitle: Text(
                                '${DateFormat('dd MMM yyyy, hh:mm a').format(e.createdAtUtc.toLocal())} • Bal: ${CurrencyFormatter.format(e.balanceAfterTransaction)}',
                                style: const TextStyle(fontSize: 11),
                              ),
                              trailing: Text(
                                isDebit
                                    ? '+${CurrencyFormatter.format(e.debitAmount)}'
                                    : '-${CurrencyFormatter.format(e.creditAmount)}',
                                style: TextStyle(
                                  fontWeight: FontWeight.bold,
                                  color: isDebit ? AppColors.error : AppColors.success,
                                ),
                              ),
                            );
                          },
                        );
                      },
                    ),
                    FutureBuilder<List<SaleSummaryModel>>(
                      future: billsFuture,
                      builder: (_, snap) {
                        if (snap.connectionState == ConnectionState.waiting) {
                          return const Center(child: CircularProgressIndicator());
                        }
                        final bills = snap.data ?? [];
                        if (bills.isEmpty) {
                          return const Center(child: Text('No bills for this customer yet.', style: TextStyle(color: Colors.grey)));
                        }
                        return ListView.separated(
                          padding: const EdgeInsets.all(12),
                          itemCount: bills.length,
                          separatorBuilder: (_, __) => const SizedBox(height: 8),
                          itemBuilder: (_, idx) {
                            final b = bills[idx];
                            return Card(
                              child: ListTile(
                                title: Text(b.invoiceNumber, style: const TextStyle(fontWeight: FontWeight.bold)),
                                subtitle: Text(
                                  '${DateFormat('dd MMM yyyy, hh:mm a').format(b.createdAtUtc.toLocal())} • Paid: ${CurrencyFormatter.format(b.paidAmount)}',
                                  style: const TextStyle(fontSize: 12),
                                ),
                                trailing: Column(
                                  mainAxisAlignment: MainAxisAlignment.center,
                                  crossAxisAlignment: CrossAxisAlignment.end,
                                  children: [
                                    Text(CurrencyFormatter.format(b.totalAmount), style: const TextStyle(fontWeight: FontWeight.bold)),
                                    if (b.balanceAmount > 0)
                                      Text(
                                        'Udhar: ${CurrencyFormatter.format(b.balanceAmount)}',
                                        style: const TextStyle(fontSize: 11, color: AppColors.error, fontWeight: FontWeight.bold),
                                      ),
                                  ],
                                ),
                              ),
                            );
                          },
                        );
                      },
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.backgroundLight,
      appBar: AppBar(
        title: const Text('Khata & Udhar Ledger'),
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _loadCustomers),
        ],
      ),
      body: Column(
        children: [
          // Pending Udhar Hero Summary Banner
          Container(
            width: double.infinity,
            margin: const EdgeInsets.fromLTRB(12, 12, 12, 8),
            padding: const EdgeInsets.all(16),
            decoration: BoxDecoration(
              gradient: const LinearGradient(colors: [AppColors.secondary, Color(0xFFD84315)]),
              borderRadius: BorderRadius.circular(14),
            ),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text('TOTAL PENDING UDHAR', style: TextStyle(color: Colors.white70, fontSize: 11, fontWeight: FontWeight.bold)),
                    const SizedBox(height: 4),
                    Text(
                      CurrencyFormatter.format(_totalPendingUdhar),
                      style: const TextStyle(color: Colors.white, fontSize: 26, fontWeight: FontWeight.bold),
                    ),
                  ],
                ),
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                  decoration: BoxDecoration(
                    color: Colors.white.withValues(alpha: 0.2),
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: Column(
                    children: [
                      Text('$_pendingCustomerCount', style: const TextStyle(color: Colors.white, fontSize: 18, fontWeight: FontWeight.bold)),
                      const Text('Pending', style: TextStyle(color: Colors.white70, fontSize: 11)),
                    ],
                  ),
                ),
              ],
            ),
          ),

          // Search + Udhar Filter
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
            child: Row(
              children: [
                Expanded(
                  child: TextField(
                    controller: _searchCtrl,
                    onChanged: _onSearchChanged,
                    decoration: InputDecoration(
                      hintText: 'Search customer name or mobile...',
                      prefixIcon: const Icon(Icons.search),
                      filled: true,
                      fillColor: Colors.white,
                      contentPadding: const EdgeInsets.symmetric(vertical: 8),
                      border: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: BorderSide.none),
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                FilterChip(
                  label: const Text('Udhar Only'),
                  selected: _onlyUdharPending,
                  selectedColor: AppColors.secondary.withValues(alpha: 0.2),
                  onSelected: (v) {
                    setState(() => _onlyUdharPending = v);
                    _loadCustomers();
                  },
                ),
              ],
            ),
          ),

          Expanded(
            child: _isLoading
                ? const Center(child: CircularProgressIndicator())
                : _customers.isEmpty
                    ? Center(
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            const Icon(Icons.people_outline, size: 60, color: Colors.grey),
                            const SizedBox(height: 10),
                            const Text('No customers found', style: TextStyle(color: Colors.grey, fontSize: 15)),
                            const SizedBox(height: 10),
                            ElevatedButton.icon(
                              icon: const Icon(Icons.person_add),
                              label: const Text('Add First Customer'),
                              onPressed: () => _showAddOrEditCustomerSheet(),
                            ),
                          ],
                        ),
                      )
                    : RefreshIndicator(
                        onRefresh: _loadCustomers,
                        child: ListView.separated(
                          padding: const EdgeInsets.fromLTRB(12, 8, 12, 84),
                          itemCount: _customers.length,
                          separatorBuilder: (_, __) => const SizedBox(height: 8),
                          itemBuilder: (_, idx) {
                            final c = _customers[idx];
                            final hasUdhar = c.currentBalance > 0;
                            return Card(
                              shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
                              child: Padding(
                                padding: const EdgeInsets.all(12),
                                child: Column(
                                  children: [
                                    Row(
                                      children: [
                                        CircleAvatar(
                                          backgroundColor: hasUdhar ? Colors.orange.shade50 : Colors.green.shade50,
                                          child: Text(
                                            c.name.isNotEmpty ? c.name[0].toUpperCase() : 'C',
                                            style: TextStyle(
                                              fontWeight: FontWeight.bold,
                                              color: hasUdhar ? AppColors.secondary : AppColors.success,
                                            ),
                                          ),
                                        ),
                                        const SizedBox(width: 12),
                                        Expanded(
                                          child: Column(
                                            crossAxisAlignment: CrossAxisAlignment.start,
                                            children: [
                                              Text(c.name, style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
                                              Text(c.phoneNumber, style: const TextStyle(fontSize: 12, color: Colors.grey)),
                                              if (c.creditLimit > 0)
                                                Text(
                                                  'Limit: ${CurrencyFormatter.format(c.creditLimit)}',
                                                  style: TextStyle(
                                                    fontSize: 11,
                                                    color: c.hasOverdue ? AppColors.error : Colors.grey,
                                                  ),
                                                ),
                                            ],
                                          ),
                                        ),
                                        Column(
                                          crossAxisAlignment: CrossAxisAlignment.end,
                                          children: [
                                            Text(
                                              CurrencyFormatter.format(c.currentBalance),
                                              style: TextStyle(
                                                fontSize: 16,
                                                fontWeight: FontWeight.bold,
                                                color: hasUdhar ? AppColors.error : AppColors.success,
                                              ),
                                            ),
                                            Text(
                                              hasUdhar ? 'Udhar Pending' : 'Settled',
                                              style: TextStyle(
                                                fontSize: 11,
                                                fontWeight: FontWeight.w600,
                                                color: hasUdhar ? AppColors.error : AppColors.success,
                                              ),
                                            ),
                                          ],
                                        ),
                                      ],
                                    ),
                                    const Divider(height: 16),
                                    Row(
                                      children: [
                                        if (hasUdhar) ...[
                                          ElevatedButton.icon(
                                            icon: const Icon(Icons.payments_outlined, size: 15),
                                            label: const Text('Receive'),
                                            style: ElevatedButton.styleFrom(
                                              backgroundColor: AppColors.success,
                                              foregroundColor: Colors.white,
                                              padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                                              textStyle: const TextStyle(fontSize: 12, fontWeight: FontWeight.bold),
                                            ),
                                            onPressed: () => _showReceivePaymentDialog(c),
                                          ),
                                          const SizedBox(width: 6),
                                          OutlinedButton.icon(
                                            icon: const Icon(Icons.chat, size: 15, color: Colors.green),
                                            label: const Text('Remind', style: TextStyle(color: Colors.green)),
                                            style: OutlinedButton.styleFrom(
                                              side: const BorderSide(color: Colors.green),
                                              padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                                              textStyle: const TextStyle(fontSize: 12, fontWeight: FontWeight.bold),
                                            ),
                                            onPressed: () => _sendWhatsAppReminder(c),
                                          ),
                                        ],
                                        const Spacer(),
                                        TextButton.icon(
                                          icon: const Icon(Icons.receipt_long, size: 15),
                                          label: const Text('Khata & Bills'),
                                          onPressed: () => _showCustomerKhataSheet(c),
                                        ),
                                        IconButton(
                                          icon: const Icon(Icons.edit_outlined, size: 18, color: Colors.grey),
                                          onPressed: () => _showAddOrEditCustomerSheet(existing: c),
                                        ),
                                      ],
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
      floatingActionButton: FloatingActionButton.extended(
        onPressed: () => _showAddOrEditCustomerSheet(),
        backgroundColor: AppColors.primary,
        icon: const Icon(Icons.person_add, color: Colors.white),
        label: const Text('Add Customer', style: TextStyle(color: Colors.white, fontWeight: FontWeight.bold)),
      ),
    );
  }
}

