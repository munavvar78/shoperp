import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:url_launcher/url_launcher.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';
import '../../../shared/widgets/product_image_widget.dart';
import '../../customers/data/customer_repository.dart';
import '../../products/data/product_repository.dart';
import '../data/billing_repository.dart';

class BillingScreen extends StatefulWidget {
  const BillingScreen({super.key});

  @override
  State<BillingScreen> createState() => _BillingScreenState();
}

class _BillingScreenState extends State<BillingScreen> {
  final _billingRepo = BillingRepository();
  final _productRepo = ProductRepository();
  final _customerRepo = CustomerRepository();
  final _searchController = TextEditingController();
  final _partialPaidController = TextEditingController();

  List<ProductModel> _allProducts = [];
  List<CustomerModel> _customers = [];
  CustomerModel? _selectedCustomer;
  bool _isLoadingCatalog = true;
  String _searchQuery = '';

  final List<CheckoutItem> _cartItems = [];
  String _selectedPaymentMode = 'CASH'; // CASH, UPI, PARTIAL, CREDIT
  bool _isProcessing = false;
  String? _pendingIdempotencyKey;

  @override
  void initState() {
    super.initState();
    _loadInitialData();
  }

  @override
  void dispose() {
    _searchController.dispose();
    _partialPaidController.dispose();
    super.dispose();
  }

  Future<void> _loadInitialData() async {
    setState(() => _isLoadingCatalog = true);
    final results = await Future.wait([
      _productRepo.getProducts(),
      _customerRepo.getCustomers(),
    ]);
    if (!mounted) return;
    setState(() {
      _allProducts = results[0] as List<ProductModel>;
      _customers = (results[1] as CustomerListResult).items;
      _isLoadingCatalog = false;
    });
  }

  List<ProductModel> get _filteredCatalog {
    final q = _searchQuery.trim().toLowerCase();
    if (q.isEmpty) return _allProducts;
    return _allProducts.where((p) {
      return p.name.toLowerCase().contains(q) ||
          p.barcode.toLowerCase().contains(q) ||
          p.sku.toLowerCase().contains(q) ||
          (p.brand?.toLowerCase().contains(q) ?? false);
    }).toList();
  }

  double _getAvailableStock(String productId) {
    final match = _allProducts.where((p) => p.id == productId);
    return match.isNotEmpty ? match.first.currentStock : 0.0;
  }

  String? _getProductImage(String productId) {
    final match = _allProducts.where((p) => p.id == productId);
    return match.isNotEmpty ? match.first.imageUrl : null;
  }

  double _getCartQty(String productId) {
    final match = _cartItems.where((i) => i.productId == productId);
    return match.isNotEmpty ? match.first.quantity : 0.0;
  }

  double get _taxableAmount => _cartItems.fold(0, (sum, item) => sum + item.taxable);
  double get _totalTax => _cartItems.fold(0, (sum, item) => sum + item.taxAmount);
  double get _rawTotal => _taxableAmount + _totalTax;
  double get _finalTotal => _rawTotal.roundToDouble();

