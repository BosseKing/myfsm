import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../theme/tokens.dart';

/// Champ texte : libellé dans le champ (au centre quand il est vide, en haut dès qu'on tape), aide ou erreur
/// en dessous (l'erreur remplace l'aide), comme les formulaires du web.
class AppTextField extends StatelessWidget {
  const AppTextField({
    super.key,
    required this.label,
    required this.controller,
    this.error,
    this.hint,
    this.keyboardType,
    this.autofillHints,
    this.textInputAction,
    this.autofocus = false,
    this.onChanged,
    this.onSubmitted,
    this.textCapitalization = TextCapitalization.none,
    this.inputFormatters,
  });

  final String label;
  final TextEditingController controller;
  final String? error;
  final String? hint;
  final TextInputType? keyboardType;
  final Iterable<String>? autofillHints;
  final TextInputAction? textInputAction;
  final bool autofocus;
  final ValueChanged<String>? onChanged;
  final ValueChanged<String>? onSubmitted;
  final TextCapitalization textCapitalization;
  final List<TextInputFormatter>? inputFormatters;

  @override
  Widget build(BuildContext context) => TextField(
        controller: controller,
        keyboardType: keyboardType,
        autofillHints: autofillHints,
        textInputAction: textInputAction,
        autofocus: autofocus,
        onChanged: onChanged,
        onSubmitted: onSubmitted,
        textCapitalization: textCapitalization,
        inputFormatters: inputFormatters,
        decoration: InputDecoration(labelText: label, errorText: error, helperText: error == null ? hint : null),
      );
}

/// Mot de passe avec bouton « Afficher » : on vérifie ce qu'on a tapé (pas de second champ de confirmation).
class PasswordField extends StatefulWidget {
  const PasswordField({
    super.key,
    required this.label,
    required this.controller,
    this.error,
    this.hint,
    this.newPassword = false,
    this.onSubmitted,
    this.textInputAction,
  });

  final String label;
  final TextEditingController controller;
  final String? error;
  final String? hint;
  final bool newPassword;
  final ValueChanged<String>? onSubmitted;
  final TextInputAction? textInputAction;

  @override
  State<PasswordField> createState() => _PasswordFieldState();
}

class _PasswordFieldState extends State<PasswordField> {
  bool _visible = false;

  @override
  Widget build(BuildContext context) => TextField(
        controller: widget.controller,
        obscureText: !_visible,
        enableSuggestions: false,
        autocorrect: false,
        autofillHints: [widget.newPassword ? AutofillHints.newPassword : AutofillHints.password],
        textInputAction: widget.textInputAction,
        onSubmitted: widget.onSubmitted,
        decoration: InputDecoration(
          labelText: widget.label,
          errorText: widget.error,
          helperText: widget.error == null ? widget.hint : null,
          suffixIcon: IconButton(
            tooltip: _visible ? 'Masquer le mot de passe' : 'Afficher le mot de passe',
            icon: Icon(_visible ? Icons.visibility_off_outlined : Icons.visibility_outlined, color: context.tokens.textSecondary),
            onPressed: () => setState(() => _visible = !_visible),
          ),
        ),
      );
}

/// Liste déroulante avec libellé en haut du champ (comme le choix de la classe sur le web).
class AppSelect<T> extends StatelessWidget {
  const AppSelect({super.key, required this.label, required this.value, required this.items, required this.onChanged});

  final String label;
  final T? value;
  final List<(T, String)> items;
  final ValueChanged<T?> onChanged;

  @override
  Widget build(BuildContext context) => DropdownButtonFormField<T>(
        initialValue: value,
        isExpanded: true,
        decoration: InputDecoration(labelText: label, floatingLabelBehavior: FloatingLabelBehavior.always),
        hint: Text('Choisir…', style: TextStyle(color: context.tokens.textSecondary)),
        borderRadius: BorderRadius.circular(Radii.md),
        items: [for (final (v, text) in items) DropdownMenuItem(value: v, child: Text(text, overflow: TextOverflow.ellipsis))],
        onChanged: onChanged,
      );
}
