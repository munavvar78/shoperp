import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/utils/currency_formatter.dart';
import '../data/staff_and_expense_repository.dart';

class ExpensesScreen extends StatefulWidget {
  const ExpensesScreen({super.key});

  @override
  State<ExpensesScreen> createState() => _ExpensesScreenState();
}

class _ExpensesScreenState extends State<ExpensesScreen> {
  final _repo = StaffAndExpenseRepository();
  List<ExpenseItemModel> _expenses = [];
  List<ExpenseCategoryModel> _categories = [];
  String? _error;
  bool _isLoading = true;

  double get _totalExpenses => _expenses.fold(0.0, (sum, e) => sum + e.amount);

  @override
  void initState() {
    super.initState();
    _loadData();
  }

  Future<void> _loadData() async {
    setState(() {
      _isLoading = true;
      _error = null;
    });
    final results = await Future.wait([
      _repo.getExpenses(),
      _repo.getExpenseCategories(),
    ]);
    if (!mounted) return;
    final expRes = results[0] as ({List<ExpenseItemModel> items, String? error});
    final catRes = results[1] as ({List<ExpenseCategoryModel> items, String? error});
    setState(() {
      _expenses = expRes.items;
      _categories = catRes.items;
      _error = expRes.error ?? catRes.error;
      _isLoading = false;
    });
  }

