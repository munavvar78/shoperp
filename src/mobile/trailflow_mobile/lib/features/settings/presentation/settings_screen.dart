import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:image_picker/image_picker.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/settings/app_settings_provider.dart';
import '../../../core/storage/secure_storage_service.dart';
import '../../../core/theme/app_colors.dart';
import '../../../shared/widgets/upi_qr_widget.dart';
import '../../auth/data/auth_repository.dart';
import '../data/shop_repository.dart';

class SettingsScreen extends ConsumerStatefulWidget {
  const SettingsScreen({super.key});

  @override
  ConsumerState<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends ConsumerState<SettingsScreen> {
  final _storage = SecureStorageService();
  final _authRepo = AuthRepository();
  final _shopRepo = ShopRepository();
  final _imagePicker = ImagePicker();

  ShopProfileModel? _shopProfile;
  String? _loadError;
  String _shopName = 'TrailFlow Store';
  String _phoneNumber = '';
  String _userRole = 'Staff';
  String _currentServerUrl = ApiConstants.baseUrl;
  bool _isLoading = true;

  bool get _canManageShop {
    final lower = _userRole.toLowerCase();
    return lower.contains('owner') || lower.contains('manager') || lower == '1' || lower == '2';
  }

  static const Map<int, String> _businessTypes = {
    1: 'Kirana & Grocery',
    2: 'Medical / Pharmacy',
    3: 'Clothing & Apparel',
    4: 'Electronics',
    5: 'Hardware & Tools',
    6: 'General Retail',
    7: 'Small Wholesale',
    8: 'Stationery & Books',
    9: 'Mobile & Accessories',
    10: 'Other Retail',
  };

  static const List<({String code, String name})> _indianStates = [
    (code: '24', name: 'Gujarat'),
    (code: '27', name: 'Maharashtra'),
    (code: '07', name: 'Delhi'),
    (code: '29', name: 'Karnataka'),
    (code: '33', name: 'Tamil Nadu'),
    (code: '08', name: 'Rajasthan'),
    (code: '09', name: 'Uttar Pradesh'),
    (code: '23', name: 'Madhya Pradesh'),
    (code: '19', name: 'West Bengal'),
    (code: '36', name: 'Telangana'),
    (code: '37', name: 'Andhra Pradesh'),
    (code: '32', name: 'Kerala'),
    (code: '06', name: 'Haryana'),
    (code: '03', name: 'Punjab'),
    (code: '10', name: 'Bihar'),
  ];

  @override
  void initState() {
    super.initState();
    _loadSettings();
  }

  Future<void> _loadSettings() async {
    setState(() {
      _isLoading = true;
      _loadError = null;
    });
    final shop = await _storage.getShopName();
    final phone = await _storage.getPhoneNumber();
    final role = await _storage.getUserRole();
    final serverUrl = await _storage.getBaseUrl();
    final profileRes = await _shopRepo.getShopProfileWithError();

    if (!mounted) return;
    setState(() {
      _shopProfile = profileRes.profile;
      _loadError = profileRes.error;
      _shopName = profileRes.profile?.name ?? (shop != null && shop.isNotEmpty ? shop : 'TrailFlow Store');
      _phoneNumber = profileRes.profile?.phone ?? (phone ?? '');
      if (role != null && role.isNotEmpty) _userRole = role;
      _currentServerUrl = serverUrl;
      _isLoading = false;
    });
  }

  bool _ensureCanEdit() {
    if (!_canManageShop) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Only Shop Owner or Manager can modify shop & UPI settings.'),
          backgroundColor: AppColors.error,
        ),
      );
      return false;
    }
    return true;
  }

  // 1. UPI & QR Payment Settings Sheet
  void _showUpiQrSettingsSheet() {
    if (!_ensureCanEdit()) return;
    final p = _shopProfile;
    final upiIdCtrl = TextEditingController(text: p?.upiId ?? '');
    final payeeCtrl = TextEditingController(text: p?.upiPayeeName ?? p?.name ?? _shopName);
    String? uploadedQrUrl = p?.upiQrImageUrl;
    String preferredMode = p?.preferredQrMode ?? 'Dynamic';
    bool isSaving = false;
    bool isUploading = false;

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (modalCtx, setModalState) {
          Future<void> pickAndUploadQr(ImageSource source) async {
            final picked = await _imagePicker.pickImage(
              source: source,
              imageQuality: 88,
              maxWidth: 1200,
            );
            if (picked == null) return;
            setModalState(() => isUploading = true);
            final res = await _shopRepo.uploadUpiQrImage(picked);
            if (!modalCtx.mounted) return;
            setModalState(() {
              isUploading = false;
              if (res.isSuccess && res.imageUrl != null) {
                uploadedQrUrl = res.imageUrl;
                if (upiIdCtrl.text.trim().isEmpty) {
                  preferredMode = 'Uploaded';
                }
              }
            });
            if (mounted) {
              ScaffoldMessenger.of(context).showSnackBar(
                SnackBar(
                  content: Text(res.isSuccess ? 'Store QR image uploaded!' : (res.error ?? 'Upload failed')),
                  backgroundColor: res.isSuccess ? AppColors.success : AppColors.error,
                ),
              );
            }
          }

          return Padding(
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
                      const Text(
                        'UPI & QR Payment Settings',
                        style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold),
                      ),
                      IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                    ],
                  ),
                  const Text(
                    'Set your UPI ID for auto-amount QR codes, upload your PhonePe/GPay/BharatPe QR photo, or use both.',
                    style: TextStyle(fontSize: 12, color: Colors.grey),
                  ),
                  const SizedBox(height: 12),
                  TextField(
                    controller: upiIdCtrl,
                    onChanged: (_) => setModalState(() {}),
                    decoration: const InputDecoration(
                      labelText: 'Shop UPI ID (VPA)',
                      hintText: 'e.g., shreejikirana@okaxis or 9876543210@ybl',
                      prefixIcon: Icon(Icons.alternate_email),
                      border: OutlineInputBorder(),
                    ),
                  ),
                  const SizedBox(height: 10),
                  TextField(
                    controller: payeeCtrl,
                    onChanged: (_) => setModalState(() {}),
                    decoration: const InputDecoration(
                      labelText: 'UPI Payee / Merchant Name',
                      hintText: 'Displayed in customer UPI apps',
                      prefixIcon: Icon(Icons.storefront_outlined),
                      border: OutlineInputBorder(),
                    ),
                  ),
                  const SizedBox(height: 12),

                  // Custom QR Image Upload Controls
                  Container(
                    padding: const EdgeInsets.all(12),
                    decoration: BoxDecoration(
                      color: Theme.of(modalCtx).colorScheme.surfaceContainerHighest,
                      borderRadius: BorderRadius.circular(12),
                      border: Border.all(color: Theme.of(modalCtx).colorScheme.outlineVariant),
                    ),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Text(
                          'Custom Store QR Photo (PhonePe / GPay / BharatPe / Paytm)',
                          style: TextStyle(fontWeight: FontWeight.bold, fontSize: 13),
                        ),
                        const SizedBox(height: 8),
                        Row(
                          children: [
                            Expanded(
                              child: OutlinedButton.icon(
                                onPressed: isUploading ? null : () => pickAndUploadQr(ImageSource.gallery),
                                icon: const Icon(Icons.photo_library_outlined, size: 17),
                                label: const Text('Gallery'),
                              ),
                            ),
                            const SizedBox(width: 8),
                            Expanded(
                              child: OutlinedButton.icon(
                                onPressed: isUploading ? null : () => pickAndUploadQr(ImageSource.camera),
                                icon: const Icon(Icons.camera_alt_outlined, size: 17),
                                label: const Text('Camera'),
                              ),
                            ),
                            if (uploadedQrUrl != null && uploadedQrUrl!.isNotEmpty) ...[
                              const SizedBox(width: 6),
                              IconButton(
                                tooltip: 'Remove uploaded QR',
                                icon: const Icon(Icons.delete_outline, color: AppColors.error),
                                onPressed: isUploading
                                    ? null
                                    : () async {
                                        final removed = await _shopRepo.removeUpiQrImage();
                                        if (removed.isSuccess && modalCtx.mounted) {
                                          setModalState(() {
                                            uploadedQrUrl = null;
                                            preferredMode = 'Dynamic';
                                          });
                                        }
                                      },
                              ),
                            ],
                          ],
                        ),
                        if (isUploading)
                          const Padding(
                            padding: EdgeInsets.only(top: 8),
                            child: LinearProgressIndicator(),
                          ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 12),

                  // Preferred Default QR Mode
                  const Text(
                    'Default QR Shown During Billing & Udhar Settlement',
                    style: TextStyle(fontSize: 12, fontWeight: FontWeight.bold, color: Colors.grey),
                  ),
                  const SizedBox(height: 6),
                  SegmentedButton<String>(
                    segments: const [
                      ButtonSegment<String>(
                        value: 'Dynamic',
                        label: Text('Dynamic Amount QR'),
                        icon: Icon(Icons.qr_code, size: 16),
                      ),
                      ButtonSegment<String>(
                        value: 'Uploaded',
                        label: Text('Uploaded Store QR'),
                        icon: Icon(Icons.image_outlined, size: 16),
                      ),
                    ],
                    selected: {preferredMode},
                    onSelectionChanged: (s) => setModalState(() => preferredMode = s.first),
                  ),
                  const SizedBox(height: 14),

                  // Live Preview
                  UpiQrCard(
                    upiId: upiIdCtrl.text.trim(),
                    payeeName: payeeCtrl.text.trim().isNotEmpty ? payeeCtrl.text.trim() : _shopName,
                    uploadedQrUrl: uploadedQrUrl,
                    preferredQrMode: preferredMode,
                    amount: 100,
                    note: 'Sample Bill',
                    qrSize: 160,
                  ),
                  const SizedBox(height: 16),

                  SizedBox(
                    height: 48,
                    child: ElevatedButton(
                      onPressed: (isSaving || isUploading)
                          ? null
                          : () async {
                              final upi = upiIdCtrl.text.trim();
                              if (upi.isNotEmpty && !RegExp(r'^[a-zA-Z0-9.\-_]{2,}@[a-zA-Z0-9.\-]{2,}$').hasMatch(upi)) {
                                ScaffoldMessenger.of(context).showSnackBar(
                                  const SnackBar(
                                    content: Text('Invalid UPI ID format (example: myshop@okaxis)'),
                                    backgroundColor: AppColors.error,
                                  ),
                                );
                                return;
                              }
                              setModalState(() => isSaving = true);
                              final res = await _shopRepo.updateShopProfile(
                                name: p?.name ?? _shopName,
                                businessType: p?.businessType ?? 1,
                                gstin: p?.gstin,
                                addressLine1: p?.addressLine1 ?? '',
                                addressLine2: p?.addressLine2,
                                city: p?.city ?? '',
                                state: p?.state ?? '',
                                stateCode: p?.stateCode ?? '24',
                                pincode: p?.pincode ?? '',
                                phone: p?.phone ?? _phoneNumber,
                                email: p?.email,
                                invoicePrefix: p?.invoicePrefix ?? 'INV-',
                                termsAndConditions: p?.termsAndConditions,
                                isGstRegistered: p?.isGstRegistered ?? false,
                                upiId: upi,
                                upiPayeeName: payeeCtrl.text.trim(),
                                upiQrImageUrl: uploadedQrUrl ?? '',
                                preferredQrMode: preferredMode,
                              );
                              if (ctx.mounted) Navigator.pop(ctx);
                              if (!mounted) return;
                              ScaffoldMessenger.of(context).showSnackBar(
                                SnackBar(
                                  content: Text(
                                    res.isSuccess
                                        ? 'UPI & QR settings saved!'
                                        : (res.error ?? 'Failed to save UPI settings'),
                                  ),
                                  backgroundColor: res.isSuccess ? AppColors.success : AppColors.error,
                                ),
                              );
                              if (res.isSuccess) _loadSettings();
                            },
                      style: ElevatedButton.styleFrom(
                        backgroundColor: AppColors.primary,
                        foregroundColor: Colors.white,
                      ),
                      child: isSaving
                          ? const SizedBox(
                              width: 20,
                              height: 20,
                              child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                            )
                          : const Text('Save UPI & QR Settings', style: TextStyle(fontWeight: FontWeight.bold)),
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

  // 2. Full-Screen Counter UPI QR Dialog (with live custom amount input)
  void _showCounterQrDialog() {
    final amountCtrl = TextEditingController();
    final p = _shopProfile;

    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (dCtx, setDialogState) {
          final cs = Theme.of(dCtx).colorScheme;
          final customAmt = double.tryParse(amountCtrl.text.trim());
          return AlertDialog(
            insetPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 24),
            titlePadding: const EdgeInsets.fromLTRB(20, 18, 12, 8),
            contentPadding: const EdgeInsets.fromLTRB(18, 6, 18, 12),
            actionsPadding: const EdgeInsets.fromLTRB(16, 4, 16, 14),
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(20)),
            title: Row(
              children: [
                Icon(Icons.qr_code_2, color: cs.primary),
                const SizedBox(width: 8),
                const Expanded(
                  child: Text('Shop Counter UPI QR', style: TextStyle(fontSize: 17, fontWeight: FontWeight.bold)),
                ),
                IconButton(icon: const Icon(Icons.close, size: 20), onPressed: () => Navigator.pop(ctx)),
              ],
            ),
            content: SizedBox(
              width: double.maxFinite,
              child: SingleChildScrollView(
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    TextField(
                      controller: amountCtrl,
                      keyboardType: const TextInputType.numberWithOptions(decimal: true),
                      onChanged: (_) => setDialogState(() {}),
                      decoration: const InputDecoration(
                        labelText: 'Amount ₹ (Optional)',
                        hintText: 'Leave blank for any amount',
                        prefixIcon: Icon(Icons.currency_rupee, size: 18),
                        isDense: true,
                      ),
                    ),
                    const SizedBox(height: 12),
                    UpiQrCard(
                      upiId: p?.upiId,
                      payeeName: p?.effectivePayeeName ?? _shopName,
                      uploadedQrUrl: p?.upiQrImageUrl,
                      preferredQrMode: p?.preferredQrMode ?? 'Dynamic',
                      amount: (customAmt != null && customAmt > 0) ? customAmt : null,
                      note: 'Payment to ${p?.name ?? _shopName}',
                      qrSize: 215,
                      onConfigureTap: () {
                        Navigator.pop(ctx);
                        _showUpiQrSettingsSheet();
                      },
                    ),
                  ],
                ),
              ),
            ),
            actions: [
              Row(
                children: [
                  Expanded(
                    child: OutlinedButton(
                      onPressed: () => Navigator.pop(ctx),
                      child: const Text('Close'),
                    ),
                  ),
                  if (_canManageShop) ...[
                    const SizedBox(width: 10),
                    Expanded(
                      child: ElevatedButton.icon(
                        icon: const Icon(Icons.edit, size: 16),
                        label: const Text('Edit QR'),
                        onPressed: () {
                          Navigator.pop(ctx);
                          _showUpiQrSettingsSheet();
                        },
                      ),
                    ),
                  ],
                ],
              ),
            ],
          );
        },
      ),
    );
  }

  // 3. Edit Shop Profile, Business Type, GSTIN & Address Sheet
  void _showEditShopProfileSheet() {
    if (!_ensureCanEdit()) return;
    final p = _shopProfile;
    final nameCtrl = TextEditingController(text: p?.name ?? _shopName);
    final phoneCtrl = TextEditingController(text: p?.phone ?? _phoneNumber);
    final emailCtrl = TextEditingController(text: p?.email ?? '');
    final gstinCtrl = TextEditingController(text: p?.gstin ?? '');
    final addr1Ctrl = TextEditingController(text: p?.addressLine1 ?? '');
    final addr2Ctrl = TextEditingController(text: p?.addressLine2 ?? '');
    final cityCtrl = TextEditingController(text: p?.city ?? '');
    final stateCtrl = TextEditingController(text: p?.state ?? '');
    final stateCodeCtrl = TextEditingController(text: p?.stateCode ?? '24');
    final pinCtrl = TextEditingController(text: p?.pincode ?? '');
    int businessType = p?.businessType ?? 1;
    bool isGstRegistered = p?.isGstRegistered ?? true;
    bool isSaving = false;

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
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
                    const Text('Shop Profile & GSTIN', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                    IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                  ],
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: nameCtrl,
                  decoration: const InputDecoration(labelText: 'Shop Name (Printed on Bill) *', border: OutlineInputBorder()),
                ),
                const SizedBox(height: 10),
                DropdownButtonFormField<int>(
                  value: _businessTypes.containsKey(businessType) ? businessType : 1,
                  decoration: const InputDecoration(labelText: 'Business Type', border: OutlineInputBorder()),
                  items: _businessTypes.entries
                      .map((e) => DropdownMenuItem(value: e.key, child: Text(e.value)))
                      .toList(),
                  onChanged: (v) => setModalState(() => businessType = v ?? 1),
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: TextField(
                        controller: phoneCtrl,
                        keyboardType: TextInputType.phone,
                        decoration: const InputDecoration(labelText: 'Shop Phone *', border: OutlineInputBorder()),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: TextField(
                        controller: emailCtrl,
                        keyboardType: TextInputType.emailAddress,
                        decoration: const InputDecoration(labelText: 'Email (optional)', border: OutlineInputBorder()),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                SwitchListTile(
                  contentPadding: EdgeInsets.zero,
                  title: const Text('GST Registered Shop', style: TextStyle(fontWeight: FontWeight.w600)),
                  subtitle: const Text('Print GSTIN & CGST/SGST tax breakdown on bills'),
                  value: isGstRegistered,
                  onChanged: (v) => setModalState(() => isGstRegistered = v),
                ),
                TextField(
                  controller: gstinCtrl,
                  textCapitalization: TextCapitalization.characters,
                  maxLength: 15,
                  decoration: const InputDecoration(
                    labelText: 'Shop GSTIN (15 characters)',
                    hintText: 'e.g., 24AABCU9603R1ZM',
                    border: OutlineInputBorder(),
                    counterText: '',
                  ),
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: addr1Ctrl,
                  decoration: const InputDecoration(labelText: 'Address Line 1', border: OutlineInputBorder()),
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: addr2Ctrl,
                  decoration: const InputDecoration(labelText: 'Address Line 2 (Landmark / Area)', border: OutlineInputBorder()),
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(child: TextField(controller: cityCtrl, decoration: const InputDecoration(labelText: 'City', border: OutlineInputBorder()))),
                    const SizedBox(width: 8),
                    Expanded(child: TextField(controller: pinCtrl, keyboardType: TextInputType.number, decoration: const InputDecoration(labelText: 'Pincode', border: OutlineInputBorder()))),
                  ],
                ),
                const SizedBox(height: 10),
                DropdownButtonFormField<String>(
                  value: _indianStates.any((s) => s.code == stateCodeCtrl.text.trim()) ? stateCodeCtrl.text.trim() : null,
                  decoration: const InputDecoration(labelText: 'State & GST State Code', border: OutlineInputBorder()),
                  items: _indianStates
                      .map((s) => DropdownMenuItem(value: s.code, child: Text('${s.code} — ${s.name}')))
                      .toList(),
                  onChanged: (code) {
                    if (code != null) {
                      final matched = _indianStates.firstWhere((s) => s.code == code);
                      setModalState(() {
                        stateCodeCtrl.text = matched.code;
                        stateCtrl.text = matched.name;
                      });
                    }
                  },
                ),
                const SizedBox(height: 16),
                SizedBox(
                  height: 48,
                  child: ElevatedButton(
                    onPressed: isSaving
                        ? null
                        : () async {
                            if (nameCtrl.text.trim().isEmpty || phoneCtrl.text.trim().length < 10) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                const SnackBar(
                                  content: Text('Shop name and valid 10-digit phone are required.'),
                                  backgroundColor: AppColors.error,
                                ),
                              );
                              return;
                            }
                            setModalState(() => isSaving = true);
                            final res = await _shopRepo.updateShopProfile(
                              name: nameCtrl.text,
                              businessType: businessType,
                              gstin: gstinCtrl.text,
                              addressLine1: addr1Ctrl.text,
                              addressLine2: addr2Ctrl.text,
                              city: cityCtrl.text,
                              state: stateCtrl.text,
                              stateCode: stateCodeCtrl.text,
                              pincode: pinCtrl.text,
                              phone: phoneCtrl.text,
                              email: emailCtrl.text,
                              invoicePrefix: p?.invoicePrefix ?? 'INV-',
                              termsAndConditions: p?.termsAndConditions,
                              isGstRegistered: isGstRegistered,
                              upiId: p?.upiId,
                              upiPayeeName: p?.upiPayeeName,
                              upiQrImageUrl: p?.upiQrImageUrl,
                              preferredQrMode: p?.preferredQrMode,
                            );
                            if (ctx.mounted) Navigator.pop(ctx);
                            if (!mounted) return;
                            ScaffoldMessenger.of(context).showSnackBar(
                              SnackBar(
                                content: Text(
                                  res.isSuccess ? 'Shop profile saved!' : (res.error ?? 'Failed to save'),
                                ),
                                backgroundColor: res.isSuccess ? AppColors.success : AppColors.error,
                              ),
                            );
                            if (res.isSuccess) _loadSettings();
                          },
                    style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary, foregroundColor: Colors.white),
                    child: isSaving
                        ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2))
                        : const Text('Save Shop Profile', style: TextStyle(fontWeight: FontWeight.bold)),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  // 4. Dynamic Bill, Invoice Prefix, Next Number & Paper Width Sheet
  void _showBillSettingsSheet() {
    if (!_ensureCanEdit()) return;
    final p = _shopProfile;
    final prefixCtrl = TextEditingController(text: p?.invoicePrefix ?? 'INV-');
    final nextNumCtrl = TextEditingController(text: '${p?.nextInvoiceNumber ?? 1}');
    final termsCtrl = TextEditingController(
      text: p?.termsAndConditions ?? 'Thank you for shopping with us! Goods once sold will not be taken back without bill.',
    );
    String paperWidth = ref.read(appSettingsProvider).receiptPaperWidth;
    bool isSaving = false;

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20))),
      builder: (ctx) => StatefulBuilder(
        builder: (modalCtx, setModalState) {
          final previewPrefix = prefixCtrl.text.trim().isEmpty ? 'INV-' : prefixCtrl.text.trim();
          final previewNum = int.tryParse(nextNumCtrl.text.trim()) ?? (p?.nextInvoiceNumber ?? 1);
          final previewInv = '$previewPrefix${previewNum.toString().padLeft(6, '0')}';

          return Padding(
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
                      const Text('Dynamic Bill & Receipt Settings', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                      IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Expanded(
                        child: TextField(
                          controller: prefixCtrl,
                          onChanged: (_) => setModalState(() {}),
                          decoration: const InputDecoration(
                            labelText: 'Invoice Prefix',
                            hintText: 'INV- or SK-',
                            border: OutlineInputBorder(),
                          ),
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: TextField(
                          controller: nextNumCtrl,
                          keyboardType: TextInputType.number,
                          onChanged: (_) => setModalState(() {}),
                          decoration: const InputDecoration(
                            labelText: 'Next Invoice #',
                            border: OutlineInputBorder(),
                          ),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  const Text(
                    'Thermal Printer Paper Size',
                    style: TextStyle(fontSize: 12, fontWeight: FontWeight.bold, color: Colors.grey),
                  ),
                  const SizedBox(height: 6),
                  SegmentedButton<String>(
                    segments: const [
                      ButtonSegment<String>(value: '58mm', label: Text('58mm (2 inch)')),
                      ButtonSegment<String>(value: '80mm', label: Text('80mm (3 inch)')),
                    ],
                    selected: {paperWidth},
                    onSelectionChanged: (s) => setModalState(() => paperWidth = s.first),
                  ),
                  const SizedBox(height: 10),
                  TextField(
                    controller: termsCtrl,
                    maxLines: 3,
                    onChanged: (_) => setModalState(() {}),
                    decoration: const InputDecoration(
                      labelText: 'Bill Footer / Terms & Conditions',
                      border: OutlineInputBorder(),
                    ),
                  ),
                  const SizedBox(height: 12),

                  // Live Sample Bill Preview
                  Container(
                    padding: const EdgeInsets.all(10),
                    decoration: BoxDecoration(
                      color: Theme.of(modalCtx).colorScheme.surfaceContainerHighest,
                      borderRadius: BorderRadius.circular(10),
                      border: Border.all(color: Theme.of(modalCtx).colorScheme.outlineVariant),
                    ),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'LIVE BILL PREVIEW ($paperWidth)',
                          style: const TextStyle(fontSize: 10, fontWeight: FontWeight.bold, color: Colors.grey),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          '${p?.name ?? _shopName}\n'
                          '${p?.gstin != null ? "GSTIN: ${p!.gstin}\n" : ""}'
                          'Next Invoice: $previewInv\n'
                          '${p?.upiId != null && p!.upiId!.isNotEmpty ? "UPI: ${p.upiId}\n" : ""}'
                          '--------------------------------\n'
                          '${termsCtrl.text.trim()}',
                          style: const TextStyle(fontFamily: 'monospace', fontSize: 11),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 16),

                  SizedBox(
                    height: 48,
                    child: ElevatedButton(
                      onPressed: isSaving
                          ? null
                          : () async {
                              final parsedNext = int.tryParse(nextNumCtrl.text.trim());
                              setModalState(() => isSaving = true);
                              await ref.read(appSettingsProvider.notifier).setReceiptPaperWidth(paperWidth);
                              final res = await _shopRepo.updateShopProfile(
                                name: p?.name ?? _shopName,
                                businessType: p?.businessType ?? 1,
                                gstin: p?.gstin,
                                addressLine1: p?.addressLine1 ?? '',
                                addressLine2: p?.addressLine2,
                                city: p?.city ?? '',
                                state: p?.state ?? '',
                                stateCode: p?.stateCode ?? '24',
                                pincode: p?.pincode ?? '',
                                phone: p?.phone ?? _phoneNumber,
                                email: p?.email,
                                invoicePrefix: prefixCtrl.text,
                                termsAndConditions: termsCtrl.text,
                                isGstRegistered: p?.isGstRegistered ?? false,
                                upiId: p?.upiId,
                                upiPayeeName: p?.upiPayeeName,
                                upiQrImageUrl: p?.upiQrImageUrl,
                                preferredQrMode: p?.preferredQrMode,
                                nextInvoiceNumber: parsedNext,
                              );
                              if (ctx.mounted) Navigator.pop(ctx);
                              if (!mounted) return;
                              ScaffoldMessenger.of(context).showSnackBar(
                                SnackBar(
                                  content: Text(
                                    res.isSuccess
                                        ? 'Bill & receipt settings saved!'
                                        : (res.error ?? 'Failed to save'),
                                  ),
                                  backgroundColor: res.isSuccess ? AppColors.success : AppColors.error,
                                ),
                              );
                              if (res.isSuccess) _loadSettings();
                            },
                      style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary, foregroundColor: Colors.white),
                      child: isSaving
                          ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2))
                          : const Text('Save Bill Settings', style: TextStyle(fontWeight: FontWeight.bold)),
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

  // 5. Language Picker Dialog (Live Riverpod Update)
  void _showLanguageDialog() {
    final current = ref.read(appSettingsProvider).localeCode;
    showDialog(
      context: context,
      builder: (ctx) => SimpleDialog(
        title: const Text('Select App Language'),
        children: [
          _langOption(ctx, 'en', 'English (India)', current),
          _langOption(ctx, 'hi', 'हिंदी (Hindi)', current),
          _langOption(ctx, 'gu', 'ગુજરાતી (Gujarati)', current),
        ],
      ),
    );
  }

  Widget _langOption(BuildContext ctx, String code, String label, String current) {
    return RadioListTile<String>(
      value: code,
      groupValue: current,
      title: Text(label, style: const TextStyle(fontWeight: FontWeight.w600)),
      onChanged: (val) async {
        if (val != null) {
          await ref.read(appSettingsProvider.notifier).setLocaleCode(val);
        }
        if (ctx.mounted) Navigator.pop(ctx);
      },
    );
  }

  // 6. Theme Picker Dialog (Live Riverpod Update)
  void _showThemeDialog() {
    final current = ref.read(appSettingsProvider).themeMode;
    showDialog(
      context: context,
      builder: (ctx) => SimpleDialog(
        title: const Text('Select App Theme'),
        children: [
          RadioListTile<ThemeMode>(
            value: ThemeMode.light,
            groupValue: current,
            title: const Text('Light Mode (High Contrast Kirana)'),
            onChanged: (v) async {
              if (v != null) await ref.read(appSettingsProvider.notifier).setThemeMode(v);
              if (ctx.mounted) Navigator.pop(ctx);
            },
          ),
          RadioListTile<ThemeMode>(
            value: ThemeMode.dark,
            groupValue: current,
            title: const Text('Dark Mode'),
            onChanged: (v) async {
              if (v != null) await ref.read(appSettingsProvider.notifier).setThemeMode(v);
              if (ctx.mounted) Navigator.pop(ctx);
            },
          ),
          RadioListTile<ThemeMode>(
            value: ThemeMode.system,
            groupValue: current,
            title: const Text('System Default'),
            onChanged: (v) async {
              if (v != null) await ref.read(appSettingsProvider.notifier).setThemeMode(v);
              if (ctx.mounted) Navigator.pop(ctx);
            },
          ),
        ],
      ),
    );
  }

  // 7. Backend Server URL Dialog with Live Health Connection Test
  void _showServerSettingsDialog() {
    final urlCtrl = TextEditingController(text: _currentServerUrl);
    bool isTesting = false;
    ({bool isHealthy, int latencyMs, String message})? testResult;

    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (dCtx, setDialogState) => AlertDialog(
          title: const Text('Backend Server URL'),
          content: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  'Configure API endpoint for your local Wi-Fi or cloud server:',
                  style: TextStyle(fontSize: 13, color: Colors.grey),
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: urlCtrl,
                  decoration: const InputDecoration(
                    labelText: 'Base URL',
                    hintText: 'http://192.168.5.154:5242/api/v1',
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 10),
                Wrap(
                  spacing: 8,
                  children: [
                    ActionChip(
                      label: const Text('Localhost'),
                      onPressed: () => setDialogState(() {
                        urlCtrl.text = ApiConstants.localDesktopBaseUrl;
                        testResult = null;
                      }),
                    ),
                    ActionChip(
                      label: const Text('Local Wi-Fi'),
                      onPressed: () => setDialogState(() {
                        urlCtrl.text = ApiConstants.localWifiUrl;
                        testResult = null;
                      }),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                OutlinedButton.icon(
                  onPressed: isTesting
                      ? null
                      : () async {
                          setDialogState(() {
                            isTesting = true;
                            testResult = null;
                          });
                          final res = await _shopRepo.testServerConnection(urlCtrl.text);
                          if (!dCtx.mounted) return;
                          setDialogState(() {
                            isTesting = false;
                            testResult = res;
                          });
                        },
                  icon: isTesting
                      ? const SizedBox(width: 14, height: 14, child: CircularProgressIndicator(strokeWidth: 2))
                      : const Icon(Icons.network_check, size: 17),
                  label: const Text('Test Connection'),
                ),
                if (testResult != null) ...[
                  const SizedBox(height: 8),
                  Container(
                    width: double.infinity,
                    padding: const EdgeInsets.all(8),
                    decoration: BoxDecoration(
                      color: testResult!.isHealthy ? Colors.green.shade50 : Colors.red.shade50,
                      borderRadius: BorderRadius.circular(8),
                    ),
                    child: Text(
                      testResult!.message,
                      style: TextStyle(
                        fontSize: 12,
                        fontWeight: FontWeight.w600,
                        color: testResult!.isHealthy ? AppColors.success : AppColors.error,
                      ),
                    ),
                  ),
                ],
              ],
            ),
          ),
          actions: [
            TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
            ElevatedButton(
              onPressed: () async {
                final newUrl = urlCtrl.text.trim();
                if (newUrl.isNotEmpty) {
                  await _storage.setBaseUrl(newUrl);
                  if (mounted) {
                    setState(() => _currentServerUrl = newUrl);
                    ScaffoldMessenger.of(context).showSnackBar(
                      SnackBar(content: Text('Server URL set to: $newUrl'), backgroundColor: AppColors.success),
                    );
                    _loadSettings();
                  }
                }
                if (ctx.mounted) Navigator.pop(ctx);
              },
              child: const Text('Save'),
            ),
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final appSettings = ref.watch(appSettingsProvider);
    final upiConfigured = _shopProfile?.hasUpiConfigured ?? false;
    final cs = Theme.of(context).colorScheme;
    final isDark = Theme.of(context).brightness == Brightness.dark;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Shop Settings & More'),
        actions: [
          IconButton(
            icon: const Icon(Icons.qr_code_2),
            tooltip: 'Counter UPI QR',
            onPressed: _showCounterQrDialog,
          ),
          IconButton(icon: const Icon(Icons.refresh), onPressed: _loadSettings),
        ],
      ),
      body: _isLoading
          ? const Center(child: CircularProgressIndicator())
          : RefreshIndicator(
              onRefresh: _loadSettings,
              child: ListView(
                children: [
                  if (_loadError != null)
                    Container(
                      color: cs.error.withValues(alpha: isDark ? 0.2 : 0.1),
                      padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
                      child: Row(
                        children: [
                          Icon(Icons.wifi_off, color: cs.error, size: 20),
                          const SizedBox(width: 10),
                          Expanded(
                            child: Text(
                              _loadError!,
                              style: TextStyle(color: cs.error, fontSize: 12, fontWeight: FontWeight.w600),
                            ),
                          ),
                          TextButton(onPressed: _loadSettings, child: const Text('Retry')),
                        ],
                      ),
                    ),

                  const SizedBox(height: 12),
                  // Shop Profile Header Card
                  Container(
                    color: cs.surface,
                    padding: const EdgeInsets.all(16),
                    child: Row(
                      children: [
                        CircleAvatar(
                          radius: 28,
                          backgroundColor: cs.primary.withValues(alpha: 0.15),
                          child: Icon(Icons.storefront, color: cs.primary, size: 30),
                        ),
                        const SizedBox(width: 14),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(_shopName, style: TextStyle(fontSize: 17, fontWeight: FontWeight.bold, color: cs.onSurface)),
                              Text(
                                _phoneNumber.isEmpty ? 'Phone: Not set' : 'Phone: +91 $_phoneNumber',
                                style: TextStyle(color: cs.onSurfaceVariant, fontSize: 13),
                              ),
                              Text(
                                'Role: $_userRole • ${_businessTypes[_shopProfile?.businessType ?? 1] ?? "Retail"}',
                                style: const TextStyle(color: AppColors.success, fontSize: 12, fontWeight: FontWeight.bold),
                              ),
                            ],
                          ),
                        ),
                        IconButton(
                          icon: Icon(Icons.edit, color: cs.primary),
                          tooltip: 'Edit Shop Profile',
                          onPressed: _showEditShopProfileSheet,
                        ),
                      ],
                    ),
                  ),

                  const SizedBox(height: 16),
                  _buildSectionHeader('UPI & QR PAYMENTS'),
                  _buildTile(
                    Icons.qr_code_2,
                    'UPI ID & Custom QR Code Setup',
                    upiConfigured
                        ? '${_shopProfile?.upiId ?? "Uploaded Store QR"} • Default: ${_shopProfile?.preferredQrMode ?? "Dynamic"}'
                        : 'Tap to set UPI ID or upload your PhonePe/GPay/BharatPe QR',
                    _showUpiQrSettingsSheet,
                    badge: upiConfigured ? 'ACTIVE' : 'SETUP',
                    badgeColor: upiConfigured ? AppColors.success : AppColors.secondary,
                  ),
                  _buildTile(
                    Icons.qr_code_scanner,
                    'Show Counter UPI QR',
                    'Display scannable shop QR for customers at billing counter',
                    _showCounterQrDialog,
                  ),

                  const SizedBox(height: 16),
                  _buildSectionHeader('SHOP OPERATIONS'),
                  _buildTile(Icons.receipt_long, 'All Bills & Invoices', 'See whose bill it is, settle Udhar, share on WhatsApp', () => context.push('/bills')),
                  _buildTile(Icons.book_outlined, 'Khata & Pending Udhar', 'Settle Udhar via Cash/UPI QR, view ledger & reminders', () => context.go('/customers')),
                  _buildTile(Icons.analytics_outlined, 'Profit & Loss / GST Reports', 'View accrual P&L and GSTR-1 tax summary', () => context.push('/reports')),
                  _buildTile(Icons.account_balance_wallet_outlined, 'Shop Expenses', 'Record Rent, Electricity, Tea, Transport (updates P&L)', () => context.push('/expenses')),
                  _buildTile(Icons.badge_outlined, 'Staff, Roles & Quick PIN', 'Manage cashiers, managers, and 4-digit terminal PINs', () => context.push('/staff')),

                  const SizedBox(height: 16),
                  _buildSectionHeader('DYNAMIC BILL & SHOP CONFIGURATION'),
                  _buildTile(
                    Icons.store_mall_directory_outlined,
                    'Shop Profile, Business Type & GSTIN',
                    _shopProfile?.gstin != null && _shopProfile!.gstin!.isNotEmpty
                        ? 'GSTIN: ${_shopProfile!.gstin} • ${_shopProfile!.city}'
                        : 'Configure shop name, address, state code & GSTIN',
                    _showEditShopProfileSheet,
                  ),
                  _buildTile(
                    Icons.receipt_outlined,
                    'Invoice Prefix, Paper Size & Footer Terms',
                    'Prefix: ${_shopProfile?.invoicePrefix ?? "INV-"} • Next #${_shopProfile?.nextInvoiceNumber ?? 1} • ${appSettings.receiptPaperWidth}',
                    _showBillSettingsSheet,
                  ),

                  const SizedBox(height: 16),
                  _buildSectionHeader('APP PREFERENCES'),
                  _buildTile(
                    Icons.translate,
                    'App Language',
                    appSettings.languageLabel,
                    _showLanguageDialog,
                  ),
                  _buildTile(
                    Icons.brightness_6_outlined,
                    'App Theme',
                    appSettings.themeModeLabel,
                    _showThemeDialog,
                  ),

                  const SizedBox(height: 16),
                  _buildSectionHeader('NETWORK & SERVER CONNECTION'),
                  _buildTile(
                    Icons.dns_outlined,
                    'API Server URL & Connection Test',
                    _currentServerUrl,
                    _showServerSettingsDialog,
                  ),

                  const SizedBox(height: 24),
                  Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 16.0),
                    child: OutlinedButton.icon(
                      icon: const Icon(Icons.logout, color: AppColors.error),
                      label: const Text('Log Out', style: TextStyle(color: AppColors.error, fontWeight: FontWeight.bold)),
                      style: OutlinedButton.styleFrom(
                        side: const BorderSide(color: AppColors.error),
                        padding: const EdgeInsets.symmetric(vertical: 14),
                      ),
                      onPressed: () async {
                        await _authRepo.logout();
                        if (context.mounted) {
                          context.go('/login');
                        }
                      },
                    ),
                  ),
                  const SizedBox(height: 32),
                ],
              ),
            ),
    );
  }

  Widget _buildSectionHeader(String title) {
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 16.0, vertical: 8.0),
      child: Text(
        title,
        style: const TextStyle(fontSize: 12, fontWeight: FontWeight.bold, color: Colors.grey, letterSpacing: 1),
      ),
    );
  }

  Widget _buildTile(
    IconData icon,
    String title,
    String subtitle,
    VoidCallback onTap, {
    String? badge,
    Color? badgeColor,
  }) {
    final cs = Theme.of(context).colorScheme;
    return Container(
      color: cs.surface,
      child: Column(
        children: [
          ListTile(
            leading: Icon(icon, color: cs.primary),
            title: Row(
              children: [
                Expanded(
                  child: Text(title, style: TextStyle(fontWeight: FontWeight.w600, fontSize: 15, color: cs.onSurface)),
                ),
                if (badge != null)
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 2),
                    decoration: BoxDecoration(
                      color: (badgeColor ?? cs.primary).withValues(alpha: 0.16),
                      borderRadius: BorderRadius.circular(6),
                    ),
                    child: Text(
                      badge,
                      style: TextStyle(
                        fontSize: 10,
                        fontWeight: FontWeight.bold,
                        color: badgeColor ?? cs.primary,
                      ),
                    ),
                  ),
              ],
            ),
            subtitle: Text(
              subtitle,
              style: TextStyle(fontSize: 13, color: cs.onSurfaceVariant),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
            trailing: Icon(Icons.chevron_right, color: cs.onSurfaceVariant),
            onTap: onTap,
          ),
          const Divider(height: 1, indent: 56),
        ],
      ),
    );
  }
}
