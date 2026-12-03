import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import '../../../core/constants/api_constants.dart';
import '../../../core/storage/secure_storage_service.dart';
import '../../../core/theme/app_colors.dart';
import '../../auth/data/auth_repository.dart';
import '../data/shop_repository.dart';

class SettingsScreen extends StatefulWidget {
  const SettingsScreen({super.key});

  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  final _storage = SecureStorageService();
  final _authRepo = AuthRepository();
  final _shopRepo = ShopRepository();

  ShopProfileModel? _shopProfile;
  String _shopName = 'TrailFlow Store';
  String _phoneNumber = '';
  String _userRole = 'Staff';
  String _currentServerUrl = ApiConstants.baseUrl;
  bool _isLoading = true;

  @override
  void initState() {
    super.initState();
    _loadSettings();
  }

  Future<void> _loadSettings() async {
    setState(() => _isLoading = true);
    final shop = await _storage.getShopName();
    final phone = await _storage.getPhoneNumber();
    final role = await _storage.getUserRole();
    final serverUrl = await _storage.getBaseUrl();
    final profile = await _shopRepo.getShopProfile();

    if (!mounted) return;
    setState(() {
      _shopProfile = profile;
      _shopName = profile?.name ?? (shop != null && shop.isNotEmpty ? shop : 'TrailFlow Store');
      _phoneNumber = profile?.phone ?? (phone ?? '');
      if (role != null && role.isNotEmpty) _userRole = role;
      _currentServerUrl = serverUrl;
      _isLoading = false;
    });
  }

