import 'package:flutter/material.dart';

import '../theme/tokens.dart';

/// Logo « m. » de myFsm, dessiné à l'identique du web (`web/public/icon.svg`, grille 512) : carré violet
/// arrondi, « m » blanc au trait, point jaune.
class FsmLogo extends StatelessWidget {
  const FsmLogo({super.key, this.size = 40});
  final double size;

  @override
  Widget build(BuildContext context) => SizedBox.square(dimension: size, child: CustomPaint(painter: _LogoPainter()));
}

class _LogoPainter extends CustomPainter {
  static const _violet = Color(0xFF5B4CF0), _sun = Color(0xFFFFC53D);

  @override
  void paint(Canvas canvas, Size size) {
    final s = size.width / 512;
    canvas.scale(s);
    canvas.drawRRect(RRect.fromRectAndRadius(const Rect.fromLTWH(0, 0, 512, 512), const Radius.circular(120)), Paint()..color = _violet);
    // « m » : M118 340V224 a52 52 0 0 1 104 0 v116 M222 224 a52 52 0 0 1 104 0 v116
    final m = Path()
      ..moveTo(118, 340)
      ..lineTo(118, 224)
      ..arcToPoint(const Offset(222, 224), radius: const Radius.circular(52))
      ..lineTo(222, 340)
      ..moveTo(222, 224)
      ..arcToPoint(const Offset(326, 224), radius: const Radius.circular(52))
      ..lineTo(326, 340);
    canvas.drawPath(
      m,
      Paint()
        ..color = Colors.white
        ..style = PaintingStyle.stroke
        ..strokeWidth = 56
        ..strokeCap = StrokeCap.round
        ..strokeJoin = StrokeJoin.round,
    );
    canvas.drawCircle(const Offset(398, 340), 34, Paint()..color = _sun);
  }

  @override
  bool shouldRepaint(covariant CustomPainter oldDelegate) => false;
}

/// Logo + « myFsm » (en-têtes).
class FsmBrand extends StatelessWidget {
  const FsmBrand({super.key, this.size = 32});
  final double size;

  @override
  Widget build(BuildContext context) => Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          FsmLogo(size: size),
          SizedBox(width: size / 4),
          Text('myFsm',
              style: TextStyle(fontFamily: Fonts.display, fontWeight: FontWeight.w700, fontSize: size * .66, letterSpacing: -.6, color: context.tokens.text)),
        ],
      );
}
