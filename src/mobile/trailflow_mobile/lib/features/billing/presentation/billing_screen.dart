import 'package:flutter/material.dart';
import '../../../core/localization/app_localizations.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';

class CartItemModel {
  final String id;
  final String name;
  final String barcode;
  final double unitPrice;
  final double taxRate;
  double quantity;
  double discount;

  CartItemModel({
    required this.id,
    required this.name,
    required this.barcode,
    required this.unitPrice,
    required this.taxRate,
    this.quantity = 1.0,
    this.discount = 0.0,
  });

  double get gross => unitPrice * quantity;
  double get taxable => gross - discount;
  double get taxAmount => taxable * (taxRate / 100);
  double get lineTotal => taxable + taxAmount;
}

class BillingScreen extends StatefulWidget {
  const BillingScreen({super.key});

  @override
  State<BillingScreen> createState() => _BillingScreenState();
}

class _BillingScreenState extends State<BillingScreen> {
  final List<CartItemModel> _cartItems = [
    CartItemModel(
      id: '1',
      name: 'Aashirvaad Shudh Chakki Atta 5kg',
      barcode: '8901030383794',
      unitPrice: 245.0,
      taxRate: 5.0,
      quantity: 1.0,
    ),
    CartItemModel(
      id: '2',
      name: 'Amul Butter 500g',
      barcode: '8901262010058',
      unitPrice: 275.0,
      taxRate: 12.0,
      quantity: 2.0,
    ),
    CartItemModel(
      id: '3',
      name: 'Tata Salt Vacuum Evaporated 1kg',
      barcode: '8901058852890',
      unitPrice: 28.0,
      taxRate: 0.0,
      quantity: 3.0,
    ),
  ];

  String _selectedPaymentMode = 'CASH';
  bool _isProcessing = false;

  double get _subTotal => _cartItems.fold(0, (sum, item) => sum + item.gross);
  double get _totalDiscount => _cartItems.fold(0, (sum, item) => sum + item.discount);
  double get _taxableAmount => _cartItems.fold(0, (sum, item) => sum + item.taxable);
  double get _totalTax => _cartItems.fold(0, (sum, item) => sum + item.taxAmount);
  double get _rawTotal => _taxableAmount + _totalTax;
  double get _finalTotal => _rawTotal.roundToDouble();
  double get _roundOff => _finalTotal - _rawTotal;

  void _onCheckout() {
    setState(() => _isProcessing = true);

    Future.delayed(const Duration(milliseconds: 700), () {
      if (mounted) {
        setState(() => _isProcessing = false);
        _showSuccessReceiptDialog();
      }
    });
  }

