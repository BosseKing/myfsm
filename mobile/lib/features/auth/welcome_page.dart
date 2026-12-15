import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../core/theme/tokens.dart';
import '../../core/widgets/logo.dart';
import '../../core/widgets/server_settings.dart';

/// Premier écran de l'appli (non connecté) : logo, phrase de la marque, « Se connecter », « Créer un compte ».
class WelcomePage extends StatelessWidget {
  const WelcomePage({super.key});

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final text = Theme.of(context).textTheme;
    return Scaffold(
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(Space.s5, Space.s6, Space.s5, Space.s5),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const Align(alignment: Alignment.centerLeft, child: FsmLogo(size: 56)),
              const Spacer(),
              Text.rich(
                TextSpan(children: [
                  const TextSpan(text: 'Le réseau des étudiants de la '),
                  TextSpan(text: 'FSM', style: TextStyle(color: t.accent)),
                  const TextSpan(text: '.'),
                ]),
                style: text.displaySmall?.copyWith(fontSize: 40),
              ),
              const SizedBox(height: Space.s4),
              Text(
                'Votre emploi du temps toujours à jour, les annonces de votre classe et les cours partagés, '
                'sur un réseau réservé aux étudiants de la fac.',
                style: text.bodyLarge?.copyWith(color: t.textSecondary, fontSize: FontSizes.lg, height: 1.5),
              ),
              const Spacer(),
              FilledButton(onPressed: () => context.go('/inscription'), child: const Text('Créer un compte')),
              const SizedBox(height: Space.s3),
              OutlinedButton(onPressed: () => context.go('/connexion'), child: const Text('Se connecter')),
              const Center(child: ServerLink()),
            ],
          ),
        ),
      ),
    );
  }
}
