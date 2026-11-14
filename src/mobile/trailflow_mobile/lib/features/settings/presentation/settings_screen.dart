import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import '../../../core/theme/app_colors.dart';

class SettingsScreen extends StatelessWidget {
  const SettingsScreen({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.backgroundLight,
      appBar: AppBar(title: const Text('Settings & Profile')),
      body: ListView(
        children: [
          const SizedBox(height: 12),
          // Shop Profile Header
          Container(
            color: Colors.white,
            padding: const EdgeInsets.all(16),
            child: Row(
              children: [
                CircleAvatar(
                  radius: 28,
                  backgroundColor: AppColors.primary.withOpacity(0.15),
                  child: const Icon(Icons.storefront, color: AppColors.primary, size: 30),
                ),
                const SizedBox(width: 16),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: const [
                      Text(
                        'Shreeji Kirana Store',
                        style: TextStyle(fontSize: 17, fontWeight: FontWeight.bold),
                      ),
                      Text('GSTIN: 24AAAAA0000A1Z5', style: TextStyle(color: Colors.grey, fontSize: 13)),
                      Text('Ahmedabad, Gujarat', style: TextStyle(color: Colors.grey, fontSize: 13)),
                    ],
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 16),

          _buildSectionHeader('HARDWARE & BILLING'),
          _buildTile(Icons.print_outlined, 'Thermal Printer Settings', 'Bluetooth & WiFi (58mm / 80mm)', () {}),
          _buildTile(Icons.receipt_outlined, 'Invoice & GST Format', 'Prefix INV-, Non-GST & Tax Invoice', () {}),

          const SizedBox(height: 16),
          _buildSectionHeader('PREFERENCES & LANGUAGE'),
          _buildTile(Icons.translate, 'Application Language', 'English (English / हिन्दी / ગુજરાતી)', () {}),
          _buildTile(Icons.backup_outlined, 'Offline Database & Sync', 'SQLite Outbox Queue: All synced', () {}),

          const SizedBox(height: 16),
          _buildSectionHeader('STAFF & SECURITY'),
          _buildTile(Icons.people_outline, 'Staff & Permissions', 'Owner (Full Access), Cashier, Manager', () {}),
          _buildTile(Icons.security, 'Quick PIN Lock', 'Fast 4-digit terminal unlock enabled', () {}),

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
              onPressed: () => context.go('/login'),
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
        subtitle: Text(subtitle, style: const TextStyle(fontSize: 13, color: Colors.grey)),
        trailing: const Icon(Icons.chevron_right, color: Colors.grey),
        onTap: onTap,
      ),
    );
  }
}

