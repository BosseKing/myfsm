import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';

import '../api/api_error.dart';
import '../config.dart';
import '../theme/tokens.dart';

/// Encadré d'erreur (messages de l'API, à plat).
class ErrorBox extends StatelessWidget {
  const ErrorBox(this.error, {super.key, this.onRetry});
  final Object? error;
  final VoidCallback? onRetry;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final messages = errorMessages(error);
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(Space.s4),
      decoration: BoxDecoration(color: t.dangerSoft, borderRadius: BorderRadius.circular(Radii.md)),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          for (final m in messages) Text(m, style: TextStyle(color: t.danger, fontWeight: FontWeight.w500)),
          if (onRetry != null) ...[
            const SizedBox(height: Space.s2),
            TextButton(onPressed: onRetry, style: TextButton.styleFrom(padding: EdgeInsets.zero), child: const Text('Réessayer')),
          ],
        ],
      ),
    );
  }
}

/// Encadré d'information (succès, avertissement).
class NoticeBox extends StatelessWidget {
  const NoticeBox(this.text, {super.key, this.success = true});
  final String text;
  final bool success;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(Space.s4),
      decoration: BoxDecoration(color: success ? t.mintSoft : t.sunSoft, borderRadius: BorderRadius.circular(Radii.md)),
      child: Text(text, style: TextStyle(color: success ? t.mintInk : t.sunInk, fontWeight: FontWeight.w500)),
    );
  }
}

/// État vide : pastille d'icône colorée, titre, texte, action facultative.
class EmptyState extends StatelessWidget {
  const EmptyState({super.key, required this.icon, required this.title, this.text, this.action, this.tone});
  final IconData icon;
  final String title;
  final String? text;
  final Widget? action;
  final Color? tone;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: Space.s7, horizontal: Space.s5),
      child: Column(
        children: [
          Container(
            width: 52,
            height: 52,
            decoration: BoxDecoration(color: (tone ?? t.accent).withValues(alpha: .12), borderRadius: BorderRadius.circular(Radii.md)),
            child: Icon(icon, color: tone ?? t.accent),
          ),
          const SizedBox(height: Space.s4),
          Text(title, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
          if (text != null) ...[
            const SizedBox(height: Space.s2),
            Text(text!, textAlign: TextAlign.center, style: Theme.of(context).textTheme.bodySmall),
          ],
          if (action != null) ...[const SizedBox(height: Space.s4), action!],
        ],
      ),
    );
  }
}

/// Bloc gris de chargement (squelette).
class Skeleton extends StatelessWidget {
  const Skeleton({super.key, this.height = 16, this.width, this.radius = Radii.sm});
  final double height;
  final double? width;
  final double radius;

  @override
  Widget build(BuildContext context) => Container(
        height: height,
        width: width,
        decoration: BoxDecoration(color: context.tokens.skeleton, borderRadius: BorderRadius.circular(radius)),
      );
}

/// Carte de l'appli : carrée, sans ombre, un filet (comme le web).
class AppCard extends StatelessWidget {
  const AppCard({super.key, required this.child, this.padding = const EdgeInsets.all(Space.s4), this.onTap});
  final Widget child;
  final EdgeInsets padding;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => Card(
        clipBehavior: Clip.antiAlias,
        child: InkWell(onTap: onTap, child: Padding(padding: padding, child: child)),
      );
}

/// Avatar : photo si elle existe, sinon initiales sur fond gris.
class PersonAvatar extends StatelessWidget {
  const PersonAvatar({super.key, required this.name, this.url, this.size = 40});
  final String name;
  final String? url;
  final double size;

  static String initials(String name) {
    final parts = name.trim().split(RegExp(r'\s+')).where((p) => p.isNotEmpty).toList();
    if (parts.isEmpty) return '?';
    return (parts.first[0] + (parts.length > 1 ? parts.last[0] : '')).toUpperCase();
  }

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final src = mediaUrl(url);
    return ClipOval(
      child: Container(
        width: size,
        height: size,
        color: t.bgSubtle,
        alignment: Alignment.center,
        child: src == null
            ? Text(initials(name), style: TextStyle(fontSize: size * .36, fontWeight: FontWeight.w700, color: t.textSecondary))
            : CachedNetworkImage(imageUrl: src, width: size, height: size, fit: BoxFit.cover),
      ),
    );
  }
}

void showToast(BuildContext context, String message) =>
    ScaffoldMessenger.of(context)..hideCurrentSnackBar()..showSnackBar(SnackBar(content: Text(message)));
