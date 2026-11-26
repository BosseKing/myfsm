import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';

import '../../core/config.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/feedback.dart';

/// Page qui n'existe que sur le site (administration) ou adresse inconnue : on propose la même page sur le site.
class LaterPage extends StatelessWidget {
  const LaterPage({super.key, required this.title, required this.path});
  final String title;
  final String path;

  @override
  Widget build(BuildContext context) {
    final admin = path.startsWith('/admin');
    return Scaffold(
        appBar: AppBar(title: Text(title)),
        body: ListView(children: [
          EmptyState(
            icon: admin ? Icons.admin_panel_settings_outlined : Icons.open_in_browser,
            tone: context.tokens.sky,
            title: admin ? 'Administration sur le site' : 'Page disponible sur le site',
            text: admin
                ? 'Les outils d\'administration (comptes, synchronisation, salles, jours sans cours) s\'utilisent sur le site, sur un ordinateur.'
                : 'Cette adresse ne correspond à aucune page de l\'appli. Elle s\'ouvre sur le site.',
            action: FilledButton.icon(
              onPressed: () => launchUrl(webUrl(path), mode: LaunchMode.externalApplication),
              icon: const Icon(Icons.open_in_new, size: 18),
              label: const Text('Ouvrir sur le site'),
            ),
          ),
          const SizedBox(height: Space.s7),
        ]),
      );
  }
}
