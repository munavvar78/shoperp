import 'package:flutter/material.dart';
import '../../../core/theme/app_colors.dart';
import '../data/staff_and_expense_repository.dart';

class StaffManagementScreen extends StatefulWidget {
  const StaffManagementScreen({super.key});

  @override
  State<StaffManagementScreen> createState() => _StaffManagementScreenState();
}

class _StaffManagementScreenState extends State<StaffManagementScreen> {
  final _repo = StaffAndExpenseRepository();
  List<StaffMemberModel> _staff = [];
  String? _error;
  bool _isLoading = true;

  @override
  void initState() {
    super.initState();
    _loadStaff();
  }

  Future<void> _loadStaff() async {
    setState(() {
      _isLoading = true;
      _error = null;
    });
    final res = await _repo.getStaff();
    if (!mounted) return;
    setState(() {
      _staff = res.items;
      _error = res.error;
      _isLoading = false;
    });
  }

  void _showAddStaffSheet() {
    final nameCtrl = TextEditingController();
    final phoneCtrl = TextEditingController();
    int role = 3; // Cashier
    bool isSaving = false;

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (modalCtx, setModalState) => Padding(
          padding: EdgeInsets.only(
            left: 20,
            right: 20,
            top: 18,
            bottom: MediaQuery.of(modalCtx).viewInsets.bottom + 20,
          ),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const Text('Add Staff Member', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                  IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                ],
              ),
              const SizedBox(height: 10),
              TextField(
                controller: nameCtrl,
                decoration: const InputDecoration(
                  labelText: 'Full Name *',
                  hintText: 'e.g., Suresh Cashier',
                  border: OutlineInputBorder(),
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: phoneCtrl,
                keyboardType: TextInputType.phone,
                decoration: const InputDecoration(
                  labelText: 'Mobile Number *',
                  hintText: '10-digit mobile number',
                  border: OutlineInputBorder(),
                ),
              ),
              const SizedBox(height: 10),
              DropdownButtonFormField<int>(
                value: role,
                decoration: const InputDecoration(
                  labelText: 'Shop Role',
                  border: OutlineInputBorder(),
                ),
                items: const [
                  DropdownMenuItem(value: 2, child: Text('Manager (Reports + Settings + Billing)')),
                  DropdownMenuItem(value: 3, child: Text('Cashier (POS Billing & Udhar)')),
                  DropdownMenuItem(value: 4, child: Text('Inventory Manager (Stock & Products)')),
                  DropdownMenuItem(value: 1, child: Text('Owner (Full Control)')),
                ],
                onChanged: (v) => setModalState(() => role = v ?? 3),
              ),
              const SizedBox(height: 16),
              SizedBox(
                height: 46,
                child: ElevatedButton(
                  onPressed: isSaving
                      ? null
                      : () async {
                          if (nameCtrl.text.trim().isEmpty || phoneCtrl.text.trim().length < 10) {
                            ScaffoldMessenger.of(context).showSnackBar(
                              const SnackBar(
                                content: Text('Enter staff name and 10-digit mobile number.'),
                                backgroundColor: AppColors.error,
                              ),
                            );
                            return;
                          }
                          setModalState(() => isSaving = true);
                          final res = await _repo.inviteStaff(
                            fullName: nameCtrl.text,
                            phoneNumber: phoneCtrl.text,
                            role: role,
                          );
                          if (ctx.mounted) Navigator.pop(ctx);
                          if (!mounted) return;
                          ScaffoldMessenger.of(context).showSnackBar(
                            SnackBar(
                              content: Text(res.isSuccess ? 'Staff member added!' : (res.error ?? 'Failed')),
                              backgroundColor: res.isSuccess ? AppColors.success : AppColors.error,
                            ),
                          );
                          if (res.isSuccess) _loadStaff();
                        },
                  style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary, foregroundColor: Colors.white),
                  child: isSaving
                      ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2))
                      : const Text('Add Staff Member', style: TextStyle(fontWeight: FontWeight.bold)),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  void _showSetPinDialog(StaffMemberModel member) {
    final pinCtrl = TextEditingController();
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text('Set 4-Digit Quick PIN\n${member.fullName}', style: const TextStyle(fontSize: 16)),
        content: TextField(
          controller: pinCtrl,
          keyboardType: TextInputType.number,
          maxLength: 4,
          obscureText: true,
          decoration: const InputDecoration(
            labelText: '4-Digit Terminal PIN',
            hintText: 'e.g., 1234',
            border: OutlineInputBorder(),
          ),
        ),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
          ElevatedButton(
            onPressed: () async {
              final pin = pinCtrl.text.trim();
              if (pin.length != 4 || int.tryParse(pin) == null) {
                ScaffoldMessenger.of(context).showSnackBar(
                  const SnackBar(content: Text('Enter exactly 4 numeric digits.'), backgroundColor: AppColors.error),
                );
                return;
              }
              Navigator.pop(ctx);
              final res = await _repo.setQuickPin(userId: member.userId, quickPin: pin);
              if (!mounted) return;
              ScaffoldMessenger.of(context).showSnackBar(
                SnackBar(
                  content: Text(res.isSuccess ? 'Quick PIN saved for ${member.fullName}!' : (res.error ?? 'Failed')),
                  backgroundColor: res.isSuccess ? AppColors.success : AppColors.error,
                ),
              );
              if (res.isSuccess) _loadStaff();
            },
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary, foregroundColor: Colors.white),
            child: const Text('Save PIN'),
          ),
        ],
      ),
    );
  }

  void _showEditRoleDialog(StaffMemberModel member) {
    int selectedRole = member.role;
    bool isActive = member.isActive;
    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (dCtx, setDialogState) => AlertDialog(
          title: Text('Manage ${member.fullName}', style: const TextStyle(fontSize: 16)),
          content: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              DropdownButtonFormField<int>(
                value: selectedRole,
                decoration: const InputDecoration(labelText: 'Role', border: OutlineInputBorder()),
                items: const [
                  DropdownMenuItem(value: 1, child: Text('Owner')),
                  DropdownMenuItem(value: 2, child: Text('Manager')),
                  DropdownMenuItem(value: 3, child: Text('Cashier')),
                  DropdownMenuItem(value: 4, child: Text('Inventory Manager')),
                ],
                onChanged: (v) => setDialogState(() => selectedRole = v ?? member.role),
              ),
              const SizedBox(height: 8),
              SwitchListTile(
                contentPadding: EdgeInsets.zero,
                title: const Text('Active Account'),
                value: isActive,
                onChanged: (v) => setDialogState(() => isActive = v),
              ),
            ],
          ),
          actions: [
            TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
            ElevatedButton(
              onPressed: () async {
                Navigator.pop(ctx);
                final res = await _repo.updateStaffRole(
                  userId: member.userId,
                  role: selectedRole,
                  isActive: isActive,
                );
                if (!mounted) return;
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(
                    content: Text(res.isSuccess ? 'Staff updated!' : (res.error ?? 'Update failed')),
                    backgroundColor: res.isSuccess ? AppColors.success : AppColors.error,
                  ),
                );
                if (res.isSuccess) _loadStaff();
              },
              style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary, foregroundColor: Colors.white),
              child: const Text('Save'),
            ),
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Staff, Roles & Quick PIN'),
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _loadStaff),
        ],
      ),
      body: _isLoading
          ? const Center(child: CircularProgressIndicator())
          : _error != null
              ? Center(
                  child: Padding(
                    padding: const EdgeInsets.all(24),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                        const Icon(Icons.lock_outline, size: 52, color: AppColors.error),
                        const SizedBox(height: 12),
                        Text(_error!, textAlign: TextAlign.center),
                        const SizedBox(height: 12),
                        ElevatedButton(onPressed: _loadStaff, child: const Text('Retry')),
                      ],
                    ),
                  ),
                )
              : RefreshIndicator(
                  onRefresh: _loadStaff,
                  child: ListView.separated(
                    padding: const EdgeInsets.fromLTRB(12, 12, 12, 84),
                    itemCount: _staff.length,
                    separatorBuilder: (_, __) => const SizedBox(height: 8),
                    itemBuilder: (_, idx) {
                      final s = _staff[idx];
                      return Card(
                        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
                        child: Padding(
                          padding: const EdgeInsets.all(12),
                          child: Column(
                            children: [
                              Row(
                                children: [
                                  CircleAvatar(
                                    backgroundColor: s.isActive
                                        ? AppColors.primary.withValues(alpha: 0.12)
                                        : Colors.grey.shade200,
                                    child: Text(
                                      s.fullName.isNotEmpty ? s.fullName[0].toUpperCase() : 'S',
                                      style: TextStyle(
                                        fontWeight: FontWeight.bold,
                                        color: s.isActive ? AppColors.primary : Colors.grey,
                                      ),
                                    ),
                                  ),
                                  const SizedBox(width: 12),
                                  Expanded(
                                    child: Column(
                                      crossAxisAlignment: CrossAxisAlignment.start,
                                      children: [
                                        Text(s.fullName, style: const TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
                                        Text(s.phoneNumber, style: const TextStyle(fontSize: 12, color: Colors.grey)),
                                      ],
                                    ),
                                  ),
                                  Column(
                                    crossAxisAlignment: CrossAxisAlignment.end,
                                    children: [
                                      Chip(
                                        visualDensity: VisualDensity.compact,
                                        label: Text(s.roleLabel, style: const TextStyle(fontSize: 11, fontWeight: FontWeight.bold)),
                                      ),
                                      Text(
                                        s.isActive ? (s.hasQuickPin ? 'PIN Set' : 'No PIN') : 'Inactive',
                                        style: TextStyle(
                                          fontSize: 11,
                                          color: s.isActive ? (s.hasQuickPin ? AppColors.success : Colors.orange) : AppColors.error,
                                          fontWeight: FontWeight.w600,
                                        ),
                                      ),
                                    ],
                                  ),
                                ],
                              ),
                              const Divider(height: 14),
                              Row(
                                mainAxisAlignment: MainAxisAlignment.end,
                                children: [
                                  TextButton.icon(
                                    icon: const Icon(Icons.pin_outlined, size: 16),
                                    label: Text(s.hasQuickPin ? 'Change PIN' : 'Set Quick PIN'),
                                    onPressed: () => _showSetPinDialog(s),
                                  ),
                                  const SizedBox(width: 8),
                                  OutlinedButton.icon(
                                    icon: const Icon(Icons.manage_accounts_outlined, size: 16),
                                    label: const Text('Role / Status'),
                                    onPressed: () => _showEditRoleDialog(s),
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
      floatingActionButton: FloatingActionButton.extended(
        onPressed: _showAddStaffSheet,
        backgroundColor: AppColors.primary,
        icon: const Icon(Icons.person_add, color: Colors.white),
        label: const Text('Add Staff', style: TextStyle(color: Colors.white, fontWeight: FontWeight.bold)),
      ),
    );
  }
}

