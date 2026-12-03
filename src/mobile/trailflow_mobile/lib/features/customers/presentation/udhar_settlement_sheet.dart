import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:url_launcher/url_launcher.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';
import '../../../shared/widgets/upi_qr_widget.dart';
import '../../billing/data/billing_repository.dart';
import '../../settings/data/shop_repository.dart';
import '../data/customer_repository.dart';

/// Shared Udhar Settlement Sheet used by Khata screen, Customer Bills tab,
/// and Bills & Invoices History. Supports Cash / UPI (with live QR) / Card,
/// targeted bill settlement or automatic oldest-first FIFO reconciliation,
/// and displays a WhatsApp Settlement Receipt on completion.
Future<bool> showUdharSettlementSheet({
  required BuildContext context,
  required String customerId,
  required String customerName,
  required String customerPhone,
  required double pendingUdhar,
  String? targetSaleId,
  String? targetInvoiceNumber,
  double? targetBillBalance,
  ShopProfileModel? shopProfile,
}) async {
  final customerRepo = CustomerRepository();
  final billingRepo = BillingRepository();
  final shopRepo = ShopRepository();

  // Load shop profile (for UPI QR) and customer's pending unpaid bills in parallel
  final loadedResults = await Future.wait([
    shopProfile != null ? Future.value(shopProfile) : shopRepo.getShopProfile(),
    billingRepo.getSales(customerId: customerId),
  ]);

  if (!context.mounted) return false;

  final profile = loadedResults[0] as ShopProfileModel?;
  final allSales = loadedResults[1] as List<SaleSummaryModel>;
  final pendingBills = allSales
      .where((s) => s.balanceAmount > 0 && s.status != 'Cancelled')
      .toList();

  final double initialAmt = (targetBillBalance != null && targetBillBalance > 0)
      ? targetBillBalance.clamp(0.0, pendingUdhar)
      : pendingUdhar;

  final amountCtrl = TextEditingController(
    text: initialAmt == initialAmt.roundToDouble()
        ? initialAmt.toStringAsFixed(0)
        : initialAmt.toStringAsFixed(2),
  );
  final refCtrl = TextEditingController();
  final notesCtrl = TextEditingController();

  int paymentMode = 1; // 1=Cash, 2=UPI, 3=Card
  String? selectedSaleId = targetSaleId;
  bool isSubmitting = false;

  final settled = await showModalBottomSheet<UdharSettlementResult>(
    context: context,
    isScrollControlled: true,
    shape: const RoundedRectangleBorder(
      borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
    ),
    builder: (ctx) => StatefulBuilder(
      builder: (modalCtx, setModalState) {
        final cs = Theme.of(modalCtx).colorScheme;
        final isDark = Theme.of(modalCtx).brightness == Brightness.dark;
        final enteredAmt = double.tryParse(amountCtrl.text.trim()) ?? 0.0;
        final isInvalid = enteredAmt <= 0 || enteredAmt > pendingUdhar + 0.001;
        final remainingAfter = (pendingUdhar - enteredAmt).clamp(0.0, double.infinity);

        return Padding(
          padding: EdgeInsets.only(
            left: 18,
            right: 18,
            top: 16,
            bottom: MediaQuery.of(modalCtx).viewInsets.bottom + 20,
          ),
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Row(
                  children: [
                    CircleAvatar(
                      backgroundColor: AppColors.success.withValues(alpha: isDark ? 0.22 : 0.14),
                      child: const Icon(Icons.payments_outlined, color: AppColors.success),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            'Settle Udhar: $customerName',
                            style: TextStyle(fontSize: 17, fontWeight: FontWeight.bold, color: cs.onSurface),
                            overflow: TextOverflow.ellipsis,
                          ),
                          Text(
                            'Total Pending Udhar: ${CurrencyFormatter.format(pendingUdhar)}',
                            style: TextStyle(
                              fontSize: 13,
                              color: cs.error,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                        ],
                      ),
                    ),
                    IconButton(
                      icon: const Icon(Icons.close),
                      onPressed: () => Navigator.pop(ctx),
                    ),
                  ],
                ),
                const SizedBox(height: 12),

                // Optional specific bill selector
                if (pendingBills.isNotEmpty) ...[
                  DropdownButtonFormField<String?>(
                    value: pendingBills.any((b) => b.id == selectedSaleId) ? selectedSaleId : null,
                    decoration: const InputDecoration(
                      labelText: 'Apply Settlement To',
                      prefixIcon: Icon(Icons.receipt_long, size: 18),
                      border: OutlineInputBorder(),
                      isDense: true,
                    ),
                    items: [
                      const DropdownMenuItem<String?>(
                        value: null,
                        child: Text('Auto-settle oldest unpaid bills (FIFO)'),
                      ),
                      ...pendingBills.map(
                        (b) => DropdownMenuItem<String?>(
                          value: b.id,
                          child: Text(
                            '${b.invoiceNumber} — Due ${CurrencyFormatter.format(b.balanceAmount)}',
                            overflow: TextOverflow.ellipsis,
                          ),
                        ),
                      ),
                    ],
                    onChanged: (val) {
                      setModalState(() {
                        selectedSaleId = val;
                        if (val != null) {
                          final bill = pendingBills.firstWhere((b) => b.id == val);
                          amountCtrl.text = bill.balanceAmount == bill.balanceAmount.roundToDouble()
                              ? bill.balanceAmount.toStringAsFixed(0)
                              : bill.balanceAmount.toStringAsFixed(2);
                        }
                      });
                    },
                  ),
                  const SizedBox(height: 10),
                ] else if (targetInvoiceNumber != null) ...[
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                    decoration: BoxDecoration(
                      color: Colors.blue.shade50,
                      borderRadius: BorderRadius.circular(8),
                    ),
                    child: Text(
                      'Settling Invoice: $targetInvoiceNumber',
                      style: const TextStyle(fontWeight: FontWeight.w600, color: AppColors.primary),
                    ),
                  ),
                  const SizedBox(height: 10),
                ],

                // Quick Amount Chips
                Wrap(
                  spacing: 6,
                  runSpacing: 6,
                  children: [
                    ActionChip(
                      label: Text('Full (${CurrencyFormatter.format(pendingUdhar)})'),
                      onPressed: () => setModalState(() {
                        amountCtrl.text = pendingUdhar == pendingUdhar.roundToDouble()
                            ? pendingUdhar.toStringAsFixed(0)
                            : pendingUdhar.toStringAsFixed(2);
                      }),
                    ),
                    if (pendingUdhar >= 20)
                      ActionChip(
                        label: const Text('50%'),
                        onPressed: () => setModalState(() {
                          final half = (pendingUdhar / 2).roundToDouble();
                          amountCtrl.text = half.toStringAsFixed(0);
                        }),
                      ),
                    if (pendingUdhar >= 100)
                      ActionChip(
                        label: const Text('₹100'),
                        onPressed: () => setModalState(() => amountCtrl.text = '100'),
                      ),
                    if (pendingUdhar >= 500)
                      ActionChip(
                        label: const Text('₹500'),
                        onPressed: () => setModalState(() => amountCtrl.text = '500'),
                      ),
                    if (pendingUdhar >= 1000)
                      ActionChip(
                        label: const Text('₹1,000'),
                        onPressed: () => setModalState(() => amountCtrl.text = '1000'),
                      ),
                  ],
                ),
                const SizedBox(height: 10),

                TextField(
                  controller: amountCtrl,
                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                  onChanged: (_) => setModalState(() {}),
                  decoration: const InputDecoration(
                    labelText: 'Settlement Amount Received (₹) *',
                    prefixIcon: Icon(Icons.currency_rupee),
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 12),

                // Payment Mode Selector: CASH, UPI (QR), CARD
                Text(
                  'Payment Mode',
                  style: TextStyle(fontSize: 12, fontWeight: FontWeight.bold, color: cs.onSurfaceVariant),
                ),
                const SizedBox(height: 6),
                Row(
                  children: [
                    Expanded(
                      child: ChoiceChip(
                        label: const Row(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            Icon(Icons.money, size: 15),
                            SizedBox(width: 4),
                            Text('CASH'),
                          ],
                        ),
                        selected: paymentMode == 1,
                        selectedColor: AppColors.primary,
                        labelStyle: TextStyle(
                          color: paymentMode == 1 ? Colors.white : cs.onSurface,
                          fontWeight: FontWeight.bold,
                        ),
                        onSelected: (_) => setModalState(() => paymentMode = 1),
                      ),
                    ),
                    const SizedBox(width: 6),
                    Expanded(
                      child: ChoiceChip(
                        label: const Row(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            Icon(Icons.qr_code, size: 15),
                            SizedBox(width: 4),
                            Text('UPI QR'),
                          ],
                        ),
                        selected: paymentMode == 2,
                        selectedColor: AppColors.primary,
                        labelStyle: TextStyle(
                          color: paymentMode == 2 ? Colors.white : cs.onSurface,
                          fontWeight: FontWeight.bold,
                        ),
                        onSelected: (_) => setModalState(() => paymentMode = 2),
                      ),
                    ),
                    const SizedBox(width: 6),
                    Expanded(
                      child: ChoiceChip(
                        label: const Row(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            Icon(Icons.credit_card, size: 15),
                            SizedBox(width: 4),
                            Text('CARD'),
                          ],
                        ),
                        selected: paymentMode == 3,
                        selectedColor: AppColors.primary,
                        labelStyle: TextStyle(
                          color: paymentMode == 3 ? Colors.white : cs.onSurface,
                          fontWeight: FontWeight.bold,
                        ),
                        onSelected: (_) => setModalState(() => paymentMode = 3),
                      ),
                    ),
                  ],
                ),

                // Live Dynamic / Uploaded UPI QR when UPI mode is selected
                if (paymentMode == 2) ...[
                  const SizedBox(height: 12),
                  UpiQrCard(
                    upiId: profile?.upiId,
                    payeeName: profile?.effectivePayeeName ?? 'TrailFlow Store',
                    uploadedQrUrl: profile?.upiQrImageUrl,
                    preferredQrMode: profile?.preferredQrMode ?? 'Dynamic',
                    amount: enteredAmt > 0 ? enteredAmt : pendingUdhar,
                    note: 'Udhar $customerName',
                    qrSize: 175,
                    onConfigureTap: () {
                      Navigator.pop(ctx);
                      context.go('/settings');
                    },
                  ),
                ],

                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: TextField(
                        controller: refCtrl,
                        decoration: InputDecoration(
                          labelText: paymentMode == 2 ? 'UPI UTR / Ref #' : 'Ref # (optional)',
                          border: const OutlineInputBorder(),
                          isDense: true,
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: TextField(
                        controller: notesCtrl,
                        decoration: const InputDecoration(
                          labelText: 'Notes (optional)',
                          border: OutlineInputBorder(),
                          isDense: true,
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),

                // Live Balance Calculation Banner
                Container(
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: (isInvalid ? cs.error : AppColors.success).withValues(alpha: isDark ? 0.18 : 0.1),
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: Row(
                    children: [
                      Icon(
                        isInvalid ? Icons.error_outline : Icons.check_circle_outline,
                        color: isInvalid ? cs.error : AppColors.success,
                        size: 18,
                      ),
                      const SizedBox(width: 8),
                      Expanded(
                        child: Text(
                          isInvalid
                              ? 'Enter amount between ₹1 and ${CurrencyFormatter.format(pendingUdhar)}'
                              : remainingAfter <= 0.001
                                  ? 'Full Udhar will be settled! New Balance: ₹0'
                                  : 'Remaining Udhar after payment: ${CurrencyFormatter.format(remainingAfter)}',
                          style: TextStyle(
                            fontSize: 12,
                            fontWeight: FontWeight.bold,
                            color: isInvalid ? cs.error : AppColors.success,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 14),

                SizedBox(
                  height: 48,
                  child: ElevatedButton.icon(
                    onPressed: (isInvalid || isSubmitting)
                        ? null
                        : () async {
                            setModalState(() => isSubmitting = true);
                            final res = await customerRepo.recordPayment(
                              customerId: customerId,
                              amount: enteredAmt,
                              paymentMode: paymentMode,
                              referenceNumber: refCtrl.text,
                              notes: notesCtrl.text,
                              saleId: selectedSaleId,
                            );
                            if (!modalCtx.mounted) return;
                            if (res.isSuccess) {
                              Navigator.pop(ctx, res);
                            } else {
                              setModalState(() => isSubmitting = false);
                              ScaffoldMessenger.of(context).showSnackBar(
                                SnackBar(
                                  content: Text(res.error ?? 'Settlement failed'),
                                  backgroundColor: AppColors.error,
                                ),
                              );
                            }
                          },
                    icon: isSubmitting
                        ? const SizedBox(
                            width: 18,
                            height: 18,
                            child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                          )
                        : const Icon(Icons.check_circle, size: 18),
                    label: Text(
                      isSubmitting
                          ? 'Settling Udhar...'
                          : 'Confirm Settlement (${CurrencyFormatter.format(enteredAmt > 0 ? enteredAmt : 0)})',
                      style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15),
                    ),
                    style: ElevatedButton.styleFrom(
                      backgroundColor: AppColors.success,
                      foregroundColor: Colors.white,
                      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
                    ),
                  ),
                ),
              ],
            ),
          ),
        );
      },
    ),
  );

  if (settled == null || !settled.isSuccess || !context.mounted) {
    return false;
  }

  // Show Post-Settlement Receipt Dialog with WhatsApp Share
  await showDialog<void>(
    context: context,
    builder: (dialogCtx) => AlertDialog(
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18)),
      title: const Row(
        children: [
          Icon(Icons.verified, color: AppColors.success, size: 28),
          SizedBox(width: 8),
          Expanded(
            child: Text(
              'Udhar Payment Settled!',
              style: TextStyle(fontSize: 17, fontWeight: FontWeight.bold),
            ),
          ),
        ],
      ),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(customerName, style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
            Text(customerPhone, style: const TextStyle(fontSize: 12, color: Colors.grey)),
            const Divider(height: 18),
            _receiptRow('Amount Received', CurrencyFormatter.format(settled.paymentReceived), AppColors.success),
            _receiptRow('Payment Mode', settled.paymentMode ?? 'Cash', Theme.of(dialogCtx).colorScheme.onSurface),
            if (settled.referenceNumber != null && settled.referenceNumber!.isNotEmpty)
              _receiptRow('Ref / UTR', settled.referenceNumber!, Theme.of(dialogCtx).colorScheme.onSurface),
            _receiptRow('Previous Udhar', CurrencyFormatter.format(settled.previousBalance), Theme.of(dialogCtx).colorScheme.onSurfaceVariant),
            _receiptRow(
              'Remaining Udhar',
              settled.remainingBalance <= 0
                  ? '₹0 (FULLY SETTLED)'
                  : CurrencyFormatter.format(settled.remainingBalance),
              settled.remainingBalance <= 0 ? AppColors.success : AppColors.error,
            ),
            if (settled.settledInvoices.isNotEmpty) ...[
              const SizedBox(height: 10),
              const Text(
                'Reconciled Bills:',
                style: TextStyle(fontSize: 12, fontWeight: FontWeight.bold, color: Colors.grey),
              ),
              const SizedBox(height: 6),
              Wrap(
                spacing: 6,
                runSpacing: 6,
                children: settled.settledInvoices
                    .map(
                      (inv) => Chip(
                        visualDensity: VisualDensity.compact,
                        backgroundColor: inv.remainingBillBalance <= 0
                            ? Colors.green.shade50
                            : Colors.orange.shade50,
                        label: Text(
                          '${inv.invoiceNumber}: ${CurrencyFormatter.format(inv.appliedAmount)} (${inv.paymentStatus})',
                          style: TextStyle(
                            fontSize: 11,
                            fontWeight: FontWeight.w600,
                            color: inv.remainingBillBalance <= 0 ? AppColors.success : AppColors.secondary,
                          ),
                        ),
                      ),
                    )
                    .toList(),
              ),
            ],
            const SizedBox(height: 14),
            Row(
              children: [
                if (settled.whatsAppUrl != null)
                  Expanded(
                    child: ElevatedButton.icon(
                      icon: const Icon(Icons.send, size: 15),
                      label: const Text('WhatsApp Receipt'),
                      style: ElevatedButton.styleFrom(
                        backgroundColor: const Color(0xFF25D366),
                        foregroundColor: Colors.white,
                      ),
                      onPressed: () async {
                        await launchUrl(
                          Uri.parse(settled.whatsAppUrl!),
                          mode: LaunchMode.externalApplication,
                        );
                      },
                    ),
                  ),
                if (settled.whatsAppUrl != null) const SizedBox(width: 8),
                OutlinedButton.icon(
                  icon: const Icon(Icons.copy, size: 15),
                  label: const Text('Copy'),
                  onPressed: () async {
                    if (settled.receiptText != null) {
                      await Clipboard.setData(ClipboardData(text: settled.receiptText!));
                      if (context.mounted) {
                        ScaffoldMessenger.of(context).showSnackBar(
                          const SnackBar(
                            content: Text('Settlement receipt copied!'),
                            backgroundColor: AppColors.success,
                          ),
                        );
                      }
                    }
                  },
                ),
              ],
            ),
          ],
        ),
      ),
      actions: [
        ElevatedButton(
          onPressed: () => Navigator.pop(dialogCtx),
          style: ElevatedButton.styleFrom(
            backgroundColor: AppColors.primary,
            foregroundColor: Colors.white,
          ),
          child: const Text('Done'),
        ),
      ],
    ),
  );

  return true;
}

Widget _receiptRow(String label, String value, Color valueColor) {
  return Padding(
    padding: const EdgeInsets.symmetric(vertical: 3),
    child: Row(
      mainAxisAlignment: MainAxisAlignment.spaceBetween,
      children: [
        Text(label, style: const TextStyle(fontSize: 13, color: Colors.grey)),
        Text(
          value,
          style: TextStyle(fontSize: 13, fontWeight: FontWeight.bold, color: valueColor),
        ),
      ],
    ),
  );
}

