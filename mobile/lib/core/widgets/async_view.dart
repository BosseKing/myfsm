import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:url_launcher/url_launcher.dart';

import '../api/api_error.dart';
import '../theme/tokens.dart';
import 'feedback.dart';

/// Contenu chargé depuis l'API : squelettes pendant le chargement, erreur avec « Réessayer », puis le contenu.
/// Une page interdite ou introuvable affiche un message clair (comme le web).
class AsyncView<T> extends StatelessWidget {
  const AsyncView({super.key, required this.value, required this.builder, required this.onRetry, this.skeletons = 4});
  final AsyncValue<T> value;
  final Widget Function(T data) builder;
  final VoidCallback onRetry;
  final int skeletons;

  @override
  Widget build(BuildContext context) => value.when(
        skipLoadingOnRefresh: true,
        loading: () => ListView(padding: const EdgeInsets.all(Space.s4), children: [
          for (var i = 0; i < skeletons; i++) const Padding(padding: EdgeInsets.only(bottom: Space.s3), child: Skeleton(height: 72, radius: 0)),
        ]),
        error: (e, _) => ListView(padding: const EdgeInsets.all(Space.s4), children: [
          if (e is ApiError && e.isNotFound)
            const EmptyState(icon: Icons.search_off, title: 'Introuvable', text: "Ce contenu n'existe pas ou a été retiré.")
          else if (e is ApiError && e.isForbidden)
            const EmptyState(icon: Icons.lock_outline, title: 'Accès réservé', text: "Ce contenu n'est pas visible avec votre compte.")
          else
            ErrorBox(e, onRetry: onRetry),
        ]),
        data: builder,
      );
}

/// Ouvre une adresse (fichier signé, lien) dans l'appli adaptée du téléphone.
Future<void> openExternal(BuildContext context, String url) async {
  final ok = await launchUrl(Uri.parse(url), mode: LaunchMode.externalApplication);
  if (!ok && context.mounted) showToast(context, "Impossible d'ouvrir ce fichier.");
}

/// Taille de fichier lisible (« 2,4 Mo »).
String formatBytes(int bytes) {
  if (bytes < 1024) return '$bytes o';
  if (bytes < 1024 * 1024) return '${(bytes / 1024).round()} Ko';
  return '${(bytes / 1024 / 1024).toStringAsFixed(1).replaceAll('.', ',')} Mo';
}
