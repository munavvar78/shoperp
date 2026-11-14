import 'package:flutter_test/flutter_test.dart';
import 'package:trailflow_mobile/core/utils/currency_formatter.dart';

void main() {
  group('CurrencyFormatter (Indian Numbering Format)', () {
    test('format formats amount to INR currency with 2 decimal places', () {
      final formatted = CurrencyFormatter.format(123456.78);
      // Depending on OS locale grouping, should contain ₹ and 1,23,456.78
      expect(formatted, contains('₹'));
      expect(formatted, contains('1,23,456.78'));
    });

    test('formatQuantity formats integer quantity cleanly without trailing zeroes', () {
      final formatted = CurrencyFormatter.formatQuantity(5.0, 'kg');
      expect(formatted, equals('5 kg'));
    });

    test('formatQuantity formats decimal quantity accurately', () {
      final formatted = CurrencyFormatter.formatQuantity(2.5, 'kg');
      expect(formatted, equals('2.5 kg'));
    });
  });
}

