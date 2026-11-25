import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';

import '../../core/config.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/feedback.dart';

/// Page pas encore dans l'appli (lots suivants) : on propose la même page sur le site. Les liens (notifications,
/// fil) gardent ainsi leur chemin et s'ouvriront dans l'appli dès que la page y existera.
class LaterPage extends StatelessWidget {
  const LaterPage({super.key, required this.title, required this.path});
  final String title;
  final String path;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(title)),
        body: ListView(children: [
          EmptyState(
            icon: Icons.construction_outlined,
            tone: context.tokens.sky,
            title: "Bientôt dans l'appli",
            text: 'Cette page arrive dans une prochaine version. En attendant, elle est disponible sur le site.',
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