  void _showEditShopAndBillSettingsSheet() {
    final p = _shopProfile;
    final nameCtrl = TextEditingController(text: p?.name ?? _shopName);
    final phoneCtrl = TextEditingController(text: p?.phone ?? _phoneNumber);
    final gstinCtrl = TextEditingController(text: p?.gstin ?? '');
    final addrCtrl = TextEditingController(text: p?.addressLine1 ?? '');
    final cityCtrl = TextEditingController(text: p?.city ?? '');
    final stateCtrl = TextEditingController(text: p?.state ?? '');
    final stateCodeCtrl = TextEditingController(text: p?.stateCode ?? '24');
    final pinCtrl = TextEditingController(text: p?.pincode ?? '');
    final prefixCtrl = TextEditingController(text: p?.invoicePrefix ?? 'INV-');
    final termsCtrl = TextEditingController(
      text: p?.termsAndConditions ?? 'Thank you for shopping with us! Goods once sold will not be taken back without bill.',
    );
    bool isGstRegistered = p?.isGstRegistered ?? true;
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
                    const Text('Dynamic Shop & Bill Settings', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                    IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                  ],
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: nameCtrl,
                  decoration: const InputDecoration(labelText: 'Shop Name (Printed on Bill) *', border: OutlineInputBorder()),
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
                    const SizedBox(width: 10),
                    Expanded(
                      child: TextField(
                        controller: prefixCtrl,
                        decoration: const InputDecoration(labelText: 'Invoice Prefix', hintText: 'INV-', border: OutlineInputBorder()),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                SwitchListTile(
                  contentPadding: EdgeInsets.zero,
                  title: const Text('GST Registered Shop', style: TextStyle(fontWeight: FontWeight.w600)),
                  subtitle: const Text('Print GSTIN & GST tax breakdown on bills'),
                  value: isGstRegistered,
                  onChanged: (v) => setModalState(() => isGstRegistered = v),
                ),
                TextField(
                  controller: gstinCtrl,
                  decoration: const InputDecoration(labelText: 'Shop GSTIN (15 chars)', border: OutlineInputBorder()),
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: addrCtrl,
                  decoration: const InputDecoration(labelText: 'Shop Address Line 1', border: OutlineInputBorder()),
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(child: TextField(controller: cityCtrl, decoration: const InputDecoration(labelText: 'City', border: OutlineInputBorder()))),
                    const SizedBox(width: 8),
                    Expanded(child: TextField(controller: stateCtrl, decoration: const InputDecoration(labelText: 'State', border: OutlineInputBorder()))),
                  ],
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(child: TextField(controller: stateCodeCtrl, decoration: const InputDecoration(labelText: 'GST State Code', hintText: '24', border: OutlineInputBorder()))),
                    const SizedBox(width: 8),
                    Expanded(child: TextField(controller: pinCtrl, decoration: const InputDecoration(labelText: 'Pincode', border: OutlineInputBorder()))),
                  ],
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: termsCtrl,
                  maxLines: 2,
                  decoration: const InputDecoration(
                    labelText: 'Bill Footer / Terms & Conditions',
                    border: OutlineInputBorder(),
                  ),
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
                                const SnackBar(content: Text('Shop name and 10-digit phone are required.'), backgroundColor: AppColors.error),
                              );
                              return;
                            }
                            setModalState(() => isSaving = true);
                            final res = await _shopRepo.updateShopProfile(
                              name: nameCtrl.text,
                              businessType: p?.businessType ?? 1,
                              gstin: gstinCtrl.text,
                              addressLine1: addrCtrl.text,
                              addressLine2: p?.addressLine2,
                              city: cityCtrl.text,
                              state: stateCtrl.text,
                              stateCode: stateCodeCtrl.text,
                              pincode: pinCtrl.text,
                              phone: phoneCtrl.text,
                              email: p?.email,
                              invoicePrefix: prefixCtrl.text,
                              termsAndConditions: termsCtrl.text,
                              isGstRegistered: isGstRegistered,
                            );
                            if (ctx.mounted) Navigator.pop(ctx);
                            if (!mounted) return;
                            if (res.isSuccess) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                const SnackBar(content: Text('Shop & Bill Settings saved! All future bills updated.'), backgroundColor: AppColors.success),
                              );
                              _loadSettings();
                            } else {
                              ScaffoldMessenger.of(context).showSnackBar(
                                SnackBar(content: Text(res.error ?? 'Failed to save'), backgroundColor: AppColors.error),
                              );
                            }
                          },
                    style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary, foregroundColor: Colors.white),
                    child: isSaving
                        ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2))
                        : const Text('Save Shop & Bill Settings', style: TextStyle(fontWeight: FontWeight.bold)),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  void _showServerSettingsDialog() {
    final urlCtrl = TextEditingController(text: _currentServerUrl);

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Backend Server URL'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text('Configure API endpoint for your local network / Wi-Fi:', style: TextStyle(fontSize: 13, color: Colors.grey)),
            const SizedBox(height: 12),
            TextField(
              controller: urlCtrl,
              decoration: const InputDecoration(
                labelText: 'Base URL',
                hintText: 'http://localhost:5242/api/v1',
                border: OutlineInputBorder(),
              ),
            ),
            const SizedBox(height: 12),
            Wrap(
              spacing: 8,
              children: [
                ActionChip(
                  label: const Text('Localhost'),
                  onPressed: () => urlCtrl.text = ApiConstants.localDesktopBaseUrl,
                ),
                ActionChip(
                  label: const Text('Local Wi-Fi'),
                  onPressed: () => urlCtrl.text = ApiConstants.localWifiUrl,
                ),
              ],
            ),
          ],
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
                }
              }
              if (ctx.mounted) Navigator.pop(ctx);
            },
            child: const Text('Save'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.backgroundLight,
      appBar: AppBar(
        title: const Text('Shop Settings & More'),
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _loadSettings),
        ],
      ),
      body: _isLoading
          ? const Center(child: CircularProgressIndicator())
          : ListView(
              children: [
                const SizedBox(height: 12),
                // Dynamic Shop Profile Header
                Container(
                  color: Colors.white,
                  padding: const EdgeInsets.all(16),
                  child: Row(
                    children: [
                      CircleAvatar(
                        radius: 28,
                        backgroundColor: AppColors.primary.withValues(alpha: 0.15),
                        child: const Icon(Icons.storefront, color: AppColors.primary, size: 30),
                      ),
                      const SizedBox(width: 14),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(_shopName, style: const TextStyle(fontSize: 17, fontWeight: FontWeight.bold)),
                            Text(
                              _phoneNumber.isEmpty ? 'Phone: Not set' : 'Phone: +91 $_phoneNumber',
                              style: const TextStyle(color: Colors.grey, fontSize: 13),
                            ),
                            Text('Role: $_userRole', style: const TextStyle(color: AppColors.success, fontSize: 13, fontWeight: FontWeight.bold)),
                          ],
                        ),
                      ),
                      IconButton(
                        icon: const Icon(Icons.edit, color: AppColors.primary),
                        tooltip: 'Edit Shop & Bill Settings',
                        onPressed: _showEditShopAndBillSettingsSheet,
                      ),
                    ],
                  ),
                ),

                const SizedBox(height: 16),
                _buildSectionHeader('SHOP OPERATIONS'),
                _buildTile(Icons.receipt_long, 'All Bills & Invoices', 'See whose bill it is, send on WhatsApp, or cancel', () => context.push('/bills')),
                _buildTile(Icons.analytics_outlined, 'Profit & Loss / GST Reports', 'View accrual P&L and GSTR-1 tax summary', () => context.push('/reports')),
                _buildTile(Icons.book_outlined, 'Khata & Pending Udhar', 'Manage customers, receive payments, send reminders', () => context.go('/customers')),

                const SizedBox(height: 16),
                _buildSectionHeader('DYNAMIC BILL & SHOP CONFIGURATION'),
                _buildTile(
                  Icons.store_mall_directory_outlined,
                  'Edit Shop Profile, GSTIN & Address',
                  _shopProfile?.gstin != null ? 'GSTIN: ${_shopProfile!.gstin}' : 'Tap to configure shop header printed on bills',
                  _showEditShopAndBillSettingsSheet,
                ),
                _buildTile(
                  Icons.receipt_outlined,
                  'Invoice Prefix & Footer Terms',
                  'Prefix: ${_shopProfile?.invoicePrefix ?? "INV-"} • Next #${_shopProfile?.nextInvoiceNumber ?? 1}',
                  _showEditShopAndBillSettingsSheet,
                ),

                const SizedBox(height: 16),
                _buildSectionHeader('NETWORK & CONNECTION'),
                _buildTile(Icons.dns_outlined, 'API Server URL', _currentServerUrl, _showServerSettingsDialog),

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

  Widget _buildTile(IconData icon, String title, String subtitle, VoidCallback onTap) {
    return Container(
      color: Colors.white,
      child: ListTile(
        leading: Icon(icon, color: AppColors.primary),
        title: Text(title, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 15)),
        subtitle: Text(subtitle, style: const TextStyle(fontSize: 13, color: Colors.grey), maxLines: 1, overflow: TextOverflow.ellipsis),
        trailing: const Icon(Icons.chevron_right, color: Colors.grey),
        onTap: onTap,
      ),
    );
  }
}
