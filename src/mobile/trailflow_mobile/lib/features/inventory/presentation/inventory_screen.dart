import 'dart:async';
import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';
import '../../../shared/widgets/product_image_widget.dart';
import '../../products/data/product_repository.dart';

class InventoryScreen extends StatefulWidget {
  const InventoryScreen({super.key});

  @override
  State<InventoryScreen> createState() => _InventoryScreenState();
}

class _InventoryScreenState extends State<InventoryScreen> {
  final _productRepo = ProductRepository();
  final _searchController = TextEditingController();
  final _imagePicker = ImagePicker();
  Timer? _searchDebounce;

  List<ProductModel> _products = [];
  List<UnitModel> _units = [];
  bool _isLoading = true;
  String _stockFilter = 'all'; // 'all', 'low', 'out'
  final Set<String> _updatingProductIds = {};

  @override
  void initState() {
    super.initState();
    _loadInitialData();
  }

  Future<void> _loadInitialData() async {
    await Future.wait([
      _loadUnits(),
      _loadProducts(),
    ]);
  }

  Future<void> _loadUnits() async {
    final loaded = await _productRepo.getUnits();
    if (!mounted) return;
    setState(() => _units = loaded);
  }

  String _formatDecimal(double val) {
    if (val == val.roundToDouble()) return val.toInt().toString();
    return val.toStringAsFixed(3).replaceAll(RegExp(r'0+$'), '').replaceAll(RegExp(r'\.$'), '');
  }

  @override
  void dispose() {
    _searchDebounce?.cancel();
    _searchController.dispose();
    super.dispose();
  }

  Future<void> _loadProducts() async {
    setState(() => _isLoading = true);
    final search = _searchController.text.trim();
    final items = await _productRepo.getProducts(
      search: search.isNotEmpty ? search : null,
      isLowStock: _stockFilter == 'low' ? true : null,
    );
    if (!mounted) return;
    setState(() {
      _products = _stockFilter == 'out'
          ? items.where((p) => p.currentStock <= 0).toList()
          : items;
      _isLoading = false;
    });
  }

  void _onSearchChanged(String _) {
    setState(() {}); // Refresh clear icon visibility
    _searchDebounce?.cancel();
    _searchDebounce = Timer(const Duration(milliseconds: 280), _loadProducts);
  }

