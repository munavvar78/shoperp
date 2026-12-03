import 'package:intl/intl.dart';

class CurrencyFormatter {
  static final NumberFormat _inrFormatter = NumberFormat.currency(
    locale: 'en_IN',
    symbol: '₹',
    decimalDigits: 2,
  );

  static final NumberFormat _inrCompactFormatter = NumberFormat.currency(
    locale: 'en_IN',
    symbol: '₹',
    decimalDigits: 0,
  );

  static String format(double amount) {
    return _inrFormatter.format(amount);
  }

  static String formatCompact(double amount) {
    if (amount % 1 == 0) {
      return _inrCompactFormatter.format(amount);
    }
    return _inrFormatter.format(amount);
  }

  static String formatQuantity(double quantity, String unitSymbol) {
    if (quantity % 1 == 0) {
      return '${quantity.toInt()} $unitSymbol';
    }
    final trimmed = quantity.toStringAsFixed(3).replaceFirst(RegExp(r'\.?0+$'), '');
    return '$trimmed $unitSymbol';
  }
}

