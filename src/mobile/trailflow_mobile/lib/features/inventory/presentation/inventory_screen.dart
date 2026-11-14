import 'package:flutter/material.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';

class InventoryScreen extends StatelessWidget {
  const InventoryScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final sampleProducts = [
      {'name': 'Tata Salt 1kg', 'stock': 120.0, 'unit': 'pcs', 'price': 28.0, 'low': false},
      {'name': 'Aashirvaad Atta 5kg', 'stock': 4.0, 'unit': 'pcs', 'price': 245.0, 'low': true},
      {'name': 'Amul Butter 500g', 'stock': 3.0, 'unit': 'pcs', 'price': 275.0, 'low': true},
      {'name': 'Basmati Rice Premium', 'stock': 45.5, 'unit': 'kg', 'price': 110.0, 'low': false},
      {'name': 'Fortune Sunflower Oil 1L', 'stock': 18.0, 'unit': 'pcs', 'price': 160.0, 'low': false},
    ];

    return Scaffold(
      backgroundColor: AppColors.backgroundLight,
      appBar: AppBar(
        title: const Text('Inventory & Stock'),
        actions: [
          IconButton(icon: const Icon(Icons.filter_list), onPressed: () {}),
          IconButton(icon: const Icon(Icons.add), onPressed: () {}),
        ],
      ),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.all(12.0),
            child: TextField(
              decoration: InputDecoration(
                hintText: 'Search stock...',
                prefixIcon: const Icon(Icons.search),
                suffixIcon: IconButton(icon: const Icon(Icons.qr_code_scanner), onPressed: () {}),
              ),
            ),
          ),
          Expanded(
            child: ListView.separated(
              padding: const EdgeInsets.symmetric(horizontal: 12),
              itemCount: sampleProducts.length,
              separatorBuilder: (_, __) => const SizedBox(height: 8),
              itemBuilder: (context, index) {
                final p = sampleProducts[index];
                final isLow = p['low'] as bool;

                return Card(
                  child: ListTile(
                    title: Text(p['name'] as String, style: const TextStyle(fontWeight: FontWeight.bold)),
                    subtitle: Text('Selling Price: ${CurrencyFormatter.format(p['price'] as double)}'),
                    trailing: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      crossAxisAlignment: CrossAxisAlignment.end,
                      children: [
                        Text(
                          CurrencyFormatter.formatQuantity(p['stock'] as double, p['unit'] as String),
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                            color: isLow ? AppColors.error : AppColors.success,
                          ),
                        ),
                        if (isLow)
                          Container(
                            padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                            decoration: BoxDecoration(
                              color: Colors.red.shade50,
                              borderRadius: BorderRadius.circular(4),
                              border: Border.all(color: Colors.red.shade200),
                            ),
                            child: const Text('Low Stock', style: TextStyle(fontSize: 10, color: AppColors.error, fontWeight: FontWeight.bold)),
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
      floatingActionButton: FloatingActionButton.extended(
        onPressed: () {},
        backgroundColor: AppColors.primary,
        icon: const Icon(Icons.add, color: Colors.white),
        label: const Text('Add Product', style: TextStyle(color: Colors.white, fontWeight: FontWeight.bold)),
      ),
    );
  }
}