  void _showCustomerPickerSheet() {
    String custSearch = '';
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.white,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20))),
      builder: (ctx) => StatefulBuilder(
        builder: (modalCtx, setSheetState) {
          final filtered = _customers.where((c) {
            final q = custSearch.trim().toLowerCase();
            if (q.isEmpty) return true;
            return c.name.toLowerCase().contains(q) || c.phoneNumber.contains(q);
          }).toList();

          return SizedBox(
            height: MediaQuery.of(modalCtx).size.height * 0.72,
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      const Text('Select Customer (Whose Bill)', style: TextStyle(fontSize: 17, fontWeight: FontWeight.bold)),
                      TextButton.icon(
                        icon: const Icon(Icons.person_add, size: 18),
                        label: const Text('New Customer'),
                        onPressed: () {
                          Navigator.pop(ctx);
                          _showQuickAddCustomerDialog();
                        },
                      ),
                    ],
                  ),
                  TextField(
                    decoration: InputDecoration(
                      hintText: 'Search customer by name or mobile...',
                      prefixIcon: const Icon(Icons.search),
                      filled: true,
                      fillColor: Colors.grey.shade100,
                      border: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: BorderSide.none),
                    ),
                    onChanged: (val) => setSheetState(() => custSearch = val),
                  ),
                  const SizedBox(height: 10),
                  ListTile(
                    leading: const CircleAvatar(child: Icon(Icons.person_outline)),
                    title: const Text('Walk-in Customer', style: TextStyle(fontWeight: FontWeight.bold)),
                    subtitle: const Text('Cash / UPI direct bill (no Udhar)'),
                    trailing: _selectedCustomer == null ? const Icon(Icons.check_circle, color: AppColors.primary) : null,
                    onTap: () {
                      setState(() {
                        _selectedCustomer = null;
                        if (_selectedPaymentMode == 'CREDIT' || _selectedPaymentMode == 'PARTIAL') {
                          _selectedPaymentMode = 'CASH';
                        }
                      });
                      Navigator.pop(ctx);
                    },
                  ),
                  const Divider(),
                  Expanded(
                    child: filtered.isEmpty
                        ? Center(
                            child: ElevatedButton.icon(
                              icon: const Icon(Icons.person_add),
                              label: const Text('Create New Customer'),
                              onPressed: () {
                                Navigator.pop(ctx);
                                _showQuickAddCustomerDialog();
                              },
                            ),
                          )
                        : ListView.separated(
                            itemCount: filtered.length,
                            separatorBuilder: (_, __) => const Divider(height: 1),
                            itemBuilder: (_, idx) {
                              final c = filtered[idx];
                              final isSelected = _selectedCustomer?.id == c.id;
                              return ListTile(
                                leading: CircleAvatar(
                                  backgroundColor: c.currentBalance > 0 ? Colors.orange.shade50 : Colors.blue.shade50,
                                  child: Text(c.name.isNotEmpty ? c.name[0].toUpperCase() : 'C'),
                                ),
                                title: Text(c.name, style: const TextStyle(fontWeight: FontWeight.bold)),
                                subtitle: Text('${c.phoneNumber} • Udhar: ${CurrencyFormatter.format(c.currentBalance)}'),
                                trailing: isSelected
                                    ? const Icon(Icons.check_circle, color: AppColors.primary)
                                    : null,
                                onTap: () {
                                  setState(() => _selectedCustomer = c);
                                  Navigator.pop(ctx);
                                },
                              );
                            },
                          ),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    );
  }

  void _showQuickAddCustomerDialog() {
    final nameCtrl = TextEditingController();
    final phoneCtrl = TextEditingController();
    final limitCtrl = TextEditingController(text: '5000');

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Quick Add Customer'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            TextField(
              controller: nameCtrl,
              decoration: const InputDecoration(labelText: 'Customer Name *', border: OutlineInputBorder()),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: phoneCtrl,
              keyboardType: TextInputType.phone,
              decoration: const InputDecoration(labelText: 'Mobile Number (WhatsApp) *', border: OutlineInputBorder()),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: limitCtrl,
              keyboardType: TextInputType.number,
              decoration: const InputDecoration(labelText: 'Udhar Limit (₹)', border: OutlineInputBorder()),
            ),
          ],
        ),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
          ElevatedButton(
            onPressed: () async {
              final name = nameCtrl.text.trim();
              final phone = phoneCtrl.text.trim();
              if (name.isEmpty || phone.length < 10) return;

              Navigator.pop(ctx);
              final res = await _customerRepo.createCustomer(
                name: name,
                phoneNumber: phone,
                creditLimit: double.tryParse(limitCtrl.text.trim()) ?? 5000,
              );
              if (!mounted) return;
              if (res.isSuccess && res.customer != null) {
                setState(() {
                  _customers.insert(0, res.customer!);
                  _selectedCustomer = res.customer;
                });
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(content: Text('Customer "$name" selected for bill!'), backgroundColor: AppColors.success),
                );
              } else {
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(content: Text(res.error ?? 'Failed to add customer'), backgroundColor: AppColors.error),
                );
              }
            },
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary, foregroundColor: Colors.white),
            child: const Text('Save & Select'),
          ),
        ],
      ),
    );
  }

  void _addItemToCart(ProductModel product) {
    final currentCartQty = _getCartQty(product.id);
    if (product.currentStock <= 0) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text('"${product.name}" is Out of Stock! Restock in Inventory first.'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }
    if (currentCartQty + 1 > product.currentStock) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text('Only ${CurrencyFormatter.formatQuantity(product.currentStock, product.unitSymbol)} available for "${product.name}". Stock cannot go negative!'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }

    setState(() {
      _pendingIdempotencyKey = null;
      final existingIndex = _cartItems.indexWhere((item) => item.productId == product.id);
      if (existingIndex >= 0) {
        final existing = _cartItems[existingIndex];
        _cartItems[existingIndex] = CheckoutItem(
          productId: existing.productId,
          productName: existing.productName,
          quantity: existing.quantity + 1,
          unitPrice: existing.unitPrice,
          discountAmount: existing.discountAmount,
          taxRate: existing.taxRate,
        );
      } else {
        _cartItems.add(
          CheckoutItem(
            productId: product.id,
            productName: product.name,
            quantity: 1,
            unitPrice: product.sellingPrice,
            taxRate: product.taxRatePercentage,
          ),
        );
      }
    });
  }

  void _incrementCartItem(int index) {
    final item = _cartItems[index];
    final available = _getAvailableStock(item.productId);
    if (item.quantity + 1 > available) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text('Max available stock (${available.toStringAsFixed(0)}) reached for "${item.productName}". Stock cannot go negative!'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }
    setState(() {
      _pendingIdempotencyKey = null;
      _cartItems[index] = CheckoutItem(
        productId: item.productId,
        productName: item.productName,
        quantity: item.quantity + 1,
        unitPrice: item.unitPrice,
        discountAmount: item.discountAmount,
        taxRate: item.taxRate,
      );
    });
  }

  void _decrementCartItem(int index) {
    final item = _cartItems[index];
    setState(() {
      _pendingIdempotencyKey = null;
      if (item.quantity > 1) {
        _cartItems[index] = CheckoutItem(
          productId: item.productId,
          productName: item.productName,
          quantity: item.quantity - 1,
          unitPrice: item.unitPrice,
          discountAmount: item.discountAmount,
          taxRate: item.taxRate,
        );
      } else {
        _cartItems.removeAt(index);
      }
    });
  }

  void _onCheckout() async {
    if (_cartItems.isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Cart is empty! Tap any product above to add it.')),
      );
      return;
    }

    if ((_selectedPaymentMode == 'CREDIT' || _selectedPaymentMode == 'PARTIAL') && _selectedCustomer == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Please select or add a Customer for Udhar / Partial billing.'),
          backgroundColor: AppColors.error,
        ),
      );
      _showCustomerPickerSheet();
      return;
    }

    double? paidOverride;
    String effectiveMode = _selectedPaymentMode;
    if (_selectedPaymentMode == 'PARTIAL') {
      final paidNow = double.tryParse(_partialPaidController.text.trim()) ?? -1;
      if (paidNow <= 0 || paidNow >= _finalTotal) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text('Enter partial cash paid between ₹1 and ${CurrencyFormatter.format(_finalTotal - 1)}.'),
            backgroundColor: AppColors.error,
          ),
        );
        return;
      }
      paidOverride = paidNow;
      effectiveMode = 'CASH';
    }

    _pendingIdempotencyKey ??= 'POS-${DateTime.now().millisecondsSinceEpoch}';
    setState(() => _isProcessing = true);

    final result = await _billingRepo.checkout(
      items: _cartItems,
      paymentMode: effectiveMode,
      totalAmount: _finalTotal,
      paidAmountOverride: paidOverride,
      customerId: _selectedCustomer?.id,
      idempotencyKey: _pendingIdempotencyKey,
    );

    if (!mounted) return;
    setState(() => _isProcessing = false);

    if (result.isSuccess) {
      _showSuccessReceiptDialog(result);
      setState(() {
        _cartItems.clear();
        _partialPaidController.clear();
        _pendingIdempotencyKey = null;
      });
      _loadInitialData();
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(result.error ?? 'Checkout failed'),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  void _showSuccessReceiptDialog(CheckoutResult result) {
    final recipientPhoneCtrl = TextEditingController(text: result.customerPhone ?? '');

    showDialog(
      context: context,
      barrierDismissible: false,
      builder: (ctx) => AlertDialog(
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
        title: const Row(
          children: [
            Icon(Icons.check_circle, color: AppColors.success, size: 28),
            SizedBox(width: 10),
            Text('Bill Generated!', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
          ],
        ),
        content: SizedBox(
          width: double.maxFinite,
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text('Invoice: ${result.invoiceNumber ?? "INV"}', style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 16)),
                Text('Customer: ${result.customerName ?? "Walk-in Customer"}', style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600, color: AppColors.primary)),
                const SizedBox(height: 4),
                Text('Paid: ${CurrencyFormatter.format(result.paidAmount)}', style: const TextStyle(color: AppColors.success, fontWeight: FontWeight.bold)),
                if (result.balanceAmount > 0)
                  Text('Udhar Added: ${CurrencyFormatter.format(result.balanceAmount)}', style: const TextStyle(color: AppColors.error, fontWeight: FontWeight.bold)),
                const SizedBox(height: 12),

                // Send Bill to Particular Recipient
                TextField(
                  controller: recipientPhoneCtrl,
                  keyboardType: TextInputType.phone,
                  decoration: const InputDecoration(
                    labelText: 'Send Bill to Recipient Mobile',
                    hintText: '10-digit WhatsApp number',
                    prefixIcon: Icon(Icons.phone, size: 18),
                    border: OutlineInputBorder(),
                    isDense: true,
                  ),
                ),
                const SizedBox(height: 8),
                Row(
                  children: [
                    Expanded(
                      child: ElevatedButton.icon(
                        icon: const Icon(Icons.send, size: 15),
                        label: const Text('Send on WhatsApp'),
                        style: ElevatedButton.styleFrom(
                          backgroundColor: const Color(0xFF25D366),
                          foregroundColor: Colors.white,
                          padding: const EdgeInsets.symmetric(vertical: 10),
                        ),
                        onPressed: () async {
                          final phone = recipientPhoneCtrl.text.trim();
                          if (phone.length < 10) {
                            ScaffoldMessenger.of(context).showSnackBar(
                              const SnackBar(content: Text('Enter a valid 10-digit mobile number to send bill'), backgroundColor: AppColors.error),
                            );
                            return;
                          }
                          if (result.saleId != null) {
                            final share = await _billingRepo.getShareBill(result.saleId!, recipientPhone: phone);
                            if (share.whatsAppUrl != null) {
                              await launchUrl(Uri.parse(share.whatsAppUrl!), mode: LaunchMode.externalApplication);
                              return;
                            }
                          }
                          final digits = phone.replaceAll(RegExp(r'\D'), '');
                          final normalized = digits.length == 10 ? '91$digits' : digits;
                          final text = result.whatsAppShareText ?? result.receipt58mm ?? '';
                          await launchUrl(
                            Uri.parse('https://wa.me/$normalized?text=${Uri.encodeComponent(text)}'),
                            mode: LaunchMode.externalApplication,
                          );
                        },
                      ),
                    ),
                    const SizedBox(width: 8),
                    OutlinedButton.icon(
                      icon: const Icon(Icons.copy, size: 15),
                      label: const Text('Copy'),
                      onPressed: () async {
                        await Clipboard.setData(ClipboardData(text: result.whatsAppShareText ?? result.receipt58mm ?? ''));
                        if (mounted) {
                          ScaffoldMessenger.of(context).showSnackBar(
                            const SnackBar(content: Text('Bill copied!'), backgroundColor: AppColors.success),
                          );
                        }
                      },
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                const Divider(),
                const Text('Thermal Receipt Preview:', style: TextStyle(fontSize: 12, fontWeight: FontWeight.bold, color: Colors.grey)),
                const SizedBox(height: 6),
                Container(
                  width: double.infinity,
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: Colors.grey.shade100,
                    borderRadius: BorderRadius.circular(8),
                    border: Border.all(color: Colors.grey.shade300),
                  ),
                  child: Text(
                    result.receipt58mm ?? 'Invoice: ${result.invoiceNumber}\nTotal: Rs. ${result.totalAmount}',
                    style: const TextStyle(fontFamily: 'monospace', fontSize: 11),
                  ),
                ),
              ],
            ),
          ),
        ),
        actions: [
          ElevatedButton(
            onPressed: () => Navigator.pop(ctx),
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary),
            child: const Text('Done / Next Bill', style: TextStyle(color: Colors.white)),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final matchingProducts = _filteredCatalog;

    return Scaffold(
      backgroundColor: AppColors.backgroundLight,
      appBar: AppBar(
        title: const Text('Fast POS Billing'),
        actions: [
          IconButton(
            icon: const Icon(Icons.receipt_long),
            tooltip: 'Bills History',
            onPressed: () => context.push('/bills'),
          ),
          IconButton(
            icon: const Icon(Icons.refresh),
            tooltip: 'Refresh Products',
            onPressed: _loadInitialData,
          ),
          if (_cartItems.isNotEmpty)
            IconButton(
              icon: const Icon(Icons.delete_outline),
              tooltip: 'Clear Cart',
              onPressed: () => setState(() {
                _cartItems.clear();
                _pendingIdempotencyKey = null;
              }),
            ),
        ],
      ),
      body: Column(
        children: [
          // Customer Selector Strip ("Whose Bill Is This?")
          Container(
            color: AppColors.primary.withValues(alpha: 0.06),
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
            child: Row(
              children: [
                const Icon(Icons.person, size: 18, color: AppColors.primary),
                const SizedBox(width: 8),
                Expanded(
                  child: GestureDetector(
                    onTap: _showCustomerPickerSheet,
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          _selectedCustomer != null
                              ? '${_selectedCustomer!.name} (${_selectedCustomer!.phoneNumber})'
                              : 'Bill For: Walk-in Customer (Tap to assign)',
                          style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 13),
                          overflow: TextOverflow.ellipsis,
                        ),
                        if (_selectedCustomer != null)
                          Text(
                            'Existing Udhar: ${CurrencyFormatter.format(_selectedCustomer!.currentBalance)}',
                            style: TextStyle(
                              fontSize: 11,
                              color: _selectedCustomer!.currentBalance > 0 ? AppColors.error : AppColors.success,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                      ],
                    ),
                  ),
                ),
                TextButton(
                  onPressed: _showCustomerPickerSheet,
                  child: Text(_selectedCustomer == null ? 'Select' : 'Change'),
                ),
              ],
            ),
          ),

          // Instant Product Search & Quick-Add Visual Strip
          Container(
            color: Colors.white,
            padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                TextField(
                  controller: _searchController,
                  onChanged: (val) => setState(() => _searchQuery = val),
                  decoration: InputDecoration(
                    hintText: 'Search product (sugar, chini, atta, barcode) to bill...',
                    prefixIcon: const Icon(Icons.search, color: AppColors.primary),
                    suffixIcon: _searchQuery.isNotEmpty
                        ? IconButton(
                            icon: const Icon(Icons.clear),
                            onPressed: () {
                              _searchController.clear();
                              setState(() => _searchQuery = '');
                            },
                          )
                        : null,
                    filled: true,
                    fillColor: Colors.grey.shade100,
                    contentPadding: const EdgeInsets.symmetric(vertical: 8),
                    border: OutlineInputBorder(
                      borderRadius: BorderRadius.circular(12),
                      borderSide: BorderSide.none,
                    ),
                  ),
                ),
                const SizedBox(height: 8),
                SizedBox(
                  height: 112,
                  child: _isLoadingCatalog
                      ? const Center(child: CircularProgressIndicator(strokeWidth: 2))
                      : matchingProducts.isEmpty
                          ? const Center(child: Text('No matching products in store', style: TextStyle(color: Colors.grey, fontSize: 13)))
                          : ListView.separated(
                              scrollDirection: Axis.horizontal,
                              itemCount: matchingProducts.length,
                              separatorBuilder: (_, __) => const SizedBox(width: 8),
                              itemBuilder: (context, idx) {
                                final p = matchingProducts[idx];
                                final inCartQty = _getCartQty(p.id);
                                final canAddMore = p.currentStock > 0 && inCartQty < p.currentStock;

                                return InkWell(
                                  onTap: () => _addItemToCart(p),
                                  borderRadius: BorderRadius.circular(12),
                                  child: Container(
                                    width: 154,
                                    padding: const EdgeInsets.all(8),
                                    decoration: BoxDecoration(
                                      color: inCartQty > 0 ? AppColors.primary.withValues(alpha: 0.06) : Colors.grey.shade50,
                                      borderRadius: BorderRadius.circular(12),
                                      border: Border.all(
                                        color: inCartQty > 0 ? AppColors.primary : Colors.grey.shade200,
                                        width: inCartQty > 0 ? 1.5 : 1,
                                      ),
                                    ),
                                    child: Column(
                                      crossAxisAlignment: CrossAxisAlignment.start,
                                      children: [
                                        Row(
                                          children: [
                                            ProductImageWidget(imageUrl: p.imageUrl, productName: p.name, size: 42, borderRadius: 8),
                                            const SizedBox(width: 8),
                                            Expanded(
                                              child: Column(
                                                crossAxisAlignment: CrossAxisAlignment.start,
                                                children: [
                                                  Text(
                                                    CurrencyFormatter.format(p.sellingPrice),
                                                    style: const TextStyle(fontWeight: FontWeight.bold, color: AppColors.primary, fontSize: 13),
                                                  ),
                                                  Text(
                                                    p.isOutOfStock ? 'Out of stock' : 'Left: ${p.currentStock.toStringAsFixed(0)} ${p.unitSymbol}',
                                                    style: TextStyle(
                                                      fontSize: 11,
                                                      fontWeight: FontWeight.w600,
                                                      color: p.isOutOfStock ? AppColors.error : (p.isLowStock ? Colors.orange.shade800 : Colors.grey.shade700),
                                                    ),
                                                  ),
                                                ],
                                              ),
                                            ),
                                          ],
                                        ),
                                        const SizedBox(height: 5),
                                        Text(p.name, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600)),
                                        const Spacer(),
                                        Row(
                                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                          children: [
                                            if (inCartQty > 0)
                                              Container(
                                                padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                                                decoration: BoxDecoration(color: AppColors.primary, borderRadius: BorderRadius.circular(6)),
                                                child: Text('In cart: ${inCartQty.toInt()}', style: const TextStyle(color: Colors.white, fontSize: 10, fontWeight: FontWeight.bold)),
                                              )
                                            else
                                              const SizedBox.shrink(),
                                            Icon(canAddMore ? Icons.add_circle : Icons.block, size: 19, color: canAddMore ? AppColors.primary : Colors.grey),
                                          ],
                                        ),
                                      ],
                                    ),
                                  ),
                                );
                              },
                            ),
                ),
              ],
            ),
          ),

          // Cart Items List
          Expanded(
            child: _cartItems.isEmpty
                ? const Center(
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                        Icon(Icons.shopping_cart_outlined, size: 50, color: Colors.grey),
                        SizedBox(height: 8),
                        Text('Tap any product above to add it to the bill', style: TextStyle(fontSize: 14, color: Colors.grey)),
                      ],
                    ),
                  )
                : ListView.separated(
                    padding: const EdgeInsets.all(10),
                    itemCount: _cartItems.length,
                    separatorBuilder: (_, __) => const SizedBox(height: 6),
                    itemBuilder: (context, index) {
                      final item = _cartItems[index];
                      final avail = _getAvailableStock(item.productId);

                      return Card(
                        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
                        child: Padding(
                          padding: const EdgeInsets.all(10.0),
                          child: Row(
                            children: [
                              ProductImageWidget(imageUrl: _getProductImage(item.productId), productName: item.productName, size: 46, borderRadius: 8),
                              const SizedBox(width: 10),
                              Expanded(
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Text(item.productName, style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 14), maxLines: 1, overflow: TextOverflow.ellipsis),
                                    Text(
                                      '${CurrencyFormatter.format(item.unitPrice)} • GST ${item.taxRate.toStringAsFixed(0)}% • Stock: ${avail.toStringAsFixed(0)}',
                                      style: const TextStyle(color: Colors.grey, fontSize: 11),
                                    ),
                                    const SizedBox(height: 4),
                                    Row(
                                      children: [
                                        IconButton(
                                          constraints: const BoxConstraints(),
                                          padding: EdgeInsets.zero,
                                          icon: const Icon(Icons.remove_circle_outline, color: AppColors.primary, size: 22),
                                          onPressed: () => _decrementCartItem(index),
                                        ),
                                        Padding(
                                          padding: const EdgeInsets.symmetric(horizontal: 10),
                                          child: Text('${item.quantity.toInt()}', style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
                                        ),
                                        IconButton(
                                          constraints: const BoxConstraints(),
                                          padding: EdgeInsets.zero,
                                          icon: Icon(Icons.add_circle_outline, color: item.quantity < avail ? AppColors.primary : Colors.grey, size: 22),
                                          onPressed: () => _incrementCartItem(index),
                                        ),
                                      ],
                                    ),
                                  ],
                                ),
                              ),
                              Column(
                                crossAxisAlignment: CrossAxisAlignment.end,
                                children: [
                                  IconButton(
                                    constraints: const BoxConstraints(),
                                    padding: EdgeInsets.zero,
                                    icon: const Icon(Icons.close, size: 18, color: Colors.grey),
                                    onPressed: () => setState(() {
                                      _cartItems.removeAt(index);
                                      _pendingIdempotencyKey = null;
                                    }),
                                  ),
                                  const SizedBox(height: 6),
                                  Text(
                                    CurrencyFormatter.format(item.lineTotal),
                                    style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15, color: AppColors.primary),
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

          // Bill Summary & Payment Mode Selector (CASH, UPI, PARTIAL, UDHAR)
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(
              color: Colors.white,
              boxShadow: [BoxShadow(color: Colors.black.withValues(alpha: 0.06), blurRadius: 10, offset: const Offset(0, -3))],
              borderRadius: const BorderRadius.vertical(top: Radius.circular(18)),
            ),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    Text('Subtotal: ${CurrencyFormatter.format(_taxableAmount)}  •  GST: ${CurrencyFormatter.format(_totalTax)}', style: const TextStyle(fontSize: 12, color: Colors.grey)),
                    Text(
                      CurrencyFormatter.format(_finalTotal),
                      style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 20, color: AppColors.primary),
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                SingleChildScrollView(
                  scrollDirection: Axis.horizontal,
                  child: Row(
                    children: [
                      _modeChip('CASH', Icons.money),
                      const SizedBox(width: 6),
                      _modeChip('UPI', Icons.qr_code),
                      const SizedBox(width: 6),
                      _modeChip('PARTIAL', Icons.splitscreen),
                      const SizedBox(width: 6),
                      _modeChip('CREDIT', Icons.book_outlined, displayLabel: 'UDHAR'),
                    ],
                  ),
                ),
                if (_selectedPaymentMode == 'PARTIAL') ...[
                  const SizedBox(height: 8),
                  TextField(
                    controller: _partialPaidController,
                    keyboardType: const TextInputType.numberWithOptions(decimal: true),
                    decoration: const InputDecoration(
                      labelText: 'Cash Paid Now (₹) — Rest goes to Udhar',
                      isDense: true,
                      border: OutlineInputBorder(),
                    ),
                  ),
                ],
                const SizedBox(height: 10),
                SizedBox(
                  width: double.infinity,
                  height: 46,
                  child: ElevatedButton(
                    onPressed: _isProcessing || _cartItems.isEmpty ? null : _onCheckout,
                    style: ElevatedButton.styleFrom(
                      backgroundColor: _selectedPaymentMode == 'CREDIT' ? AppColors.secondary : AppColors.primary,
                      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
                    ),
                    child: _isProcessing
                        ? const SizedBox(height: 22, width: 22, child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2))
                        : Text(
                            _selectedPaymentMode == 'CREDIT'
                                ? 'Add to Udhar (${CurrencyFormatter.format(_finalTotal)})'
                                : 'Generate Bill (${CurrencyFormatter.format(_finalTotal)})',
                            style: const TextStyle(color: Colors.white, fontWeight: FontWeight.bold, fontSize: 15),
                          ),
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _modeChip(String mode, IconData icon, {String? displayLabel}) {
    final selected = _selectedPaymentMode == mode;
    return ChoiceChip(
      label: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 15, color: selected ? Colors.white : Colors.black87),
          const SizedBox(width: 4),
          Text(displayLabel ?? mode),
        ],
      ),
      selected: selected,
      selectedColor: mode == 'CREDIT' ? AppColors.secondary : AppColors.primary,
      labelStyle: TextStyle(color: selected ? Colors.white : Colors.black87, fontWeight: FontWeight.bold, fontSize: 12),
      onSelected: (_) {
        setState(() => _selectedPaymentMode = mode);
        if ((mode == 'CREDIT' || mode == 'PARTIAL') && _selectedCustomer == null) {
          _showCustomerPickerSheet();
        }
      },
    );
  }
}
