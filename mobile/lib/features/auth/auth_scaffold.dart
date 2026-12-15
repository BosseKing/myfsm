import 'package:flutter/material.dart';

import '../../core/theme/tokens.dart';
import '../../core/widgets/logo.dart';

/// Pages publiques (connexion, inscription…) : logo et formulaire centrés, carte carrée sans ombre, comme le web.
class AuthScaffold extends StatelessWidget {
  const AuthScaffold({super.key, required this.title, this.lede, this.steps, required this.children, this.footer});

  final String title;
  final String? lede;
  final Widget? steps;
  final List<Widget> children;
  final Widget? footer;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s5),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 420),
              child: AutofillGroup(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    const Center(child: FsmBrand(size: 36)),
                    const SizedBox(height: Space.s5),
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.fromLTRB(Space.s5, Space.s5, Space.s5, Space.s5),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.stretch,
                          children: [
                            Text(title, style: text.headlineSmall),
                            if (lede != null) ...[const SizedBox(height: Space.s1), Text(lede!, style: text.bodySmall)],
                            if (steps != null) ...[const SizedBox(height: Space.s3), steps!],
                            const SizedBox(height: Space.s4),
                            for (var i = 0; i < children.length; i++) ...[if (i > 0) const SizedBox(height: Space.s4), children[i]],
                          ],
                        ),
                      ),
                    ),
                    if (footer != null) ...[const SizedBox(height: Space.s4), Center(child: footer!)],
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// « Étape 1 sur 2 · Vos informations » + barre de progression.
class AuthSteps extends StatelessWidget {
  const AuthSteps({super.key, required this.labels, required this.index});
  final List<String> labels;
  final int index;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text('Étape ${index + 1} sur ${labels.length} · ${labels[index]}', style: Theme.of(context).textTheme.bodySmall),
        const SizedBox(height: Space.s2),
        Row(
          children: [
            for (var i = 0; i < labels.length; i++) ...[
              if (i > 0) const SizedBox(width: Space.s1),
              Expanded(
                child: Container(
                  height: 4,
                  decoration: BoxDecoration(color: i <= index ? t.accent : t.bgSubtle, borderRadius: BorderRadius.circular(Radii.pill)),
                ),
              ),
            ],
          ],
        ),
      ],
    );
  }
}

/// Bouton principal avec indicateur de chargement ; jamais grisé (un clic montre ce qui manque).
class SubmitButton extends StatelessWidget {
  const SubmitButton({super.key, required this.label, required this.onPressed, this.loading = false});
  final String label;
  final VoidCallback onPressed;
  final bool loading;

  @override
  Widget build(BuildContext context) => FilledButton(
        onPressed: loading ? null : onPressed,
        child: loading
            ? SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: context.tokens.onAccent))
            : Text(label),
      );
}