  Future<void> _quickAdjustStock(ProductModel product, double delta) async {
    if (delta < 0 && product.currentStock + delta < 0) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text('Stock cannot be negative! "${product.name}" has ${CurrencyFormatter.formatQuantity(product.currentStock, product.unitSymbol)} left.'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }

    setState(() => _updatingProductIds.add(product.id));
    final formattedDelta = _formatDecimal(delta.abs());
    final result = await _productRepo.adjustStockWithMessage(
      productId: product.id,
      quantity: delta,
      notes: delta > 0
          ? 'Quick Restock (+$formattedDelta ${product.unitSymbol})'
          : 'Quick Deduction (-$formattedDelta ${product.unitSymbol})',
    );

    if (!mounted) return;
    setState(() => _updatingProductIds.remove(product.id));

    if (result.isSuccess) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text('${product.name}: stock ${delta > 0 ? "+$formattedDelta" : "-$formattedDelta"} ${product.unitSymbol} updated!'),
          backgroundColor: AppColors.success,
          duration: const Duration(seconds: 2),
        ),
      );
      _loadProducts();
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(result.error ?? 'Failed to update stock'),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  Future<void> _showProductFormSheet({ProductModel? existingProduct}) async {
    if (_units.isEmpty) {
      await _loadUnits();
      if (!mounted) return;
    }

    final isEdit = existingProduct != null;
    final nameCtrl = TextEditingController(text: existingProduct?.name ?? '');
    final barcodeCtrl = TextEditingController(text: existingProduct?.barcode ?? '');
    final sellingPriceCtrl = TextEditingController(
      text: existingProduct != null ? existingProduct.sellingPrice.toStringAsFixed(2) : '',
    );
    final purchasePriceCtrl = TextEditingController(
      text: existingProduct != null ? existingProduct.purchasePrice.toStringAsFixed(2) : '',
    );
    final stockCtrl = TextEditingController(
      text: existingProduct != null ? _formatDecimal(existingProduct.currentStock) : '10',
    );
    final minStockCtrl = TextEditingController(
      text: existingProduct != null ? _formatDecimal(existingProduct.minStockAlertLevel) : '5',
    );

    // Resolve initial selected unit: saved unit when editing, strictly 'pcs' for new products
    UnitModel? selectedUnit;
    if (_units.isNotEmpty) {
      if (isEdit) {
        if (existingProduct.unitId != null && existingProduct.unitId!.isNotEmpty) {
          final byId = _units.where((u) => u.id == existingProduct.unitId);
          if (byId.isNotEmpty) selectedUnit = byId.first;
        }
        selectedUnit ??= _units.firstWhere(
          (u) => u.symbol.toLowerCase() == existingProduct.unitSymbol.toLowerCase(),
          orElse: () => _units.first,
        );
      } else {
        selectedUnit = _units.firstWhere(
          (u) => u.symbol.toLowerCase() == 'pcs',
          orElse: () => _units.first,
        );
      }
    }

    String? selectedImageUrl = existingProduct?.imageUrl;
    List<ProductImageSuggestionModel> aiSuggestions = [];
    bool isFetchingAi = false;
    bool isUploading = false;
    bool isSubmitting = false;

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (modalContext, setModalState) {
          Future<void> triggerAiSuggest() async {
            final name = nameCtrl.text.trim();
            if (name.isEmpty) {
              ScaffoldMessenger.of(this.context).showSnackBar(
                const SnackBar(content: Text('Type a product name first (e.g., Sugar, Chini, Atta, Oil)')),
              );
              return;
            }
            setModalState(() => isFetchingAi = true);
            final suggestions = await _productRepo.suggestProductImages(name);
            if (!ctx.mounted) return;
            setModalState(() {
              aiSuggestions = suggestions;
              isFetchingAi = false;
              if (suggestions.isNotEmpty && (selectedImageUrl == null || selectedImageUrl!.isEmpty)) {
                selectedImageUrl = suggestions.first.imageUrl;
              }
            });
          }

          Future<void> triggerUploadPhoto() async {
            try {
              final picked = await _imagePicker.pickImage(
                source: ImageSource.gallery,
                maxWidth: 1024,
                imageQuality: 85,
              );
              if (picked == null) return;

              setModalState(() => isUploading = true);
              final bytes = await picked.readAsBytes();
              final fileName = picked.name.isNotEmpty ? picked.name : 'product_photo.jpg';
              final uploadRes = await _productRepo.uploadProductImage(bytes, fileName);

              if (!ctx.mounted) return;
              setModalState(() => isUploading = false);

              if (uploadRes.isSuccess && uploadRes.imageUrl != null) {
                setModalState(() => selectedImageUrl = uploadRes.imageUrl);
                if (mounted) {
                  ScaffoldMessenger.of(this.context).showSnackBar(
                    const SnackBar(content: Text('Photo uploaded successfully!'), backgroundColor: AppColors.success),
                  );
                }
              } else if (mounted) {
                ScaffoldMessenger.of(this.context).showSnackBar(
                  SnackBar(content: Text(uploadRes.error ?? 'Failed to upload image'), backgroundColor: AppColors.error),
                );
              }
            } catch (e) {
              if (ctx.mounted) setModalState(() => isUploading = false);
              if (mounted) {
                ScaffoldMessenger.of(this.context).showSnackBar(
                  SnackBar(content: Text('Could not pick image: $e'), backgroundColor: AppColors.error),
                );
              }
            }
          }

          return Padding(
            padding: EdgeInsets.only(
              left: 20,
              right: 20,
              top: 18,
              bottom: MediaQuery.of(modalContext).viewInsets.bottom + 20,
            ),
            child: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      Text(
                        isEdit ? 'Edit Product & Photo' : 'Add New Product to Store',
                        style: const TextStyle(fontSize: 18, fontWeight: FontWeight.bold),
                      ),
                      IconButton(
                        icon: const Icon(Icons.close),
                        onPressed: () => Navigator.pop(ctx),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),

                  // Product Photo Preview + AI Suggest + Upload Controls
                  Container(
                    padding: const EdgeInsets.all(12),
                    decoration: BoxDecoration(
                      color: Theme.of(modalContext).colorScheme.surfaceContainerHighest,
                      borderRadius: BorderRadius.circular(14),
                      border: Border.all(color: Theme.of(modalContext).colorScheme.outlineVariant),
                    ),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            ProductImageWidget(
                              imageUrl: selectedImageUrl,
                              productName: nameCtrl.text.isNotEmpty ? nameCtrl.text : 'P',
                              size: 72,
                              borderRadius: 12,
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.stretch,
                                children: [
                                  ElevatedButton.icon(
                                    onPressed: isFetchingAi ? null : triggerAiSuggest,
                                    icon: isFetchingAi
                                        ? const SizedBox(width: 14, height: 14, child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
                                        : const Icon(Icons.auto_awesome, size: 16),
                                    label: Text(isFetchingAi ? 'Finding AI Photos...' : 'AI Suggest Photo'),
                                    style: ElevatedButton.styleFrom(
                                      backgroundColor: AppColors.primary,
                                      foregroundColor: Colors.white,
                                      padding: const EdgeInsets.symmetric(vertical: 8),
                                      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
                                    ),
                                  ),
                                  const SizedBox(height: 6),
                                  OutlinedButton.icon(
                                    onPressed: isUploading ? null : triggerUploadPhoto,
                                    icon: isUploading
                                        ? const SizedBox(width: 14, height: 14, child: CircularProgressIndicator(strokeWidth: 2))
                                        : const Icon(Icons.upload_file, size: 16),
                                    label: Text(isUploading ? 'Uploading...' : 'Upload Own Photo'),
                                    style: OutlinedButton.styleFrom(
                                      padding: const EdgeInsets.symmetric(vertical: 8),
                                      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ],
                        ),
                        if (aiSuggestions.isNotEmpty) ...[
                          const SizedBox(height: 12),
                          const Text(
                            'Tap an AI-suggested photo to apply:',
                            style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600, color: Colors.black54),
                          ),
                          const SizedBox(height: 8),
                          SizedBox(
                            height: 102,
                            child: ListView.separated(
                              scrollDirection: Axis.horizontal,
                              itemCount: aiSuggestions.length,
                              separatorBuilder: (_, __) => const SizedBox(width: 10),
                              itemBuilder: (_, idx) {
                                final s = aiSuggestions[idx];
                                final isSelected = selectedImageUrl == s.imageUrl;
                                return GestureDetector(
                                  onTap: () => setModalState(() => selectedImageUrl = s.imageUrl),
                                  child: Container(
                                    width: 96,
                                    padding: const EdgeInsets.all(4),
                                    decoration: BoxDecoration(
                                      borderRadius: BorderRadius.circular(10),
                                      border: Border.all(
                                        color: isSelected ? AppColors.primary : Colors.grey.shade300,
                                        width: isSelected ? 2.5 : 1,
                                      ),
                                      color: isSelected ? AppColors.primary.withValues(alpha: 0.08) : Colors.white,
                                    ),
                                    child: Column(
                                      children: [
                                        ProductImageWidget(
                                          imageUrl: s.imageUrl,
                                          productName: s.title,
                                          size: 62,
                                          borderRadius: 8,
                                        ),
                                        const SizedBox(height: 4),
                                        Text(
                                          s.source,
                                          maxLines: 1,
                                          overflow: TextOverflow.ellipsis,
                                          style: TextStyle(
                                            fontSize: 10,
                                            fontWeight: FontWeight.bold,
                                            color: isSelected ? AppColors.primary : Colors.black54,
                                          ),
                                        ),
                                      ],
                                    ),
                                  ),
                                );
                              },
                            ),
                          ),
                        ],
                      ],
                    ),
                  ),

                  const SizedBox(height: 12),
                  TextField(
                    controller: nameCtrl,
                    decoration: InputDecoration(
                      labelText: 'Product Name *',
                      hintText: 'e.g., Sugar / Chini 1kg, Fortune Besan',
                      border: const OutlineInputBorder(),
                      suffixIcon: IconButton(
                        icon: const Icon(Icons.auto_awesome, color: AppColors.primary),
                        tooltip: 'AI Suggest Photo from Name',
                        onPressed: triggerAiSuggest,
                      ),
                    ),
                  ),
                  const SizedBox(height: 12),

                  // Manual Product Unit Selector (pcs, kg, g, L, ml, pkt, box)
                  Text(
                    'Unit of Measurement *',
                    style: TextStyle(
                      fontSize: 12,
                      fontWeight: FontWeight.bold,
                      color: Theme.of(modalContext).colorScheme.onSurfaceVariant,
                    ),
                  ),
                  const SizedBox(height: 6),
                  if (_units.isNotEmpty)
                    Wrap(
                      spacing: 6,
                      runSpacing: 6,
                      children: _units.map((u) {
                        final isSelected = selectedUnit?.id == u.id;
                        final cs = Theme.of(modalContext).colorScheme;
                        return ChoiceChip(
                          label: Text(u.symbol),
                          selected: isSelected,
                          selectedColor: AppColors.primary,
                          labelStyle: TextStyle(
                            color: isSelected ? Colors.white : cs.onSurface,
                            fontWeight: FontWeight.bold,
                            fontSize: 13,
                          ),
                          onSelected: (_) => setModalState(() => selectedUnit = u),
                        );
                      }).toList(),
                    )
                  else
                    Text(
                      'Default unit: ${existingProduct?.unitSymbol ?? "pcs"}',
                      style: TextStyle(
                        fontSize: 12,
                        color: Theme.of(modalContext).colorScheme.onSurfaceVariant,
                      ),
                    ),
                  const SizedBox(height: 12),
                  TextField(
                    controller: barcodeCtrl,
                    decoration: InputDecoration(
                      labelText: 'Barcode / SKU *',
                      hintText: 'e.g., 8901234567890',
                      border: const OutlineInputBorder(),
                      suffixIcon: IconButton(
                        icon: const Icon(Icons.auto_fix_high),
                        tooltip: 'Generate Barcode',
                        onPressed: () {
                          setModalState(() {
                            barcodeCtrl.text = '890${DateTime.now().millisecondsSinceEpoch.toString().substring(3)}';
                          });
                        },
                      ),
                    ),
                  ),
                  const SizedBox(height: 12),
                  Builder(
                    builder: (_) {
                      final unitSym = selectedUnit?.symbol ?? existingProduct?.unitSymbol ?? 'pcs';
                      return Column(
                        children: [
                          Row(
                            children: [
                              Expanded(
                                child: TextField(
                                  controller: sellingPriceCtrl,
                                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                                  decoration: InputDecoration(
                                    labelText: 'Selling Price / $unitSym (₹) *',
                                    hintText: '120.00',
                                    border: const OutlineInputBorder(),
                                  ),
                                ),
                              ),
                              const SizedBox(width: 12),
                              Expanded(
                                child: TextField(
                                  controller: purchasePriceCtrl,
                                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                                  decoration: InputDecoration(
                                    labelText: 'Purchase Cost / $unitSym (₹) *',
                                    hintText: '100.00',
                                    border: const OutlineInputBorder(),
                                  ),
                                ),
                              ),
                            ],
                          ),
                          const SizedBox(height: 12),
                          Row(
                            children: [
                              if (!isEdit) ...[
                                Expanded(
                                  child: TextField(
                                    controller: stockCtrl,
                                    keyboardType: const TextInputType.numberWithOptions(decimal: true),
                                    decoration: InputDecoration(
                                      labelText: 'Initial Stock ($unitSym) *',
                                      hintText: selectedUnit?.isLooseUnit == true ? '10.5' : '10',
                                      border: const OutlineInputBorder(),
                                    ),
                                  ),
                                ),
                                const SizedBox(width: 12),
                              ],
                              Expanded(
                                child: TextField(
                                  controller: minStockCtrl,
                                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                                  decoration: InputDecoration(
                                    labelText: 'Low Stock Alert ($unitSym) *',
                                    hintText: '5',
                                    border: const OutlineInputBorder(),
                                  ),
                                ),
                              ),
                            ],
                          ),
                        ],
                      );
                    },
                  ),
                  const SizedBox(height: 18),
                  SizedBox(
                    width: double.infinity,
                    height: 48,
                    child: ElevatedButton(
                      onPressed: isSubmitting
                          ? null
                          : () async {
                              final name = nameCtrl.text.trim();
                              final barcode = barcodeCtrl.text.trim();
                              final sell = double.tryParse(sellingPriceCtrl.text.trim()) ?? -1;
                              final buy = double.tryParse(purchasePriceCtrl.text.trim()) ?? 0.0;
                              final stock = double.tryParse(stockCtrl.text.trim()) ?? -1;
                              final minStock = double.tryParse(minStockCtrl.text.trim()) ?? 5.0;

                              if (name.isEmpty || barcode.isEmpty || sell <= 0) {
                                ScaffoldMessenger.of(this.context).showSnackBar(
                                  const SnackBar(
                                    content: Text('Please enter a valid name, barcode, and positive selling price.'),
                                    backgroundColor: AppColors.error,
                                  ),
                                );
                                return;
                              }

                              if (!isEdit && stock < 0) {
                                ScaffoldMessenger.of(this.context).showSnackBar(
                                  const SnackBar(
                                    content: Text('Stock cannot be negative! Enter 0 or a positive number.'),
                                    backgroundColor: AppColors.error,
                                  ),
                                );
                                return;
                              }

                              if (minStock < 0) {
                                ScaffoldMessenger.of(this.context).showSnackBar(
                                  const SnackBar(
                                    content: Text('Low stock alert level cannot be negative.'),
                                    backgroundColor: AppColors.error,
                                  ),
                                );
                                return;
                              }

                              setModalState(() => isSubmitting = true);

                              final result = isEdit
                                  ? await _productRepo.updateProduct(
                                      id: existingProduct.id,
                                      name: name,
                                      barcode: barcode,
                                      sellingPrice: sell,
                                      purchasePrice: buy >= 0 ? buy : sell * 0.85,
                                      minStockAlertLevel: minStock,
                                      unitId: selectedUnit?.id,
                                      brand: existingProduct.brand,
                                      hsnCode: existingProduct.hsnCode,
                                      imageUrl: selectedImageUrl,
                                    )
                                  : await _productRepo.createProductWithMessage(
                                      name: name,
                                      barcode: barcode,
                                      sellingPrice: sell,
                                      purchasePrice: buy > 0 ? buy : sell * 0.85,
                                      initialStock: stock,
                                      minStockAlertLevel: minStock,
                                      unitId: selectedUnit?.id,
                                      imageUrl: selectedImageUrl,
                                    );

                              if (ctx.mounted) Navigator.pop(ctx);
                              if (!mounted) return;

                              if (result.isSuccess) {
                                ScaffoldMessenger.of(this.context).showSnackBar(
                                  SnackBar(
                                    content: Text(isEdit ? 'Product "$name" updated!' : 'Product "$name" added to store!'),
                                    backgroundColor: AppColors.success,
                                  ),
                                );
                                _loadProducts();
                              } else {
                                ScaffoldMessenger.of(this.context).showSnackBar(
                                  SnackBar(
                                    content: Text(result.error ?? 'Operation failed'),
                                    backgroundColor: AppColors.error,
                                  ),
                                );
                              }
                            },
                      style: ElevatedButton.styleFrom(
                        backgroundColor: AppColors.primary,
                        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                      ),
                      child: isSubmitting
                          ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2))
                          : Text(
                              isEdit ? 'Save Changes' : 'Save Product',
                              style: const TextStyle(color: Colors.white, fontWeight: FontWeight.bold, fontSize: 16),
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
  }

  void _showAdjustStockDialog(ProductModel product) {
    final qtyCtrl = TextEditingController(text: product.isLooseUnit ? '1' : '5');
    final notesCtrl = TextEditingController();
    bool isAdding = true;
    final List<double> presets = product.isLooseUnit
        ? const [0.25, 0.5, 1, 2, 5, 10]
        : const [1, 5, 10, 25, 50];

    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (dialogContext, setDialogState) {
          final parsedQty = double.tryParse(qtyCtrl.text.trim()) ?? 0.0;
          final projectedStock = isAdding
              ? product.currentStock + parsedQty
              : product.currentStock - parsedQty;
          final wouldGoNegative = !isAdding && projectedStock < 0;
          final isInvalidQty = parsedQty <= 0;

          return AlertDialog(
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
            title: Row(
              children: [
                ProductImageWidget(
                  imageUrl: product.imageUrl,
                  productName: product.name,
                  size: 42,
                  borderRadius: 8,
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        product.name,
                        style: const TextStyle(fontSize: 15, fontWeight: FontWeight.bold),
                        maxLines: 2,
                        overflow: TextOverflow.ellipsis,
                      ),
                      Text(
                        'Current: ${CurrencyFormatter.formatQuantity(product.currentStock, product.unitSymbol)}',
                        style: TextStyle(fontSize: 12, color: Colors.grey.shade600),
                      ),
                    ],
                  ),
                ),
              ],
            ),
            content: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: ChoiceChip(
                          label: const Center(child: Text('+ Add Stock')),
                          selected: isAdding,
                          selectedColor: AppColors.success,
                          labelStyle: TextStyle(
                            color: isAdding ? Colors.white : Theme.of(dialogContext).colorScheme.onSurface,
                            fontWeight: FontWeight.bold,
                          ),
                          onSelected: (_) => setDialogState(() => isAdding = true),
                        ),
                      ),
                      const SizedBox(width: 8),
                      Expanded(
                        child: ChoiceChip(
                          label: const Center(child: Text('- Deduct Stock')),
                          selected: !isAdding,
                          selectedColor: AppColors.error,
                          labelStyle: TextStyle(
                            color: !isAdding ? Colors.white : Theme.of(dialogContext).colorScheme.onSurface,
                            fontWeight: FontWeight.bold,
                          ),
                          onSelected: product.currentStock <= 0
                              ? null
                              : (_) => setDialogState(() => isAdding = false),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 12),

                  // Quick Quantity Chips (decimal presets for kg/L, integer presets for pcs/pkt/box)
                  Wrap(
                    spacing: 6,
                    runSpacing: 6,
                    children: presets.map((preset) {
                      final labelVal = _formatDecimal(preset);
                      return ActionChip(
                        label: Text(isAdding ? '+$labelVal ${product.unitSymbol}' : '-$labelVal ${product.unitSymbol}'),
                        onPressed: () {
                          setDialogState(() {
                            qtyCtrl.text = labelVal;
                          });
                        },
                      );
                    }).toList(),
                  ),
                  const SizedBox(height: 12),

                  TextField(
                    controller: qtyCtrl,
                    keyboardType: const TextInputType.numberWithOptions(decimal: true),
                    onChanged: (_) => setDialogState(() {}),
                    decoration: InputDecoration(
                      labelText: 'Quantity (${product.unitSymbol})',
                      border: const OutlineInputBorder(),
                    ),
                  ),
                  const SizedBox(height: 10),
                  TextField(
                    controller: notesCtrl,
                    decoration: const InputDecoration(
                      labelText: 'Reason / Notes (optional)',
                      hintText: 'e.g., New delivery, damaged pack',
                      border: OutlineInputBorder(),
                    ),
                  ),
                  const SizedBox(height: 12),

                  // Live Stock Preview Banner
                  Container(
                    padding: const EdgeInsets.all(10),
                    decoration: BoxDecoration(
                      color: (wouldGoNegative ? AppColors.error : AppColors.primary).withValues(alpha: 0.12),
                      borderRadius: BorderRadius.circular(10),
                      border: Border.all(
                        color: (wouldGoNegative ? AppColors.error : AppColors.primary).withValues(alpha: 0.4),
                      ),
                    ),
                    child: wouldGoNegative
                        ? Text(
                            'Stock cannot be negative! Max you can deduct is ${CurrencyFormatter.formatQuantity(product.currentStock, product.unitSymbol)}.',
                            style: const TextStyle(color: AppColors.error, fontWeight: FontWeight.bold, fontSize: 12),
                          )
                        : Row(
                            mainAxisAlignment: MainAxisAlignment.spaceBetween,
                            children: [
                              const Text('New Stock Preview:', style: TextStyle(fontSize: 13, fontWeight: FontWeight.w600)),
                              Text(
                                CurrencyFormatter.formatQuantity(projectedStock, product.unitSymbol),
                                style: TextStyle(
                                  fontSize: 15,
                                  fontWeight: FontWeight.bold,
                                  color: isAdding ? AppColors.success : AppColors.primary,
                                ),
                              ),
                            ],
                          ),
                  ),
                ],
              ),
            ),
            actions: [
              TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
              ElevatedButton(
                onPressed: (isInvalidQty || wouldGoNegative)
                    ? null
                    : () async {
                        final finalQty = isAdding ? parsedQty : -parsedQty;
                        final customNotes = notesCtrl.text.trim();

                        Navigator.pop(ctx);
                        final result = await _productRepo.adjustStockWithMessage(
                          productId: product.id,
                          quantity: finalQty,
                          notes: customNotes.isNotEmpty
                              ? customNotes
                              : (isAdding ? 'Stock Restock via Store App' : 'Stock Manual Deduction'),
                        );

                        if (mounted) {
                          if (result.isSuccess) {
                            ScaffoldMessenger.of(this.context).showSnackBar(
                              const SnackBar(
                                content: Text('Stock updated successfully!'),
                                backgroundColor: AppColors.success,
                              ),
                            );
                            _loadProducts();
                          } else {
                            ScaffoldMessenger.of(this.context).showSnackBar(
                              SnackBar(
                                content: Text(result.error ?? 'Failed to update stock'),
                                backgroundColor: AppColors.error,
                              ),
                            );
                          }
                        }
                      },
                style: ElevatedButton.styleFrom(
                  backgroundColor: isAdding ? AppColors.success : AppColors.primary,
                  foregroundColor: Colors.white,
                ),
                child: const Text('Update Stock'),
              ),
            ],
          );
        },
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    return Scaffold(
      appBar: AppBar(
        title: const Text('Store Inventory & Stock'),
        actions: [
          IconButton(
            icon: const Icon(Icons.refresh),
            tooltip: 'Refresh Inventory',
            onPressed: _loadProducts,
          ),
        ],
      ),
      body: Column(
        children: [
          // Live Search + Quick Filter Chips
          Container(
            color: cs.surface,
            padding: const EdgeInsets.fromLTRB(12, 10, 12, 10),
            child: Column(
              children: [
                TextField(
                  controller: _searchController,
                  onChanged: _onSearchChanged,
                  decoration: InputDecoration(
                    hintText: 'Search store (e.g., Sugar, Chini, Atta, Barcode)...',
                    prefixIcon: const Icon(Icons.search),
                    suffixIcon: _searchController.text.isNotEmpty
                        ? IconButton(
                            icon: const Icon(Icons.clear),
                            onPressed: () {
                              _searchController.clear();
                              _loadProducts();
                            },
                          )
                        : null,
                    filled: true,
                    fillColor: cs.surfaceContainerHighest,
                    contentPadding: const EdgeInsets.symmetric(vertical: 10),
                    border: OutlineInputBorder(
                      borderRadius: BorderRadius.circular(12),
                      borderSide: BorderSide.none,
                    ),
                  ),
                ),
                const SizedBox(height: 8),
                Row(
                  children: [
                    _buildFilterChip('All Products', 'all'),
                    const SizedBox(width: 8),
                    _buildFilterChip('Low Stock', 'low'),
                    const SizedBox(width: 8),
                    _buildFilterChip('Out of Stock', 'out'),
                  ],
                ),
              ],
            ),
          ),

          Expanded(
            child: _isLoading
                ? const Center(child: CircularProgressIndicator())
                : _products.isEmpty
                    ? Center(
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            const Icon(Icons.inventory_2_outlined, size: 64, color: Colors.grey),
                            const SizedBox(height: 14),
                            const Text('No matching products found', style: TextStyle(fontSize: 16, color: Colors.grey)),
                            const SizedBox(height: 12),
                            ElevatedButton.icon(
                              icon: const Icon(Icons.add),
                              label: const Text('Add Product with AI Photo'),
                              onPressed: () => _showProductFormSheet(),
                            ),
                          ],
                        ),
                      )
                    : RefreshIndicator(
                        onRefresh: _loadProducts,
                        child: ListView.separated(
                          padding: const EdgeInsets.fromLTRB(12, 10, 12, 84),
                          itemCount: _products.length,
                          separatorBuilder: (_, __) => const SizedBox(height: 10),
                          itemBuilder: (context, index) {
                            final p = _products[index];
                            final isBusy = _updatingProductIds.contains(p.id);

                            return Card(
                              elevation: 1,
                              shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
                              child: Padding(
                                padding: const EdgeInsets.all(12),
                                child: Column(
                                  children: [
                                    Row(
                                      crossAxisAlignment: CrossAxisAlignment.start,
                                      children: [
                                        GestureDetector(
                                          onTap: () => _showProductFormSheet(existingProduct: p),
                                          child: ProductImageWidget(
                                            imageUrl: p.imageUrl,
                                            productName: p.name,
                                            size: 64,
                                            borderRadius: 12,
                                          ),
                                        ),
                                        const SizedBox(width: 12),
                                        Expanded(
                                          child: Column(
                                            crossAxisAlignment: CrossAxisAlignment.start,
                                            children: [
                                              Text(
                                                p.name,
                                                style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15),
                                                maxLines: 2,
                                                overflow: TextOverflow.ellipsis,
                                              ),
                                              const SizedBox(height: 4),
                                              Text(
                                                'Sell: ${CurrencyFormatter.format(p.sellingPrice)}/${p.unitSymbol}  •  Cost: ${CurrencyFormatter.format(p.purchasePrice)}/${p.unitSymbol}',
                                                style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w500),
                                              ),
                                              Text(
                                                'Barcode: ${p.barcode}  •  GST ${p.taxRatePercentage.toStringAsFixed(0)}%',
                                                style: const TextStyle(fontSize: 12, color: Colors.grey),
                                              ),
                                            ],
                                          ),
                                        ),
                                        Column(
                                          crossAxisAlignment: CrossAxisAlignment.end,
                                          children: [
                                            Text(
                                              CurrencyFormatter.formatQuantity(p.currentStock, p.unitSymbol),
                                              style: TextStyle(
                                                fontSize: 16,
                                                fontWeight: FontWeight.bold,
                                                color: p.isOutOfStock
                                                    ? AppColors.error
                                                    : (p.isLowStock ? Colors.orange.shade800 : AppColors.success),
                                              ),
                                            ),
                                            const SizedBox(height: 4),
                                            Container(
                                              padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                                              decoration: BoxDecoration(
                                                color: p.isOutOfStock
                                                    ? Colors.red.shade50
                                                    : (p.isLowStock ? Colors.orange.shade50 : Colors.green.shade50),
                                                borderRadius: BorderRadius.circular(6),
                                              ),
                                              child: Text(
                                                p.isOutOfStock
                                                    ? 'Out of Stock'
                                                    : (p.isLowStock ? 'Low Stock' : 'In Stock'),
                                                style: TextStyle(
                                                  fontSize: 10,
                                                  fontWeight: FontWeight.bold,
                                                  color: p.isOutOfStock
                                                      ? AppColors.error
                                                      : (p.isLowStock ? Colors.orange.shade800 : AppColors.success),
                                                ),
                                              ),
                                            ),
                                          ],
                                        ),
                                      ],
                                    ),
                                    const Divider(height: 16),

                                    // Fast 1-Tap Stock & Edit Action Row
                                    Row(
                                      children: [
                                        _buildQuickStepButton(
                                          label: p.isLooseUnit ? '-0.5' : '-1',
                                          color: AppColors.error,
                                          enabled: !isBusy && p.currentStock >= (p.isLooseUnit ? 0.5 : 1),
                                          onTap: () => _quickAdjustStock(p, p.isLooseUnit ? -0.5 : -1),
                                        ),
                                        const SizedBox(width: 6),
                                        _buildQuickStepButton(
                                          label: p.isLooseUnit ? '+0.5' : '+1',
                                          color: AppColors.success,
                                          enabled: !isBusy,
                                          onTap: () => _quickAdjustStock(p, p.isLooseUnit ? 0.5 : 1),
                                        ),
                                        const SizedBox(width: 6),
                                        _buildQuickStepButton(
                                          label: p.isLooseUnit ? '+1' : '+5',
                                          color: AppColors.success,
                                          enabled: !isBusy,
                                          onTap: () => _quickAdjustStock(p, p.isLooseUnit ? 1 : 5),
                                        ),
                                        const Spacer(),
                                        TextButton.icon(
                                          icon: const Icon(Icons.tune, size: 16),
                                          label: const Text('Stock'),
                                          onPressed: isBusy ? null : () => _showAdjustStockDialog(p),
                                        ),
                                        IconButton(
                                          icon: const Icon(Icons.edit_outlined, size: 19, color: AppColors.primary),
                                          tooltip: 'Edit Product & Photo',
                                          onPressed: () => _showProductFormSheet(existingProduct: p),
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
        onPressed: () => _showProductFormSheet(),
        backgroundColor: AppColors.primary,
        icon: const Icon(Icons.add, color: Colors.white),
        label: const Text('Add Product', style: TextStyle(color: Colors.white, fontWeight: FontWeight.bold)),
      ),
    );
  }

  Widget _buildFilterChip(String label, String key) {
    final selected = _stockFilter == key;
    final cs = Theme.of(context).colorScheme;
    return ChoiceChip(
      label: Text(label),
      selected: selected,
      selectedColor: AppColors.primary,
      labelStyle: TextStyle(
        color: selected ? Colors.white : cs.onSurface,
        fontSize: 12,
        fontWeight: FontWeight.w600,
      ),
      onSelected: (val) {
        if (val) {
          setState(() => _stockFilter = key);
          _loadProducts();
        }
      },
    );
  }

  Widget _buildQuickStepButton({
    required String label,
    required Color color,
    required bool enabled,
    required VoidCallback onTap,
  }) {
    return OutlinedButton(
      onPressed: enabled ? onTap : null,
      style: OutlinedButton.styleFrom(
        foregroundColor: color,
        side: BorderSide(color: enabled ? color.withValues(alpha: 0.5) : Colors.grey.shade300),
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
        minimumSize: const Size(42, 32),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
      ),
      child: Text(label, style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 12)),
    );
  }
}