  void _showSuccessReceiptDialog() {
    showDialog(
      context: context,
      barrierDismissible: false,
      builder: (ctx) => AlertDialog(
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
        title: Row(
          children: const [
            Icon(Icons.check_circle, color: AppColors.success, size: 28),
            SizedBox(width: 10),
            Text('Bill Completed!', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
          ],
        ),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text('Invoice #INV-001048 generated successfully.'),
            const SizedBox(height: 12),
            Text(
              'Total: ${CurrencyFormatter.format(_finalTotal)}',
              style: const TextStyle(fontSize: 20, fontWeight: FontWeight.bold, color: AppColors.primary),
            ),
            Text('Paid via: $_selectedPaymentMode', style: const TextStyle(color: Colors.grey)),
          ],
        ),
        actions: [
          TextButton.icon(
            icon: const Icon(Icons.share, color: Colors.green),
            label: const Text('WhatsApp', style: TextStyle(color: Colors.green)),
            onPressed: () => Navigator.pop(ctx),
          ),
          ElevatedButton.icon(
            icon: const Icon(Icons.print, size: 18),
            label: const Text('Print Receipt'),
            onPressed: () {
              Navigator.pop(ctx);
              setState(() => _cartItems.clear());
            },
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final strings = AppStrings.of(context);

    return Scaffold(
      backgroundColor: AppColors.backgroundLight,
      appBar: AppBar(
        title: const Text('POS Quick Billing'),
        actions: [
          IconButton(
            icon: const Icon(Icons.qr_code_scanner),
            tooltip: 'Scan Barcode',
            onPressed: () {},
          ),
          IconButton(
            icon: const Icon(Icons.person_add_alt_1),
            tooltip: 'Add Customer',
            onPressed: () {},
          ),
        ],
      ),
      body: Column(
        children: [
          // Search & Fast Barcode Bar
          Padding(
            padding: const EdgeInsets.all(12.0),
            child: TextField(
              decoration: InputDecoration(
                hintText: strings.searchProduct,
                prefixIcon: const Icon(Icons.search, color: AppColors.primary),
                suffixIcon: IconButton(
                  icon: const Icon(Icons.camera_alt, color: AppColors.secondary),
                  onPressed: () {},
                ),
                contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
              ),
            ),
          ),

          // Items in Cart
          Expanded(
            child: _cartItems.isEmpty
                ? Center(
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: const [
                        Icon(Icons.shopping_cart_outlined, size: 64, color: Colors.grey),
                        SizedBox(height: 12),
                        Text('Cart is empty. Scan barcode or search product.', style: TextStyle(color: Colors.grey)),
                      ],
                    ),
                  )
                : ListView.separated(
                    padding: const EdgeInsets.symmetric(horizontal: 12),
                    itemCount: _cartItems.length,
                    separatorBuilder: (_, __) => const SizedBox(height: 8),
                    itemBuilder: (context, index) {
                      final item = _cartItems[index];
                      return Card(
                        child: Padding(
                          padding: const EdgeInsets.all(12.0),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Expanded(
                                    child: Text(
                                      item.name,
                                      style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 14),
                                    ),
                                  ),
                                  Text(
                                    CurrencyFormatter.format(item.lineTotal),
                                    style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 16, color: AppColors.primary),
                                  ),
                                ],
                              ),
                              const SizedBox(height: 4),
                              Text(
                                'Rate: ${CurrencyFormatter.format(item.unitPrice)} • GST: ${item.taxRate.toInt()}%',
                                style: const TextStyle(fontSize: 12, color: Colors.grey),
                              ),
                              const SizedBox(height: 8),
                              Row(
                                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                children: [
                                  // Stepper
                                  Container(
                                    decoration: BoxDecoration(
                                      border: Border.all(color: AppColors.borderLight),
                                      borderRadius: BorderRadius.circular(8),
                                    ),
                                    child: Row(
                                      children: [
                                        IconButton(
                                          icon: const Icon(Icons.remove, size: 18),
                                          constraints: const BoxConstraints(minWidth: 36, minHeight: 36),
                                          padding: EdgeInsets.zero,
                                          onPressed: () {
                                            setState(() {
                                              if (item.quantity > 1) {
                                                item.quantity--;
                                              } else {
                                                _cartItems.removeAt(index);
                                              }
                                            });
                                          },
                                        ),
                                        Text(
                                          '${item.quantity.toInt()}',
                                          style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15),
                                        ),
                                        IconButton(
                                          icon: const Icon(Icons.add, size: 18),
                                          constraints: const BoxConstraints(minWidth: 36, minHeight: 36),
                                          padding: EdgeInsets.zero,
                                          onPressed: () {
                                            setState(() => item.quantity++);
                                          },
                                        ),
                                      ],
                                    ),
                                  ),
                                  IconButton(
                                    icon: const Icon(Icons.delete_outline, color: AppColors.error),
                                    onPressed: () => setState(() => _cartItems.removeAt(index)),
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

          // Bill Total & Checkout Bottom Sheet
          Container(
            padding: const EdgeInsets.all(16),
            decoration: BoxDecoration(
              color: Colors.white,
              boxShadow: [
                BoxShadow(color: Colors.black.withOpacity(0.06), blurRadius: 10, offset: const Offset(0, -4)),
              ],
              borderRadius: const BorderRadius.vertical(top: Radius.circular(20)),
            ),
            child: Column(
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    const Text('Subtotal & Tax', style: TextStyle(color: Colors.grey)),
                    Text('${CurrencyFormatter.format(_subTotal)} + GST ${CurrencyFormatter.format(_totalTax)}'),
                  ],
                ),
                if (_roundOff != 0) ...[
                  const SizedBox(height: 4),
                  Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      const Text('Round Off', style: TextStyle(color: Colors.grey)),
                      Text(CurrencyFormatter.format(_roundOff)),
                    ],
                  ),
                ],
                const SizedBox(height: 8),
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    const Text('Total Payable', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                    Text(
                      CurrencyFormatter.format(_finalTotal),
                      style: const TextStyle(fontSize: 24, fontWeight: FontWeight.bold, color: AppColors.primary),
                    ),
                  ],
                ),
                const SizedBox(height: 12),

                // Payment Mode Selector
                Row(
                  children: [
                    _buildPaymentChip('CASH', Icons.payments, strings.cash),
                    const SizedBox(width: 8),
                    _buildPaymentChip('UPI', Icons.qr_code, strings.upi),
                    const SizedBox(width: 8),
                    _buildPaymentChip('UDHAR', Icons.book, strings.creditUdhar),
                  ],
                ),
                const SizedBox(height: 14),

                ElevatedButton(
                  onPressed: _cartItems.isEmpty || _isProcessing ? null : _onCheckout,
                  style: ElevatedButton.styleFrom(
                    backgroundColor: AppColors.secondary,
                    padding: const EdgeInsets.symmetric(vertical: 14),
                  ),
                  child: _isProcessing
                      ? const SizedBox(
                          height: 22,
                          width: 22,
                          child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                        )
                      : Text(
                          'Checkout (${CurrencyFormatter.format(_finalTotal)})',
                          style: const TextStyle(fontSize: 17, fontWeight: FontWeight.bold),
                        ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildPaymentChip(String mode, IconData icon, String label) {
    final isSelected = _selectedPaymentMode == mode;
    return Expanded(
      child: InkWell(
        onTap: () => setState(() => _selectedPaymentMode = mode),
        child: Container(
          padding: const EdgeInsets.symmetric(vertical: 10),
          decoration: BoxDecoration(
            color: isSelected ? AppColors.primary : Colors.grey.shade100,
            borderRadius: BorderRadius.circular(8),
            border: Border.all(color: isSelected ? AppColors.primary : Colors.grey.shade300),
          ),
          child: Column(
            children: [
              Icon(icon, size: 20, color: isSelected ? Colors.white : Colors.black87),
              const SizedBox(height: 4),
              Text(
                label,
                style: TextStyle(
                  fontSize: 12,
                  fontWeight: FontWeight.bold,
                  color: isSelected ? Colors.white : Colors.black87,
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

