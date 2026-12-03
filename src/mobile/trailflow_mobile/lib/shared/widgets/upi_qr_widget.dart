import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:qr/qr.dart';
import '../../core/theme/app_colors.dart';
import '../../core/utils/currency_formatter.dart';

/// Builds a standards-compliant NPCI UPI payment URI (`upi://pay?...`).
String buildNpciUpiUri({
  required String upiId,
  required String payeeName,
  double? amount,
  String? note,
}) {
  final params = <String, String>{
    'pa': upiId.trim(),
    'pn': payeeName.trim().isEmpty ? 'TrailFlow Store' : payeeName.trim(),
    'cu': 'INR',
  };
  if (amount != null && amount > 0) {
    params['am'] = amount.toStringAsFixed(2);
  }
  if (note != null && note.trim().isNotEmpty) {
    params['tn'] = note.trim();
  }
  return Uri(scheme: 'upi', host: 'pay', queryParameters: params).toString();
}

/// Pure-Dart Canvas QR Code Renderer backed by `package:qr/qr.dart`.
/// Always keeps a high-contrast white quiet-zone around dark modules so phone
/// cameras scan reliably in both Light Mode and Dark Mode.
class QrMatrixView extends StatelessWidget {
  final String data;
  final double size;
  final Color foregroundColor;
  final Color backgroundColor;

  const QrMatrixView({
    super.key,
    required this.data,
    this.size = 200,
    this.foregroundColor = Colors.black,
    this.backgroundColor = Colors.white,
  });

  @override
  Widget build(BuildContext context) {
    final qrCode = QrCode.fromData(
      data: data,
      errorCorrectLevel: QrErrorCorrectLevel.M,
    );
    final qrImage = QrImage(qrCode);

    return Container(
      width: size,
      height: size,
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: backgroundColor,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: Colors.grey.shade300),
      ),
      child: CustomPaint(
        painter: _QrMatrixPainter(
          qrImage: qrImage,
          foregroundColor: foregroundColor,
        ),
      ),
    );
  }
}

class _QrMatrixPainter extends CustomPainter {
  final QrImage qrImage;
  final Color foregroundColor;

  _QrMatrixPainter({
    required this.qrImage,
    required this.foregroundColor,
  });

  @override
  void paint(Canvas canvas, Size size) {
    final moduleCount = qrImage.moduleCount;
    if (moduleCount <= 0) return;

    final paint = Paint()
      ..color = foregroundColor
      ..style = PaintingStyle.fill;

    final cellSize = size.width / moduleCount;
    for (int row = 0; row < moduleCount; row++) {
      for (int col = 0; col < moduleCount; col++) {
        if (qrImage.isDark(row, col)) {
          canvas.drawRect(
            Rect.fromLTWH(
              col * cellSize,
              row * cellSize,
              cellSize + 0.35,
              cellSize + 0.35,
            ),
            paint,
          );
        }
      }
    }
  }

  @override
  bool shouldRepaint(covariant _QrMatrixPainter oldDelegate) =>
      oldDelegate.qrImage != qrImage ||
      oldDelegate.foregroundColor != foregroundColor;
}

/// Interactive UPI QR Card supporting BOTH:
/// 1) Dynamic amount-embedded NPCI QR (from Shop's UPI ID)
/// 2) Uploaded Store QR Image (PhonePe / GPay / Paytm / BharatPe standee)
/// Handles arbitrarily long UPI IDs cleanly without horizontal overflow and
/// adapts cleanly to Light Mode and Dark Mode.
class UpiQrCard extends StatefulWidget {
  final String? upiId;
  final String payeeName;
  final String? uploadedQrUrl;
  final String preferredQrMode; // 'Dynamic' | 'Uploaded'
  final double? amount;
  final String? note;
  final double qrSize;
  final VoidCallback? onConfigureTap;

  const UpiQrCard({
    super.key,
    required this.upiId,
    required this.payeeName,
    this.uploadedQrUrl,
    this.preferredQrMode = 'Dynamic',
    this.amount,
    this.note,
    this.qrSize = 190,
    this.onConfigureTap,
  });

  @override
  State<UpiQrCard> createState() => _UpiQrCardState();
}

class _UpiQrCardState extends State<UpiQrCard> {
  late bool _showUploaded;

  bool get _hasDynamic => widget.upiId != null && widget.upiId!.trim().isNotEmpty;
  bool get _hasUploaded =>
      widget.uploadedQrUrl != null && widget.uploadedQrUrl!.trim().isNotEmpty;

  @override
  void initState() {
    super.initState();
    _syncDefaultMode();
  }

