import 'package:flutter_test/flutter_test.dart';
import 'package:trailflow_mobile/main.dart';

void main() {
  testWidgets('TrailFlowApp basic pump test', (WidgetTester tester) async {
    await tester.pumpWidget(const TrailFlowApp());
    expect(find.byType(TrailFlowApp), findsOneWidget);
  });
}
