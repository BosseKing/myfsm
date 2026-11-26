import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/report_sheet.dart';

typedef _Key = ({String module, String type, String id});

/// Fil de commentaires d'un contenu (moteur d'interactions commun au site : publications, annonces, clubs).
final threadProvider = FutureProvider.autoDispose.family<InteractionThread, _Key>((ref, k) async {
  final threads = await guard(ref.read(apiProvider).interactions.getInteractionThreads(
        body: ThreadsRequest(contents: [ContentRef(module: k.module, type: k.type, id: k.id)]),
      ));
  return threads.first;
});

/// Commentaires : réponses (un niveau), écrire, répondre, supprimer les siens. Contenu retiré : mention grise.
class CommentsSection extends ConsumerStatefulWidget {
  const CommentsSection({super.key, required this.module, required this.type, required this.id, this.closedText, this.onChanged});
  final String module, type, id;
  final String? closedText;
  final VoidCallback? onChanged;

  @override
  ConsumerState<CommentsSection> createState() => _CommentsSectionState();
}

class _CommentsSectionState extends ConsumerState<CommentsSection> {
  final _text = TextEditingController();
  InteractionComment? _replyTo;
  bool _sending = false;

  _Key get _key => (module: widget.module, type: widget.type, id: widget.id);

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  Future<void> _send() async {
    final body = _text.text.trim();
    if (body.isEmpty || _sending) return;
    setState(() => _sending = true);
    try {
      await guard(ref.read(apiProvider).interactions.addInteractionComment(
            body: NewCommentRequest(content: ContentRef(module: widget.module, type: widget.type, id: widget.id), body: body, parentId: _replyTo?.id),
          ));
      if (!mounted) return;
      _text.clear();
      setState(() => _replyTo = null);
      ref.invalidate(threadProvider(_key));
      widget.onChanged?.call();
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _sending = false);
    }
  }

  /// Actions du menu « ⋯ » d'un commentaire (comme le site) : supprimer le mien, signaler, modérer.
  Future<void> _action(InteractionComment c, String action) async {
    final api = ref.read(apiProvider).interactions;
    Future<void> decide(String decision, {ReportReason? reason, String? note}) =>
        guard(api.moderateInteractionComment(id: c.id, decision: decision, body: CommentDecisionRequest(reason: reason, note: note)));
    try {
      switch (action) {
        case 'delete':
          if (!await confirmAction(context, 'Supprimer ce commentaire ?', action: 'Supprimer', danger: true)) return;
          await guard(api.deleteInteractionComment(id: c.id));
        case 'report':
          if (!mounted) return;
          if (!await showReportSheet(context,
              title: 'Signaler ce commentaire',
              send: (reason, comment) => guard(api.reportInteractionComment(id: c.id, body: InteractionReportRequest(reason: reason, comment: comment))))) {
            return;
          }
        case 'restore':
          await decide('restore');
        case 'dismiss':
          await decide('dismiss');
        case 'remove':
          if (!mounted) return;
          final reason = await showModalBottomSheet<ReportReason>(
            context: context,
            showDragHandle: true,
            builder: (sheet) => SafeArea(
              child: Column(mainAxisSize: MainAxisSize.min, children: [
                const Padding(padding: EdgeInsets.only(bottom: Space.s2), child: Text('Retirer ce commentaire : motif', style: TextStyle(fontWeight: FontWeight.w600))),
                for (final e in contentReasons.entries) ListTile(title: Text(e.value), onTap: () => Navigator.pop(sheet, e.key)),
              ]),
            ),
          );
          if (reason == null) return;
          await decide('remove', reason: reason);
      }
      ref.invalidate(threadProvider(_key));
      widget.onChanged?.call();
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final thread = ref.watch(threadProvider(_key));
    return Container(
      color: t.surface,
      padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s3),
      child: thread.when(
        loading: () => const Skeleton(height: 44),
        error: (e, _) => ErrorBox(e, onRetry: () => ref.invalidate(threadProvider(_key))),
        data: (th) {
          final roots = th.comments.where((c) => c.parentId == null).toList();
          final replies = <String, List<InteractionComment>>{};
          for (final c in th.comments.where((c) => c.parentId != null)) {
            replies.putIfAbsent(c.parentId!, () => []).add(c);
          }
          return Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text('Commentaires${th.count > 0 ? ' · ${th.count}' : ''}', style: Theme.of(context).textTheme.titleMedium),
              const SizedBox(height: Space.s3),
              if (th.canComment) _composer(t) else Text(widget.closedText ?? 'Les commentaires sont fermés.', style: Theme.of(context).textTheme.bodySmall),
              const SizedBox(height: Space.s3),
              if (roots.isEmpty)
                Padding(
                  padding: const EdgeInsets.symmetric(vertical: Space.s4),
                  child: Text('Soyez le premier à commenter.', textAlign: TextAlign.center, style: Theme.of(context).textTheme.bodySmall),
                ),
              for (final c in roots) ...[
                _CommentTile(c: c, onReply: th.canComment ? () => setState(() => _replyTo = c) : null, onAction: (a) => _action(c, a)),
                for (final r in replies[c.id] ?? const <InteractionComment>[])
                  Padding(
                    padding: const EdgeInsets.only(left: 44),
                    child: _CommentTile(c: r, onAction: (a) => _action(r, a)),
                  ),
              ],
            ],
          );
        },
      ),
    );
  }

  Widget _composer(Tokens t) => Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (_replyTo != null)
            Row(children: [
              Expanded(child: Text('Réponse à ${_replyTo!.author.name}', style: TextStyle(color: t.textSecondary, fontSize: FontSizes.sm))),
              TextButton(onPressed: () => setState(() => _replyTo = null), child: const Text('Annuler')),
            ]),
          TextField(
            controller: _text,
            minLines: 1,
            maxLines: 5,
            maxLength: 2000,
            textCapitalization: TextCapitalization.sentences,
            decoration: InputDecoration(
              hintText: 'Écrire un commentaire…',
              counterText: '',
              contentPadding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s3),
              suffixIcon: IconButton(
                tooltip: 'Envoyer',
                onPressed: _sending ? null : _send,
                icon: _sending ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2)) : Icon(Icons.send, color: t.accent),
              ),
            ),
          ),
        ],
      );
}