  @override
  void didUpdateWidget(covariant UpiQrCard oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.preferredQrMode != widget.preferredQrMode ||
        oldWidget.upiId != widget.upiId ||
        oldWidget.uploadedQrUrl != widget.uploadedQrUrl) {
      _syncDefaultMode();
    }
  }

  void _syncDefaultMode() {
    if (widget.preferredQrMode == 'Uploaded' && _hasUploaded) {
      _showUploaded = true;
    } else if (_hasDynamic) {
      _showUploaded = false;
    } else {
      _showUploaded = _hasUploaded;
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final cs = theme.colorScheme;
    final isDark = theme.brightness == Brightness.dark;

    if (!_hasDynamic && !_hasUploaded) {
      return Container(
        width: double.infinity,
        padding: const EdgeInsets.all(16),
        decoration: BoxDecoration(
          color: AppColors.secondary.withValues(alpha: isDark ? 0.16 : 0.08),
          borderRadius: BorderRadius.circular(14),
          border: Border.all(color: AppColors.secondary.withValues(alpha: 0.35)),
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.qr_code_2, size: 42, color: AppColors.secondary),
            const SizedBox(height: 8),
            Text(
              'UPI QR Not Configured Yet',
              style: TextStyle(fontWeight: FontWeight.bold, fontSize: 15, color: cs.onSurface),
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: 4),
            Text(
              'Set your UPI ID or upload your PhonePe / GPay / BharatPe QR photo in Settings to accept instant QR payments.',
              textAlign: TextAlign.center,
              style: TextStyle(fontSize: 12, color: cs.onSurfaceVariant),
            ),
            if (widget.onConfigureTap != null) ...[
              const SizedBox(height: 12),
              ElevatedButton.icon(
                onPressed: widget.onConfigureTap,
                icon: const Icon(Icons.settings, size: 16),
                label: const Text('Setup UPI QR Now'),
              ),
            ],
          ],
        ),
      );
    }

    final upiUri = _hasDynamic
        ? buildNpciUpiUri(
            upiId: widget.upiId!,
            payeeName: widget.payeeName,
            amount: widget.amount,
            note: widget.note,
          )
        : null;

    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: cs.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: cs.primary.withValues(alpha: 0.3)),
      ),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Icon(Icons.storefront_rounded, color: cs.primary, size: 18),
              const SizedBox(width: 6),
              Flexible(
                child: Text(
                  widget.payeeName,
                  style: TextStyle(
                    fontWeight: FontWeight.bold,
                    fontSize: 15,
                    color: cs.onSurface,
                  ),
                  maxLines: 2,
                  textAlign: TextAlign.center,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
            ],
          ),
          if (widget.amount != null && widget.amount! > 0) ...[
            const SizedBox(height: 8),
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 5),
              decoration: BoxDecoration(
                color: cs.primary.withValues(alpha: isDark ? 0.22 : 0.1),
                borderRadius: BorderRadius.circular(20),
              ),
              child: Text(
                'Scan & Pay ${CurrencyFormatter.format(widget.amount!)}',
                style: TextStyle(
                  fontWeight: FontWeight.bold,
                  fontSize: 15,
                  color: cs.primary,
                ),
              ),
            ),
          ],
          if (_hasDynamic && _hasUploaded) ...[
            const SizedBox(height: 10),
            SegmentedButton<bool>(
              showSelectedIcon: false,
              style: ButtonStyle(
                visualDensity: VisualDensity.compact,
                textStyle: WidgetStateProperty.all(const TextStyle(fontSize: 12)),
              ),
              segments: const [
                ButtonSegment<bool>(
                  value: false,
                  label: Text('Amount QR'),
                  icon: Icon(Icons.qr_code, size: 15),
                ),
                ButtonSegment<bool>(
                  value: true,
                  label: Text('Store QR'),
                  icon: Icon(Icons.image_outlined, size: 15),
                ),
              ],
              selected: {_showUploaded},
              onSelectionChanged: (s) => setState(() => _showUploaded = s.first),
            ),
          ],
          const SizedBox(height: 12),
          if (_showUploaded && _hasUploaded)
            ClipRRect(
              borderRadius: BorderRadius.circular(14),
              child: Container(
                width: widget.qrSize,
                height: widget.qrSize,
                padding: const EdgeInsets.all(6),
                color: Colors.white,
                child: Image.network(
                  widget.uploadedQrUrl!,
                  fit: BoxFit.contain,
                  errorBuilder: (_, __, ___) => const Center(
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                        Icon(Icons.broken_image_outlined, color: Colors.grey, size: 36),
                        SizedBox(height: 4),
                        Text('QR image failed to load', style: TextStyle(fontSize: 11, color: Colors.grey)),
                      ],
                    ),
                  ),
                ),
              ),
            )
          else if (upiUri != null)
            QrMatrixView(
              data: upiUri,
              size: widget.qrSize,
            ),
          const SizedBox(height: 12),
          if (_hasDynamic)
            Material(
              color: cs.primary.withValues(alpha: isDark ? 0.16 : 0.08),
              borderRadius: BorderRadius.circular(10),
              child: InkWell(
                onTap: () async {
                  await Clipboard.setData(ClipboardData(text: widget.upiId!));
                  if (context.mounted) {
                    ScaffoldMessenger.of(context).showSnackBar(
                      SnackBar(
                        content: Text('UPI ID "${widget.upiId}" copied!'),
                        backgroundColor: AppColors.success,
                      ),
                    );
                  }
                },
                borderRadius: BorderRadius.circular(10),
                child: Padding(
                  padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                  child: Row(
                    mainAxisSize: MainAxisSize.max,
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      Flexible(
                        child: Text(
                          widget.upiId!,
                          style: TextStyle(
                            fontSize: 13,
                            fontWeight: FontWeight.w600,
                            color: cs.primary,
                          ),
                          textAlign: TextAlign.center,
                          softWrap: true,
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                        ),
                      ),
                      const SizedBox(width: 8),
                      Icon(Icons.copy_rounded, size: 16, color: cs.primary),
                    ],
                  ),
                ),
              ),
            ),
          const SizedBox(height: 8),
          Text(
            'Works with GPay • PhonePe • Paytm • BHIM • Any UPI App',
            style: TextStyle(fontSize: 11, color: cs.onSurfaceVariant),
            textAlign: TextAlign.center,
          ),
        ],
      ),
    );
  }
}

