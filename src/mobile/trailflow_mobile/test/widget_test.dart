import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:trailflow_mobile/core/constants/api_constants.dart';
import 'package:trailflow_mobile/core/settings/app_settings_provider.dart';
import 'package:trailflow_mobile/core/theme/app_theme.dart';
import 'package:trailflow_mobile/features/billing/data/billing_repository.dart';
import 'package:trailflow_mobile/features/products/data/product_repository.dart';
import 'package:trailflow_mobile/main.dart';
import 'package:trailflow_mobile/shared/widgets/upi_qr_widget.dart';

void main() {
  testWidgets('TrailFlowApp basic pump test', (WidgetTester tester) async {
    await tester.pumpWidget(
      const ProviderScope(
        child: TrailFlowApp(),
      ),
    );
    expect(find.byType(TrailFlowApp), findsOneWidget);
  });

  test('buildNpciUpiUri generates valid NPCI URI with and without amount', () {
    final withAmount = buildNpciUpiUri(
      upiId: 'shreeji@okaxis',
      payeeName: 'Shreeji Kirana',
      amount: 250.5,
      note: 'Udhar Ramesh',
    );
    expect(withAmount, contains('upi://pay?'));
    expect(withAmount, contains('pa=shreeji%40okaxis'));
    expect(withAmount, contains('am=250.50'));
    expect(withAmount, contains('cu=INR'));
    expect(withAmount, contains('tn=Udhar+Ramesh'));

    final openAmount = buildNpciUpiUri(
      upiId: 'shreeji@okaxis',
      payeeName: 'Shreeji Kirana',
    );
    expect(openAmount, isNot(contains('am=')));
  });

  test('ApiConstants.healthUrlFor resolves health endpoint cleanly', () {
    expect(
      ApiConstants.healthUrlFor('http://192.168.5.154:5242/api/v1'),
      'http://192.168.5.154:5242/api/health',
    );
    expect(
      ApiConstants.healthUrlFor('https://shop.example.com/api/v1/'),
      'https://shop.example.com/api/health',
    );
  });

  test('AppSettingsState maps locale and theme labels accurately', () {
    const hiState = AppSettingsState(localeCode: 'hi', themeMode: ThemeMode.dark);
    expect(hiState.locale, const Locale('hi', 'IN'));
    expect(hiState.languageLabel, 'हिंदी (Hindi)');
    expect(hiState.themeModeLabel, 'Dark Mode');

    const guState = AppSettingsState(localeCode: 'gu', receiptPaperWidth: '80mm');
    expect(guState.locale, const Locale('gu', 'IN'));
    expect(guState.receiptPaperWidth, '80mm');
  });

  testWidgets('UpiQrCard renders dynamic QR and setup prompt appropriately', (WidgetTester tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: Scaffold(
          body: UpiQrCard(
            upiId: 'shreeji@okaxis',
            payeeName: 'Shreeji Kirana',
            amount: 500,
          ),
        ),
      ),
    );
    expect(find.byType(QrMatrixView), findsOneWidget);
    expect(find.text('shreeji@okaxis'), findsOneWidget);

    await tester.pumpWidget(
      const MaterialApp(
        home: Scaffold(
          body: UpiQrCard(
            upiId: null,
            payeeName: 'Shreeji Kirana',
          ),
        ),
      ),
    );
    expect(find.text('UPI QR Not Configured Yet'), findsOneWidget);
  });

  testWidgets('Long UPI ID renders without overflow in narrow Dark Mode container', (WidgetTester tester) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.darkTheme,
        home: const Scaffold(
          body: Center(
            child: SizedBox(
              width: 260,
              child: UpiQrCard(
                upiId: 'munavvarpopatiya777-1@okhdfcbank',
                payeeName: 'Shreeji Kirana & General Store',
                amount: 315,
              ),
            ),
          ),
        ),
      ),
    );
    expect(find.text('munavvarpopatiya777-1@okhdfcbank'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  test('CheckoutItem calculates exact fractional totals and detects loose units', () {
    final rice = CheckoutItem(
      productId: 'p1',
      productName: 'Basmati Rice',
      quantity: 0.5,
      unitPrice: 110.0,
      taxRate: 5.0,
      unitSymbol: 'kg',
    );
    expect(rice.isLooseUnit, isTrue);
    expect(rice.gross, closeTo(55.0, 0.001));
    expect(rice.taxAmount, closeTo(2.75, 0.001));
    expect(rice.lineTotal, closeTo(57.75, 0.001));

    final oil = CheckoutItem(
      productId: 'p2',
      productName: 'Sunflower Oil',
      quantity: 0.25,
      unitPrice: 160.0,
      unitSymbol: 'L',
    );
    expect(oil.isLooseUnit, isTrue);
    expect(oil.lineTotal, closeTo(40.0, 0.001));

    final biscuit = CheckoutItem(
      productId: 'p3',
      productName: 'Parle-G',
      quantity: 2,
      unitPrice: 10.0,
      unitSymbol: 'pkt',
    );
    expect(biscuit.isLooseUnit, isFalse);
    expect(biscuit.lineTotal, closeTo(20.0, 0.001));
  });

  test('ProductModel parses unitId and unitSymbol cleanly', () {
    final p = ProductModel.fromJson({
      'id': 'prod-1',
      'name': 'Sugar',
      'barcode': '123',
      'sku': 'SUG',
      'sellingPrice': 48,
      'purchasePrice': 42,
      'mrp': 50,
      'currentStock': 12.5,
      'minStockAlertLevel': 2.5,
      'unitId': 'unit-kg-id',
      'unitSymbol': 'kg',
    });
    expect(p.unitId, 'unit-kg-id');
    expect(p.unitSymbol, 'kg');
    expect(p.isLooseUnit, isTrue);
    expect(p.currentStock, 12.5);
  });
}