class _CommentTile extends StatelessWidget {
  const _CommentTile({required this.c, required this.onAction, this.onReply});
  final InteractionComment c;
  final VoidCallback? onReply;
  final void Function(String action) onAction;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final removed = c.status != InteractionCommentStatus.visible;
    final actions = {
      if (c.canDelete && c.status != InteractionCommentStatus.supprime) 'delete': 'Supprimer',
      if (c.canReport && !c.reportedByMe && !removed) 'report': 'Signaler',
      if (c.canModerate && c.status == InteractionCommentStatus.masque) 'restore': 'Rétablir',
      if (c.canModerate && !removed && c.reportCount > 0) 'dismiss': 'Rejeter les signalements',
      if (c.canModerate && !c.isMine && c.status != InteractionCommentStatus.supprime) 'remove': 'Retirer (motif)',
    };
    return Padding(
      padding: const EdgeInsets.only(bottom: Space.s3),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          InkWell(
            onTap: c.author.handle == null ? null : () => context.push('/membres/${c.author.handle}'),
            customBorder: const CircleBorder(),
            child: PersonAvatar(name: c.author.name, url: c.author.avatarUrl, size: 34),
          ),
          const SizedBox(width: Space.s3),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  width: double.infinity,
                  padding: const EdgeInsets.symmetric(horizontal: Space.s3, vertical: Space.s2),
                  decoration: BoxDecoration(color: t.bgSubtle, borderRadius: BorderRadius.circular(Radii.md)),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(c.author.name, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: FontSizes.sm)),
                    const SizedBox(height: 2),
                    removed
                        ? Text(
                            c.removalReason != null ? 'Retiré par la modération : ${c.removalReason}' : 'Commentaire retiré.',
                            style: TextStyle(color: t.textSecondary, fontStyle: FontStyle.italic),
                          )
                        : Text(c.body ?? ''),
                  ]),
                ),
                Row(children: [
                  Text(formatRelative(c.createdAt), style: Theme.of(context).textTheme.bodySmall),
                  if (onReply != null && !removed) TextButton(onPressed: onReply, child: const Text('Répondre')),
                  if (c.reportedByMe) Text(' · Signalé', style: Theme.of(context).textTheme.bodySmall),
                  const Spacer(),
                  if (actions.isNotEmpty)
                    PopupMenuButton<String>(
                      tooltip: 'Plus d\'actions',
                      icon: Icon(Icons.more_horiz, size: 20, color: t.textSecondary),
                      onSelected: onAction,
                      itemBuilder: (_) => [for (final e in actions.entries) PopupMenuItem(value: e.key, child: Text(e.value))],
                    ),
                ]),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
