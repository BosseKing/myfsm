import 'package:flutter/material.dart';

import '../api/generated/export.dart';
import '../theme/tokens.dart';
import 'feedback.dart';

/// Motifs pour une publication, une annonce, un profil, un commentaire (comme le site).
const contentReasons = {
  ReportReason.horsSujet: 'Hors sujet',
  ReportReason.inapproprie: 'Inapproprié (insulte, harcèlement, spam)',
  ReportReason.contenuProtege: 'Contenu protégé (droit d\'auteur)',
  ReportReason.doublon: 'Doublon',
};

/// Motifs pour une ressource.
const resourceReasons = {
  ReportReason.horsSujet: 'Hors sujet',
  ReportReason.doublon: 'Doublon',
  ReportReason.illisible: 'Illisible',
  ReportReason.contenuProtege: 'Contenu protégé (livre, document sous droit d\'auteur)',
  ReportReason.inapproprie: 'Inapproprié',
};

String reasonLabel(ReportReason? r) => resourceReasons[r] ?? contentReasons[r] ?? '';

/// Signaler un contenu : motif, précision facultative ; anonyme pour l'auteur. Renvoie true si envoyé.
Future<bool> showReportSheet(
  BuildContext context, {
  required String title,
  required Future<void> Function(ReportReason reason, String? comment) send,
  Map<ReportReason, String> reasons = contentReasons,
}) async {
  final sent = await showModalBottomSheet<bool>(
    context: context,
    isScrollControlled: true,
    showDragHandle: true,
    builder: (_) => _ReportSheet(title: title, reasons: reasons, send: send),
  );
  if (sent == true && context.mounted) showToast(context, 'Merci, votre signalement a été transmis aux modérateurs.');
  return sent == true;
}

class _ReportSheet extends StatefulWidget {
  const _ReportSheet({required this.title, required this.reasons, required this.send});
  final String title;
  final Map<ReportReason, String> reasons;
  final Future<void> Function(ReportReason, String?) send;

  @override
  State<_ReportSheet> createState() => _ReportSheetState();
}

class _ReportSheetState extends State<_ReportSheet> {
  late ReportReason _reason = widget.reasons.keys.first;
  final _comment = TextEditingController();
  bool _busy = false;
  Object? _error;

  @override
  void dispose() {
    _comment.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.send(_reason, _comment.text.trim().isEmpty ? null : _comment.text.trim());
      if (mounted) Navigator.pop(context, true);
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => Padding(
        padding: EdgeInsets.fromLTRB(Space.s4, 0, Space.s4, Space.s4 + MediaQuery.viewInsetsOf(context).bottom),
        child: SingleChildScrollView(
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text(widget.title, style: Theme.of(context).textTheme.titleLarge),
            const SizedBox(height: Space.s1),
            Text('Pourquoi signalez-vous ce contenu ?', style: Theme.of(context).textTheme.bodySmall),
            RadioGroup<ReportReason>(
              groupValue: _reason,
              onChanged: (v) => setState(() => _reason = v ?? _reason),
              child: Column(children: [
                for (final e in widget.reasons.entries) RadioListTile<ReportReason>(contentPadding: EdgeInsets.zero, value: e.key, title: Text(e.value)),
              ]),
            ),
            TextField(
              controller: _comment,
              minLines: 2,
              maxLines: 4,
              maxLength: 500,
              textCapitalization: TextCapitalization.sentences,
              decoration: const InputDecoration(labelText: 'Précision (facultatif)'),
            ),
            Text('Votre signalement reste anonyme pour l\'auteur.', style: Theme.of(context).textTheme.bodySmall),
            if (_error != null) ...[const SizedBox(height: Space.s3), ErrorBox(_error)],
            const SizedBox(height: Space.s4),
            FilledButton(
              onPressed: _busy ? null : _submit,
              child: _busy ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2.2)) : const Text('Envoyer le signalement'),
            ),
          ]),
        ),
      );
}

/// Confirmation simple (suppression, retrait…). Renvoie true si l'utilisateur confirme.
Future<bool> confirmAction(BuildContext context, String title, {String action = 'Confirmer', bool danger = false, String? text}) async =>
    await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: Text(title),
        content: text == null ? null : Text(text),
        actions: [
          TextButton(onPressed: () => Navigator.pop(dialog, false), child: const Text('Annuler')),
          FilledButton(
            onPressed: () => Navigator.pop(dialog, true),
            style: danger ? FilledButton.styleFrom(backgroundColor: dialog.tokens.danger) : null,
            child: Text(action),
          ),
        ],
      ),
    ) ??
    false;