/// Modal dialog used by POS Billing to display the live amount-locked UPI QR
/// and capture an optional UTR / Reference number before finalizing the bill.
Future<({bool confirmed, String? referenceNumber})?> showUpiQrPaymentDialog({
  required BuildContext context,
  required String? upiId,
  required String payeeName,
  String? uploadedQrUrl,
  String preferredQrMode = 'Dynamic',
  required double amount,
  String? note,
  VoidCallback? onConfigureTap,
}) {
  final refCtrl = TextEditingController();

  return showDialog<({bool confirmed, String? referenceNumber})>(
    context: context,
    barrierDismissible: false,
    builder: (ctx) {
      final cs = Theme.of(ctx).colorScheme;
      return AlertDialog(
        insetPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 24),
        titlePadding: const EdgeInsets.fromLTRB(20, 18, 12, 8),
        contentPadding: const EdgeInsets.fromLTRB(18, 4, 18, 12),
        actionsPadding: const EdgeInsets.fromLTRB(16, 4, 16, 14),
        title: Row(
          children: [
            Icon(Icons.qr_code_2, color: cs.primary),
            const SizedBox(width: 8),
            const Expanded(
              child: Text(
                'Collect UPI Payment',
                style: TextStyle(fontSize: 17, fontWeight: FontWeight.bold),
              ),
            ),
            IconButton(
              icon: const Icon(Icons.close, size: 20),
              onPressed: () => Navigator.pop(ctx, (confirmed: false, referenceNumber: null)),
            ),
          ],
        ),
        content: SizedBox(
          width: double.maxFinite,
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                UpiQrCard(
                  upiId: upiId,
                  payeeName: payeeName,
                  uploadedQrUrl: uploadedQrUrl,
                  preferredQrMode: preferredQrMode,
                  amount: amount,
                  note: note,
                  qrSize: 205,
                  onConfigureTap: onConfigureTap == null
                      ? null
                      : () {
                          Navigator.pop(ctx);
                          onConfigureTap();
                        },
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: refCtrl,
                  decoration: const InputDecoration(
                    labelText: 'UPI Ref / UTR (Optional)',
                    hintText: 'e.g., 432819204112',
                    prefixIcon: Icon(Icons.tag, size: 18),
                    isDense: true,
                  ),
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
                  onPressed: () => Navigator.pop(ctx, (confirmed: false, referenceNumber: null)),
                  child: const Text('Cancel'),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                flex: 2,
                child: ElevatedButton.icon(
                  icon: const Icon(Icons.check_circle_outline, size: 18),
                  label: const Text('Payment Received'),
                  style: ElevatedButton.styleFrom(
                    backgroundColor: AppColors.success,
                    foregroundColor: Colors.white,
                  ),
                  onPressed: () => Navigator.pop(
                    ctx,
                    (
                      confirmed: true,
                      referenceNumber: refCtrl.text.trim().isEmpty ? null : refCtrl.text.trim(),
                    ),
                  ),
                ),
              ),
            ],
          ),
        ],
      );
    },
  );
}
