import 'package:flutter/material.dart';

import 'tokens.dart';

/// Thème Material construit uniquement à partir des jetons : cartes carrées sans ombre (un filet), boutons
/// en pilule, champs gris clair qui passent en blanc avec un contour violet au focus.
ThemeData buildTheme(Brightness brightness) {
  final t = brightness == Brightness.dark ? Tokens.dark : Tokens.light;
  final scheme = ColorScheme(
    brightness: brightness,
    primary: t.accent,
    onPrimary: t.onAccent,
    secondary: t.accent,
    onSecondary: t.onAccent,
    error: t.danger,
    onError: t.onAccent,
    surface: t.surface,
    onSurface: t.text,
    surfaceContainerLowest: t.bg,
    surfaceContainerLow: t.bg,
    surfaceContainer: t.surface,
    surfaceContainerHigh: t.bgSubtle,
    surfaceContainerHighest: t.bgSubtle,
    onSurfaceVariant: t.textSecondary,
    outline: t.border,
    outlineVariant: t.border,
  );

  final text = TextTheme(
    displaySmall: TextStyle(fontFamily: Fonts.display, fontSize: FontSizes.xxl, fontWeight: FontWeight.w700, letterSpacing: -1, height: 1.1, color: t.text),
    headlineSmall: TextStyle(fontFamily: Fonts.display, fontSize: FontSizes.xl, fontWeight: FontWeight.w700, letterSpacing: -.6, height: 1.15, color: t.text),
    titleLarge: TextStyle(fontFamily: Fonts.display, fontSize: FontSizes.lg, fontWeight: FontWeight.w700, letterSpacing: -.3, color: t.text),
    titleMedium: TextStyle(fontFamily: Fonts.text, fontSize: FontSizes.base, fontWeight: FontWeight.w600, color: t.text),
    titleSmall: TextStyle(fontFamily: Fonts.text, fontSize: FontSizes.sm, fontWeight: FontWeight.w600, color: t.text),
    bodyLarge: TextStyle(fontFamily: Fonts.text, fontSize: FontSizes.base, height: 1.5, color: t.text),
    bodyMedium: TextStyle(fontFamily: Fonts.text, fontSize: FontSizes.base, height: 1.5, color: t.text),
    bodySmall: TextStyle(fontFamily: Fonts.text, fontSize: FontSizes.sm, height: 1.45, color: t.textSecondary),
    labelLarge: TextStyle(fontFamily: Fonts.text, fontSize: FontSizes.base, fontWeight: FontWeight.w600),
    labelMedium: TextStyle(fontFamily: Fonts.text, fontSize: FontSizes.sm, fontWeight: FontWeight.w600, color: t.textSecondary),
    labelSmall: TextStyle(fontFamily: Fonts.text, fontSize: 11, fontWeight: FontWeight.w600, color: t.textSecondary),
  );

  final pill = WidgetStatePropertyAll<OutlinedBorder>(const StadiumBorder());
  const buttonPadding = WidgetStatePropertyAll(EdgeInsets.symmetric(horizontal: Space.s5));
  const buttonSize = WidgetStatePropertyAll(Size(64, Sizes.control));

  OutlineInputBorder field(Color color, [double width = 1.5]) =>
      OutlineInputBorder(borderRadius: BorderRadius.circular(Radii.sm), borderSide: BorderSide(color: color, width: width));

  return ThemeData(
    useMaterial3: true,
    brightness: brightness,
    colorScheme: scheme,
    extensions: [t],
    fontFamily: Fonts.text,
    textTheme: text,
    scaffoldBackgroundColor: t.bg,
    splashFactory: InkSparkle.splashFactory,
    dividerTheme: DividerThemeData(color: t.border, thickness: 1, space: 1),
    appBarTheme: AppBarTheme(
      backgroundColor: t.surface,
      foregroundColor: t.text,
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      scrolledUnderElevation: 0,
      centerTitle: false,
      titleTextStyle: text.titleLarge,
      shape: Border(bottom: BorderSide(color: t.border)),
    ),
    // Cartes : carrées, sans ombre, un filet (comme le web).
    cardTheme: CardThemeData(
      color: t.surface,
      elevation: 0,
      margin: EdgeInsets.zero,
      surfaceTintColor: Colors.transparent,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Radii.card), side: BorderSide(color: t.border)),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: ButtonStyle(
        shape: pill,
        padding: buttonPadding,
        minimumSize: buttonSize,
        backgroundColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.disabled) ? t.accent.withValues(alpha: .45) : t.accent),
        foregroundColor: WidgetStatePropertyAll(t.onAccent),
        textStyle: WidgetStatePropertyAll(text.labelLarge),
        elevation: const WidgetStatePropertyAll(0),
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: ButtonStyle(
        shape: pill,
        padding: buttonPadding,
        minimumSize: buttonSize,
        foregroundColor: WidgetStatePropertyAll(t.text),
        backgroundColor: WidgetStatePropertyAll(t.surface),
        side: WidgetStatePropertyAll(BorderSide(color: t.border, width: 1.5)),
        textStyle: WidgetStatePropertyAll(text.labelLarge),
      ),
    ),
    textButtonTheme: TextButtonThemeData(
      style: ButtonStyle(foregroundColor: WidgetStatePropertyAll(t.accent), textStyle: WidgetStatePropertyAll(text.labelLarge)),
    ),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: t.bgSubtle,
      contentPadding: const EdgeInsets.fromLTRB(Space.s4, 18, Space.s4, 10),
      // Libellé dans le champ : au centre quand il est vide, en haut dès qu'on tape (comme le web).
      floatingLabelBehavior: FloatingLabelBehavior.auto,
      labelStyle: TextStyle(fontSize: FontSizes.base, fontWeight: FontWeight.w500, color: t.textSecondary),
      floatingLabelStyle: WidgetStateTextStyle.resolveWith((s) => TextStyle(
            fontSize: FontSizes.base,
            fontWeight: FontWeight.w500,
            color: s.contains(WidgetState.error) ? t.danger : (s.contains(WidgetState.focused) ? t.accent : t.textSecondary),
          )),
      helperStyle: text.bodySmall,
      errorStyle: TextStyle(fontSize: FontSizes.sm, fontWeight: FontWeight.w500, color: t.danger),
      errorMaxLines: 3,
      helperMaxLines: 3,
      border: field(Colors.transparent),
      enabledBorder: field(Colors.transparent),
      focusedBorder: field(t.accent),
      errorBorder: field(t.danger),
      focusedErrorBorder: field(t.danger),
    ),
    navigationBarTheme: NavigationBarThemeData(
      backgroundColor: t.surface,
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      height: 64,
      // Onglet actif : icône pleine et couleur d'accent, sans pastille (comme le web).
      indicatorColor: Colors.transparent,
      labelTextStyle: WidgetStateProperty.resolveWith((s) => TextStyle(
            fontSize: 11,
            fontWeight: FontWeight.w600,
            color: s.contains(WidgetState.selected) ? t.accent : t.textSecondary,
          )),
      iconTheme: WidgetStateProperty.resolveWith((s) => IconThemeData(size: 24, color: s.contains(WidgetState.selected) ? t.accent : t.textSecondary)),
    ),
    chipTheme: ChipThemeData(
      shape: StadiumBorder(side: BorderSide(color: t.border)),
      backgroundColor: t.surface,
      selectedColor: t.accent,
      labelStyle: TextStyle(fontSize: FontSizes.sm, fontWeight: FontWeight.w600, color: t.textSecondary),
      secondaryLabelStyle: TextStyle(fontSize: FontSizes.sm, fontWeight: FontWeight.w600, color: t.onAccent),
      showCheckmark: false,
      padding: const EdgeInsets.symmetric(horizontal: Space.s3, vertical: Space.s2),
    ),
    snackBarTheme: SnackBarThemeData(
      behavior: SnackBarBehavior.floating,
      backgroundColor: t.text,
      contentTextStyle: TextStyle(color: t.bg, fontSize: FontSizes.base),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Radii.sm)),
    ),
    bottomSheetTheme: BottomSheetThemeData(
      backgroundColor: t.surface,
      surfaceTintColor: Colors.transparent,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(Radii.lg))),
    ),
    dialogTheme: DialogThemeData(
      backgroundColor: t.surface,
      surfaceTintColor: Colors.transparent,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Radii.lg)),
    ),
    progressIndicatorTheme: ProgressIndicatorThemeData(color: t.accent, linearTrackColor: t.bgSubtle),
  );
}