  void _showAddExpenseSheet() {
    final titleCtrl = TextEditingController();
    final amountCtrl = TextEditingController();
    final descCtrl = TextEditingController();
    final newCatCtrl = TextEditingController();
    String? selectedCategoryId = _categories.isNotEmpty ? _categories.first.id : null;
    int paymentMode = 1; // 1=Cash, 2=UPI, 3=Card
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
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    const Text('Record Shop Expense', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
                    IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(ctx)),
                  ],
                ),
                const SizedBox(height: 10),
                if (_categories.isNotEmpty)
                  DropdownButtonFormField<String>(
                    value: selectedCategoryId,
                    decoration: const InputDecoration(
                      labelText: 'Expense Category *',
                      border: OutlineInputBorder(),
                    ),
                    items: _categories
                        .map((c) => DropdownMenuItem(value: c.id, child: Text(c.name)))
                        .toList(),
                    onChanged: (v) => setModalState(() => selectedCategoryId = v),
                  ),
                const SizedBox(height: 8),
                Row(
                  children: [
                    Expanded(
                      child: TextField(
                        controller: newCatCtrl,
                        decoration: const InputDecoration(
                          labelText: 'Or Create New Category',
                          hintText: 'e.g., Electricity, Rent, Tea',
                          border: OutlineInputBorder(),
                          isDense: true,
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    OutlinedButton(
                      onPressed: () async {
                        final catName = newCatCtrl.text.trim();
                        if (catName.isEmpty) return;
                        final created = await _repo.createExpenseCategory(catName);
                        if (created.isSuccess && created.id != null) {
                          newCatCtrl.clear();
                          final refreshed = await _repo.getExpenseCategories();
                          setModalState(() {
                            _categories = refreshed.items;
                            selectedCategoryId = created.id;
                          });
                        }
                      },
                      child: const Text('Add'),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: titleCtrl,
                  decoration: const InputDecoration(
                    labelText: 'Expense Title *',
                    hintText: 'e.g., Monthly Shop Electricity Bill',
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: amountCtrl,
                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                  decoration: const InputDecoration(
                    labelText: 'Amount (₹) *',
                    prefixIcon: Icon(Icons.currency_rupee),
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    ChoiceChip(
                      label: const Text('CASH'),
                      selected: paymentMode == 1,
                      onSelected: (_) => setModalState(() => paymentMode = 1),
                    ),
                    const SizedBox(width: 8),
                    ChoiceChip(
                      label: const Text('UPI'),
                      selected: paymentMode == 2,
                      onSelected: (_) => setModalState(() => paymentMode = 2),
                    ),
                    const SizedBox(width: 8),
                    ChoiceChip(
                      label: const Text('CARD'),
                      selected: paymentMode == 3,
                      onSelected: (_) => setModalState(() => paymentMode = 3),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: descCtrl,
                  decoration: const InputDecoration(
                    labelText: 'Notes (optional)',
                    border: OutlineInputBorder(),
                  ),
                ),
                const SizedBox(height: 16),
                SizedBox(
                  height: 46,
                  child: ElevatedButton(
                    onPressed: isSaving
                        ? null
                        : () async {
                            final title = titleCtrl.text.trim();
                            final amt = double.tryParse(amountCtrl.text.trim()) ?? 0;
                            if (title.isEmpty || amt <= 0) {
                              ScaffoldMessenger.of(context).showSnackBar(
                                const SnackBar(
                                  content: Text('Enter a valid expense title and amount > 0.'),
                                  backgroundColor: AppColors.error,
                                ),
                              );
                              return;
                            }
                            setModalState(() => isSaving = true);
                            String? catId = selectedCategoryId;
                            if (catId == null) {
                              final created = await _repo.createExpenseCategory(
                                newCatCtrl.text.trim().isNotEmpty ? newCatCtrl.text.trim() : 'General',
                              );
                              catId = created.id;
                            }
                            if (catId == null) {
                              setModalState(() => isSaving = false);
                              return;
                            }
                            final res = await _repo.createExpense(
                              categoryId: catId,
                              title: title,
                              amount: amt,
                              paymentMode: paymentMode,
                              description: descCtrl.text,
                            );
                            if (ctx.mounted) Navigator.pop(ctx);
                            if (!mounted) return;
                            ScaffoldMessenger.of(context).showSnackBar(
                              SnackBar(
                                content: Text(res.isSuccess ? 'Expense recorded! P&L updated.' : (res.error ?? 'Failed')),
                                backgroundColor: res.isSuccess ? AppColors.success : AppColors.error,
                              ),
                            );
                            if (res.isSuccess) _loadData();
                          },
                    style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary, foregroundColor: Colors.white),
                    child: isSaving
                        ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2))
                        : const Text('Save Expense', style: TextStyle(fontWeight: FontWeight.bold)),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Shop Expenses'),
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _loadData),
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
                        const Icon(Icons.error_outline, size: 52, color: AppColors.error),
                        const SizedBox(height: 12),
                        Text(_error!, textAlign: TextAlign.center),
                        const SizedBox(height: 12),
                        ElevatedButton(onPressed: _loadData, child: const Text('Retry')),
                      ],
                    ),
                  ),
                )
              : Column(
                  children: [
                    Container(
                      width: double.infinity,
                      margin: const EdgeInsets.all(12),
                      padding: const EdgeInsets.all(16),
                      decoration: BoxDecoration(
                        color: AppColors.primary,
                        borderRadius: BorderRadius.circular(14),
                      ),
                      child: Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const Text('TOTAL RECORDED EXPENSES', style: TextStyle(color: Colors.white70, fontSize: 11, fontWeight: FontWeight.bold)),
                              const SizedBox(height: 4),
                              Text(
                                CurrencyFormatter.format(_totalExpenses),
                                style: const TextStyle(color: Colors.white, fontSize: 24, fontWeight: FontWeight.bold),
                              ),
                            ],
                          ),
                          Text(
                            '${_expenses.length} entries',
                            style: const TextStyle(color: Colors.white70, fontWeight: FontWeight.w600),
                          ),
                        ],
                      ),
                    ),
                    Expanded(
                      child: _expenses.isEmpty
                          ? const Center(child: Text('No expenses recorded yet. Tap + Add Expense.', style: TextStyle(color: Colors.grey)))
                          : RefreshIndicator(
                              onRefresh: _loadData,
                              child: ListView.separated(
                                padding: const EdgeInsets.fromLTRB(12, 4, 12, 84),
                                itemCount: _expenses.length,
                                separatorBuilder: (_, __) => const SizedBox(height: 8),
                                itemBuilder: (_, idx) {
                                  final e = _expenses[idx];
                                  return Card(
                                    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
                                    child: ListTile(
                                      leading: CircleAvatar(
                                        backgroundColor: Colors.red.shade50,
                                        child: const Icon(Icons.receipt_outlined, color: AppColors.error),
                                      ),
                                      title: Text(e.title, style: const TextStyle(fontWeight: FontWeight.bold)),
                                      subtitle: Text(
                                        '${e.categoryName} • ${e.paymentMode} • ${DateFormat('dd MMM yyyy').format(e.expenseDate.toLocal())}',
                                        style: const TextStyle(fontSize: 12),
                                      ),
                                      trailing: Text(
                                        '-${CurrencyFormatter.format(e.amount)}',
                                        style: const TextStyle(
                                          fontWeight: FontWeight.bold,
                                          color: AppColors.error,
                                          fontSize: 15,
                                        ),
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
        onPressed: _showAddExpenseSheet,
        backgroundColor: AppColors.primary,
        icon: const Icon(Icons.add, color: Colors.white),
        label: const Text('Add Expense', style: TextStyle(color: Colors.white, fontWeight: FontWeight.bold)),
      ),
    );
  }
}

