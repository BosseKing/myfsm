import 'package:flutter/material.dart';

/// Jetons du design system, repris tels quels du web (`web/src/styles.css`) : chaque couleur a un rôle fixe.
/// Toute couleur, tout espacement ou rayon de l'appli passe par ici.
@immutable
class Tokens extends ThemeExtension<Tokens> {
  const Tokens({
    required this.bg,
    required this.surface,
    required this.bgSubtle,
    required this.border,
    required this.text,
    required this.textSecondary,
    required this.accent,
    required this.accentSoft,
    required this.accentSubtle,
    required this.onAccent,
    required this.violet,
    required this.violetSoft,
    required this.violetInk,
    required this.coral,
    required this.coralSoft,
    required this.coralInk,
    required this.mint,
    required this.mintSoft,
    required this.mintInk,
    required this.sky,
    required this.skySoft,
    required this.skyInk,
    required this.sun,
    required this.sunSoft,
    required this.sunInk,
    required this.pink,
    required this.pinkSoft,
    required this.pinkInk,
    required this.danger,
    required this.dangerSoft,
    required this.skeleton,
  });

  final Color bg, surface, bgSubtle, border, text, textSecondary;
  final Color accent, accentSoft, accentSubtle, onAccent;
  final Color violet, violetSoft, violetInk; // cours magistral
  final Color coral, coralSoft, coralInk; // TD
  final Color mint, mintSoft, mintInk; // TP, succès
  final Color sky, skySoft, skyInk; // infos, autres
  final Color sun, sunSoft, sunInk; // avertissements
  final Color pink, pinkSoft, pinkInk; // social
  final Color danger, dangerSoft, skeleton;

  static const light = Tokens(
    bg: Color(0xFFF6F6FB),
    surface: Color(0xFFFFFFFF),
    bgSubtle: Color(0xFFEFEFF6),
    border: Color(0xFFE6E6EF),
    text: Color(0xFF15141F),
    textSecondary: Color(0xFF6B6A7E),
    accent: Color(0xFF5B4CF0),
    accentSoft: Color(0xFFECEBFF),
    accentSubtle: Color(0x145B4CF0),
    onAccent: Color(0xFFFFFFFF),
    violet: Color(0xFF5B4CF0),
    violetSoft: Color(0xFFECEBFF),
    violetInk: Color(0xFF3F31C8),
    coral: Color(0xFFFF6A3D),
    coralSoft: Color(0xFFFFECE5),
    coralInk: Color(0xFFC2410C),
    mint: Color(0xFF12B886),
    mintSoft: Color(0xFFDCF7EC),
    mintInk: Color(0xFF087F5B),
    sky: Color(0xFF2F8CFF),
    skySoft: Color(0xFFE2EFFF),
    skyInk: Color(0xFF1864D6),
    sun: Color(0xFFFFC53D),
    sunSoft: Color(0xFFFFF4D4),
    sunInk: Color(0xFF93600A),
    pink: Color(0xFFF0509B),
    pinkSoft: Color(0xFFFDE5F1),
    pinkInk: Color(0xFFBE2A72),
    danger: Color(0xFFE5383B),
    dangerSoft: Color(0xFFFFE8E8),
    skeleton: Color(0xFFECECF3),
  );

  static const dark = Tokens(
    bg: Color(0xFF111113),
    surface: Color(0xFF1C1C1F),
    bgSubtle: Color(0xFF262629),
    border: Color(0xFF313135),
    text: Color(0xFFF3F3F4),
    textSecondary: Color(0xFFA3A3A9),
    accent: Color(0xFF8C7DFF),
    accentSoft: Color(0xFF2A2640),
    accentSubtle: Color(0x1F8C7DFF),
    onAccent: Color(0xFF111113),
    violet: Color(0xFF8C7DFF),
    violetSoft: Color(0xFF2A2640),
    violetInk: Color(0xFFC3BBFF),
    coral: Color(0xFFFF8A63),
    coralSoft: Color(0xFF35221B),
    coralInk: Color(0xFFFFB59C),
    mint: Color(0xFF3DDBA7),
    mintSoft: Color(0xFF172B24),
    mintInk: Color(0xFF7FF0C8),
    sky: Color(0xFF5EA6FF),
    skySoft: Color(0xFF1A2433),
    skyInk: Color(0xFFA9CDFF),
    sun: Color(0xFFFFD166),
    sunSoft: Color(0xFF312816),
    sunInk: Color(0xFFFFDD8A),
    pink: Color(0xFFFF74B5),
    pinkSoft: Color(0xFF33202A),
    pinkInk: Color(0xFFFFA6CF),
    danger: Color(0xFFFF6B6E),
    dangerSoft: Color(0xFF36201F),
    skeleton: Color(0xFF26262A),
  );

  @override
  Tokens copyWith() => this;

  @override
  Tokens lerp(ThemeExtension<Tokens>? other, double t) => t < .5 ? this : (other as Tokens? ?? this);
}

/// Espacements (grille de 4 / 8 px), rayons et tailles, identiques au web.
abstract final class Space {
  static const s1 = 4.0, s2 = 8.0, s3 = 12.0, s4 = 16.0, s5 = 24.0, s6 = 32.0, s7 = 48.0, s8 = 64.0;
}

abstract final class Radii {
  static const sm = 10.0, md = 16.0, lg = 24.0, card = 0.0, pill = 999.0;
}

abstract final class Sizes {
  static const control = 46.0, controlSm = 36.0, floatingField = 56.0;
}

abstract final class FontSizes {
  static const sm = 13.0, base = 15.0, lg = 18.0, xl = 24.0, xxl = 34.0;
}

/// Polices intégrées à l'appli (jamais téléchargées) : texte en Inter, titres en Bricolage Grotesque.
abstract final class Fonts {
  static const text = 'Inter';
  static const display = 'BricolageGrotesque';
}

extension TokensX on BuildContext {
  Tokens get tokens => Theme.of(this).extension<Tokens>()!;
}
