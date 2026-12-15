import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/theme/tokens.dart';
import '../../core/time.dart';
import '../../core/upload.dart';
import '../../core/widgets/async_view.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';
import '../../core/widgets/report_sheet.dart';
import 'communities_pages.dart';

String? roleLabel(CommunityRole r, CommunityKind kind) => switch (r) {
      CommunityRole.responsable => kind == CommunityKind.club ? 'Responsable' : 'Créateur',
      CommunityRole.admin => 'Administrateur',
      CommunityRole.redacteur => 'Rédacteur',
      _ => null,
    };

final communityPeopleProvider = FutureProvider.autoDispose.family<List<PersonDto>, ({String id, Membership? status})>(
    (ref, k) => guard(ref.read(apiProvider).communities.listCommunityPeople(id: k.id, status: k.status)));
final _myClubRequestsProvider = FutureProvider.autoDispose((ref) => guard(ref.read(apiProvider).communities.myClubRequests()));
final _historyProvider = FutureProvider.autoDispose.family<List<CommunityLogDto>, String>((ref, id) => guard(ref.read(apiProvider).communities.getCommunityHistory(id: id)));
final _queueProvider = FutureProvider.autoDispose.family<List<ReportedItem>, String>((ref, id) => guard(ref.read(apiProvider).communities.getCommunityModerationQueue(id: id)));
final _commentQueueProvider = FutureProvider.autoDispose.family<List<CommentQueueItem>, String>(
    (ref, id) => guard(ref.read(apiProvider).interactions.getInteractionCommentQueue(module: 'Communities', scope: id)));

/// Liste de personnes d'un club ou d'un groupe (photo, nom, rôle, poste, classe), avec actions facultatives.
class PeopleList extends StatelessWidget {
  const PeopleList({super.key, required this.title, required this.people, required this.kind, this.empty, this.actions});
  final String title;
  final List<PersonDto> people;
  final CommunityKind kind;
  final String? empty;
  final Widget? Function(PersonDto p)? actions;

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Padding(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s2), child: Text(title, style: Theme.of(context).textTheme.titleMedium)),
      if (people.isEmpty && empty != null) Padding(padding: const EdgeInsets.symmetric(horizontal: Space.s4), child: Text(empty!, style: Theme.of(context).textTheme.bodySmall)),
      for (final p in people)
        Material(
          color: t.surface,
          child: ListTile(
            shape: Border(bottom: BorderSide(color: t.border)),
            leading: PersonAvatar(name: p.name, url: p.avatarUrl, size: 40),
            title: Text('${p.name}${p.isMe ? ' (moi)' : ''}', style: const TextStyle(fontWeight: FontWeight.w600)),
            subtitle: Text([roleLabel(p.role, kind), p.position, p.classLabel ?? (p.accountRole == 'Enseignant' ? 'Enseignant' : null)].whereType<String>().join(' · ')),
            trailing: actions?.call(p),
            onTap: p.handle == null ? null : () => context.push('/membres/${p.handle}'),
          ),
        ),
    ]);
  }
}

// ---------------------------------------------------------------- Créer / modifier

const clubCategoryLabels = {
  ClubCategory.culture: 'Culture',
  ClubCategory.sciences: 'Sciences',
  ClubCategory.sport: 'Sport',
  ClubCategory.entraide: 'Entraide',
  ClubCategory.engagement: 'Engagement',
  ClubCategory.loisirs: 'Loisirs',
  ClubCategory.autre: 'Autre',
};

/// Demander un club, créer un groupe (comme le site) : logo, nom, description ; catégorie et contact (club) ;
/// visible ou secret (groupe).
class CommunityFormPage extends ConsumerWidget {
  const CommunityFormPage({super.key, required this.club});
  final bool club;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final requests = club ? ref.watch(_myClubRequestsProvider).value ?? const <CommunityDetail>[] : const <CommunityDetail>[];
    return Scaffold(
      appBar: AppBar(title: Text(club ? 'Demander un club' : 'Créer un groupe')),
      body: CommunityForm(
        club: club,
        above: requests.isEmpty
            ? null
            : Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Text('Mes demandes', style: Theme.of(context).textTheme.titleMedium),
                for (final r in requests)
                  ListTile(
                    contentPadding: EdgeInsets.zero,
                    title: Text(r.community.name),
                    subtitle: Text([
                      r.community.status == CommunityStatus.enAttente ? 'En attente' : 'Refusée',
                      if (r.community.status != CommunityStatus.enAttente && r.statusReason != null) r.statusReason!,
                    ].join(' · ')),
                  ),
                const Divider(),
              ]),
        onDone: (d) {
          ref.invalidate(_myClubRequestsProvider);
          context.pushReplacement(communityPath(d.community));
        },
      ),
    );
  }
}

class CommunityForm extends ConsumerStatefulWidget {
  const CommunityForm({super.key, required this.club, required this.onDone, this.initial, this.above});
  final bool club;
  final CommunityDetail? initial;
  final Widget? above;
  final ValueChanged<CommunityDetail> onDone;

  @override
  ConsumerState<CommunityForm> createState() => _CommunityFormState();
}

class _CommunityFormState extends ConsumerState<CommunityForm> {
  late final _name = TextEditingController(text: widget.initial?.community.name ?? '');
  late final _description = TextEditingController(text: widget.initial?.description ?? '');
  late final _contact = TextEditingController(text: widget.initial?.contact ?? '');
  late ClubCategory? _category = widget.initial?.community.category;
  late GroupVisibility _visibility = widget.initial?.community.visibility ?? GroupVisibility.visible;
  late String? _logoId = widget.initial?.imageId, _logoUrl = widget.initial?.community.imageUrl;
  bool _uploading = false, _busy = false, _tried = false;
  Object? _error;

  @override
  void dispose() {
    _name.dispose();
    _description.dispose();
    _contact.dispose();
    super.dispose();
  }

  String? get _reason {
    if (_name.text.trim().length < 3) return 'Donnez un nom (3 caractères au moins).';
    if (_description.text.trim().isEmpty) return 'Ajoutez une description.';
    if (widget.club && _category == null) return 'Choisissez une catégorie.';
    if (_uploading) return 'Envoi de l\'image en cours…';
    return null;
  }

  Future<void> _pickLogo() async {
    final List<LocalFile> files;
    try {
      files = await pickPhotos(limit: 1);
    } catch (_) {
      if (mounted) showToast(context, 'Impossible d\'ouvrir les photos : autorisez l\'accès dans les réglages du téléphone.');
      return;
    }
    if (files.isEmpty || !mounted) return;
    setState(() => _uploading = true);
    try {
      final r = UploadedImageResponse.fromJson(await uploadFiles(ref.read(dioProvider), '/api/communities/images', files));
      if (mounted) {
        setState(() {
          _logoId = r.imageId;
          _logoUrl = r.url;
        });
      }
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _uploading = false);
    }
  }

  Future<void> _save() async {
    setState(() => _tried = true);
    if (_reason != null) return showToast(context, _reason!);
    setState(() {
      _busy = true;
      _error = null;
    });
    final body = CommunityRequest(
      name: _name.text.trim(),
      description: _description.text.trim(),
      imageId: _logoId,
      category: widget.club ? _category : null,
      contact: widget.club && _contact.text.trim().isNotEmpty ? _contact.text.trim() : null,
      visibility: widget.club ? null : _visibility,
    );
    try {
      final api = ref.read(apiProvider).communities;
      final d = await guard(widget.initial != null
          ? api.updateCommunity(id: widget.initial!.community.id, body: body)
          : widget.club
              ? api.requestClub(body: body)
              : api.createGroup(body: body));
      if (!mounted) return;
      showToast(context, widget.initial != null ? 'Modifications enregistrées.' : widget.club ? 'Demande envoyée à l\'administration.' : 'Groupe créé.');
      widget.onDone(d);
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final club = widget.club;
    final text = Theme.of(context).textTheme;
    return ListView(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s4, Space.s4, Space.s7), children: [
      ?widget.above,
      Text('Identité', style: text.titleMedium),
      if (club) Text('Le nom doit être unique (majuscules et accents ignorés).', style: text.bodySmall),
      const SizedBox(height: Space.s3),
      Row(children: [
        PersonAvatar(name: _name.text.isEmpty ? '?' : _name.text, url: _logoUrl, size: 64),
        const SizedBox(width: Space.s3),
        OutlinedButton(
          onPressed: _uploading ? null : _pickLogo,
          child: _uploading ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2.2)) : Text(_logoUrl != null ? 'Changer' : club ? 'Ajouter un logo' : 'Ajouter une image'),
        ),
        if (_logoUrl != null)
          TextButton(
            onPressed: () => setState(() {
              _logoId = null;
              _logoUrl = null;
            }),
            child: const Text('Retirer'),
          ),
      ]),
      const SizedBox(height: Space.s3),
      AppTextField(
        label: 'Nom',
        controller: _name,
        textCapitalization: TextCapitalization.sentences,
        hint: club ? 'Ex. : Club Robotique FSM' : 'Ex. : Révisions Analyse 1',
        onChanged: (_) => setState(() {}),
        error: _tried && _name.text.trim().length < 3 ? 'Donnez un nom (3 caractères au moins).' : null,
      ),
      const SizedBox(height: Space.s3),
      TextField(
        controller: _description,
        minLines: 3,
        maxLines: 8,
        maxLength: 2000,
        textCapitalization: TextCapitalization.sentences,
        decoration: InputDecoration(
          labelText: 'Description',
          hintText: club ? 'Activités, rythme des rencontres, à qui s\'adresse le club…' : 'But du groupe, qui peut le rejoindre…',
          errorText: _tried && _description.text.trim().isEmpty ? 'Ajoutez une description.' : null,
        ),
      ),
      const SizedBox(height: Space.s3),
      if (club) ...[
        Text('Catégorie', style: text.titleMedium),
        const SizedBox(height: Space.s2),
        Wrap(spacing: Space.s2, runSpacing: Space.s2, children: [
          for (final e in clubCategoryLabels.entries) ChoiceChip(label: Text(e.value), selected: _category == e.key, onSelected: (_) => setState(() => _category = e.key)),
        ]),
        const SizedBox(height: Space.s3),
        AppTextField(label: 'Contact (e-mail, page, téléphone)', controller: _contact, hint: 'Facultatif'),
        if (widget.initial == null) ...[
          const SizedBox(height: Space.s3),
          const NoticeBox('L\'administration valide chaque club. Tant que la demande n\'est pas validée, le club n\'est pas visible.', success: false),
        ],
      ] else ...[
        Text('Type de groupe', style: text.titleMedium),
        Text('Dans tous les cas, seuls les membres voient le contenu.', style: text.bodySmall),
        RadioGroup<GroupVisibility>(
          groupValue: _visibility,
          onChanged: (v) => setState(() => _visibility = v ?? _visibility),
          child: const Column(children: [
            RadioListTile(contentPadding: EdgeInsets.zero, value: GroupVisibility.visible, title: Text('Visible'), subtitle: Text('Trouvable par recherche ; on peut demander à le rejoindre.')),
            RadioListTile(contentPadding: EdgeInsets.zero, value: GroupVisibility.secret, title: Text('Secret'), subtitle: Text('Introuvable : on y entre uniquement sur invitation.')),
          ]),
        ),
      ],
      const SizedBox(height: Space.s4),
      if (_error != null) ...[ErrorBox(_error), const SizedBox(height: Space.s3)],
      FilledButton(
        onPressed: _busy || _uploading ? null : _save,
        child: _busy
            ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2.2))
            : Text(widget.initial != null ? 'Enregistrer' : club ? 'Envoyer la demande' : 'Créer le groupe'),
      ),
    ]);
  }
}

// ---------------------------------------------------------------- Gérer

/// Gérer un club ou un groupe (administrateurs) : demandes, membres et rôles, invitations (groupe),
/// modération, paramètres (formulaire, historique, suppression).
class CommunityManagePage extends ConsumerStatefulWidget {
  const CommunityManagePage({super.key, required this.club, required this.slug});
  final bool club;
  final String slug;

  @override
  ConsumerState<CommunityManagePage> createState() => _CommunityManagePageState();
}

class _CommunityManagePageState extends ConsumerState<CommunityManagePage> {
  String _tab = 'demandes';

  @override
  Widget build(BuildContext context) {
    final key = (club: widget.club, slug: widget.slug);
    final detail = ref.watch(communityProvider(key));
    return Scaffold(
      appBar: AppBar(title: Text(widget.club ? 'Gérer le club' : 'Gérer le groupe')),
      body: AsyncView(
        value: detail,
        onRetry: () => ref.invalidate(communityProvider(key)),
        builder: (d) {
          if (!d.canManage) return const EmptyState(icon: Icons.lock_outline, title: 'Réservé aux administrateurs');
          final tabs = {
            'demandes': 'Demandes',
            'membres': 'Membres et rôles',
            if (!widget.club) 'inviter': 'Inviter',
            'moderation': 'Modération',
            'parametres': 'Paramètres',
          };
          void changed() {
            ref.invalidate(communityPeopleProvider);
            ref.invalidate(communityProvider(key));
          }

          return Column(children: [
            SizedBox(
              height: 52,
              child: ListView(
                scrollDirection: Axis.horizontal,
                padding: const EdgeInsets.symmetric(horizontal: Space.s4, vertical: Space.s2),
                children: [
                  for (final e in tabs.entries) ...[
                    ChoiceChip(label: Text(e.value), selected: _tab == e.key, onSelected: (_) => setState(() => _tab = e.key)),
                    const SizedBox(width: Space.s2),
                  ],
                ],
              ),
            ),
            Expanded(
              child: switch (_tab) {
                'membres' => _ManageMembers(d: d, onChanged: changed),
                'inviter' => _Invite(d: d, onChanged: changed),
                'moderation' => _Moderation(d: d),
                'parametres' => _Settings(d: d, onChanged: (next) {
                    ref.invalidate(communityProvider(key));
                    if (next.community.slug != widget.slug) context.pushReplacement('${communityPath(next.community)}/gerer');
                  }),
                _ => _Requests(d: d, onChanged: changed),
              },
            ),
          ]);
        },
      ),
    );
  }
}

Future<void> _act(BuildContext context, Future<void> Function() call, VoidCallback onChanged, [String? done]) async {
  try {
    await call();
    onChanged();
    if (context.mounted && done != null) showToast(context, done);
  } catch (e) {
    if (context.mounted) showToast(context, e.toString());
  }
}

class _Requests extends ConsumerWidget {
  const _Requests({required this.d, required this.onChanged});
  final CommunityDetail d;
  final VoidCallback onChanged;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final c = d.community;
    final isClub = c.kind == CommunityKind.club;
    final requests = ref.watch(communityPeopleProvider((id: c.id, status: isClub ? Membership.declare : Membership.demande)));
    final invited = isClub ? null : ref.watch(communityPeopleProvider((id: c.id, status: Membership.invite)));
    final api = ref.read(apiProvider).communities;
    return AsyncView(
      value: requests,
      onRetry: onChanged,
      builder: (list) => ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
        PeopleList(
          title: isClub ? 'Déclarations « Je suis membre »' : 'Demandes à rejoindre',
          people: list,
          kind: c.kind,
          empty: 'Aucune demande en attente.',
          actions: (p) => Row(mainAxisSize: MainAxisSize.min, children: [
            IconButton(
              tooltip: 'Confirmer',
              icon: Icon(Icons.check_circle_outline, color: context.tokens.mintInk),
              onPressed: () => _act(context, () => guard(api.confirmMember(id: c.id, userId: p.userId)), onChanged, '${p.name} est confirmé(e).'),
            ),
            IconButton(
              tooltip: 'Refuser',
              icon: const Icon(Icons.close),
              onPressed: () => _act(context, () => guard(api.refuseMember(id: c.id, userId: p.userId)), onChanged),
            ),
          ]),
        ),
        if (invited != null)
          PeopleList(
            title: 'Invitations envoyées',
            people: invited.value ?? const [],
            kind: c.kind,
            empty: 'Aucune invitation en attente.',
            actions: (p) => TextButton(onPressed: () => _act(context, () => guard(api.refuseMember(id: c.id, userId: p.userId)), onChanged), child: const Text('Annuler')),
          ),
      ]),
    );
  }
}

class _ManageMembers extends ConsumerWidget {
  const _ManageMembers({required this.d, required this.onChanged});
  final CommunityDetail d;
  final VoidCallback onChanged;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final c = d.community;
    final kind = c.kind;
    final people = ref.watch(communityPeopleProvider((id: c.id, status: null)));
    final iAmOwner = c.myRole == CommunityRole.responsable;
    final roles = kind == CommunityKind.club ? [CommunityRole.aucun, CommunityRole.redacteur, CommunityRole.admin] : [CommunityRole.aucun, CommunityRole.admin];
    final api = ref.read(apiProvider).communities;
    final ownerLabel = kind == CommunityKind.club ? 'responsable' : 'créateur';
    return AsyncView(
      value: people,
      onRetry: onChanged,
      builder: (list) => ListView(padding: const EdgeInsets.only(bottom: Space.s7), children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.s4, Space.s2, Space.s4, 0),
          child: Text(
            '${kind == CommunityKind.club ? 'Rédacteurs : publient. Administrateurs : gèrent le club, les membres et publient.' : 'Administrateurs : gèrent le groupe, les membres et les invitations.'} '
            'Seul le $ownerLabel nomme les administrateurs et peut transmettre son rôle.',
            style: Theme.of(context).textTheme.bodySmall,
          ),
        ),
        PeopleList(
          title: 'Membres',
          people: list,
          kind: kind,
          actions: (p) => p.isMe || p.role == CommunityRole.responsable
              ? null
              : PopupMenuButton<String>(
                  tooltip: 'Actions',
                  onSelected: (a) async {
                    switch (a) {
                      case 'transfer':
                        if (!await confirmAction(context, 'Transmettre votre rôle de $ownerLabel à ${p.name} ?', text: 'Vous deviendrez administrateur.')) return;
                        if (!context.mounted) return;
                        await _act(context, () => guard(api.transferOwnership(id: c.id, body: TransferRequest(userId: p.userId))), onChanged, 'Rôle transmis.');
                      case 'remove':
                        if (!await confirmAction(context, 'Retirer ${p.name} ?',
                            text: kind == CommunityKind.groupe ? 'Il ne pourra pas redemander à rejoindre pendant 30 jours.' : null, action: 'Retirer', danger: true)) {
                          return;
                        }
                        if (!context.mounted) return;
                        await _act(context, () => guard(api.removeMember(id: c.id, userId: p.userId)), onChanged);
                      default:
                        final role = CommunityRole.fromJson(a);
                        await _act(context, () => guard(api.setMemberRole(id: c.id, userId: p.userId, body: RoleRequest(role: role))), onChanged, 'Rôle modifié.');
                    }
                  },
                  itemBuilder: (_) => [
                    if (p.membership == Membership.confirme)
                      for (final r in roles)
                        if (r != p.role && (iAmOwner || (r != CommunityRole.admin && p.role != CommunityRole.admin)))
                          PopupMenuItem(value: r.json as String, child: Text('Rôle : ${roleLabel(r, kind) ?? 'Membre'}')),
                    if (iAmOwner && p.membership == Membership.confirme) const PopupMenuItem(value: 'transfer', child: Text('Passation')),
                    PopupMenuItem(value: 'remove', child: Text('Retirer', style: TextStyle(color: context.tokens.danger))),
                  ],
                ),
        ),
      ]),
    );
  }
}

class _Invite extends ConsumerStatefulWidget {
  const _Invite({required this.d, required this.onChanged});
  final CommunityDetail d;
  final VoidCallback onChanged;

  @override
  ConsumerState<_Invite> createState() => _InviteState();
}

class _InviteState extends ConsumerState<_Invite> {
  final _q = TextEditingController();
  List<UserSearchResult>? _results;
  String? _outcome, _inviting;
  bool _searching = false;

  static const _outcomes = {
    'Invited': 'Invitation envoyée',
    'AlreadyInvited': 'Déjà invité',
    'AlreadyMember': 'Déjà membre',
    'Confirmed': 'Ajouté (il avait demandé)',
    'Unavailable': 'Indisponible',
    'DailyLimit': 'Limite du jour atteinte',
  };

  @override
  void dispose() {
    _q.dispose();
    super.dispose();
  }

  Future<void> _search() async {
    if (_q.text.trim().length < 3) return;
    setState(() => _searching = true);
    try {
      final r = await guard(ref.read(apiProvider).communities.searchUsers(q: _q.text.trim()));
      if (mounted) setState(() => _results = r);
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _searching = false);
    }
  }

  Future<void> _invite(UserSearchResult u) async {
    setState(() => _inviting = u.userId);
    try {
      final r = await guard(ref.read(apiProvider).communities.inviteToGroup(id: widget.d.community.id, body: InviteRequest(userIds: [u.userId])));
      widget.onChanged();
      if (mounted) setState(() => _outcome = _outcomes[r.firstOrNull?.outcome] ?? r.firstOrNull?.outcome);
    } catch (e) {
      if (mounted) showToast(context, e.toString());
    } finally {
      if (mounted) setState(() => _inviting = null);
    }
  }

  @override
  Widget build(BuildContext context) => ListView(padding: const EdgeInsets.all(Space.s4), children: [
        TextField(
          controller: _q,
          textInputAction: TextInputAction.search,
          onSubmitted: (_) => _search(),
          decoration: InputDecoration(
            labelText: 'Nom ou prénom (3 caractères minimum)',
            hintText: 'Ex. : Ben Ali',
            suffixIcon: IconButton(tooltip: 'Chercher', icon: _searching ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2)) : const Icon(Icons.search), onPressed: _search),
          ),
        ),
        const SizedBox(height: Space.s2),
        Text('Seuls les comptes vérifiés qui acceptent d\'apparaître dans les recherches sont proposés (10 résultats au plus). L\'invitation doit être acceptée. 50 invitations par jour.',
            style: Theme.of(context).textTheme.bodySmall),
        if (_outcome != null) ...[const SizedBox(height: Space.s3), NoticeBox(_outcome!)],
        if (_results != null && _results!.isEmpty) const Padding(padding: EdgeInsets.only(top: Space.s3), child: Text('Personne ne correspond.')),
        for (final u in _results ?? const <UserSearchResult>[])
          ListTile(
            contentPadding: EdgeInsets.zero,
            leading: PersonAvatar(name: u.name, size: 40),
            title: Text(u.name),
            subtitle: u.classLabel != null ? Text(u.classLabel!) : null,
            trailing: FilledButton(
              onPressed: _inviting != null ? null : () => _invite(u),
              style: FilledButton.styleFrom(minimumSize: const Size(0, 36)),
              child: _inviting == u.userId ? const SizedBox.square(dimension: 16, child: CircularProgressIndicator(strokeWidth: 2)) : const Text('Inviter'),
            ),
          ),
      ]);
}

class _Moderation extends ConsumerWidget {
  const _Moderation({required this.d});
  final CommunityDetail d;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final c = d.community;
    final isGroup = c.kind == CommunityKind.groupe;
    final queue = ref.watch(_queueProvider(c.id));
    final comments = ref.watch(_commentQueueProvider(c.id));
    final api = ref.read(apiProvider);
    void changed() {
      ref.invalidate(_queueProvider(c.id));
      ref.invalidate(_commentQueueProvider(c.id));
    }

    Future<void> remove(ReportTarget type, String targetId) async {
      final note = await _askNote(context);
      if (note == null || !context.mounted) return;
      await _act(context, () => guard(api.communities.removeCommunityContent(type: type, targetId: targetId, body: CommunityModerationRequest(reason: null, note: note))), changed,
          'Contenu retiré.');
    }

    final text = Theme.of(context).textTheme;
    return RefreshIndicator(
      onRefresh: () async => changed(),
      child: ListView(padding: const EdgeInsets.fromLTRB(Space.s4, Space.s2, Space.s4, Space.s7), children: [
        Text(
          !isGroup
              ? 'Commentaires signalés sous les publications du club. Les publications du club signalées sont examinées par l\'administration.'
              : 'Publications et commentaires signalés. Masqués automatiquement à 3 signalements. Sans traitement sous 72 h, ils sont transmis à l\'administration.',
          style: text.bodySmall,
        ),
        if (isGroup) ...[
          Padding(padding: const EdgeInsets.only(top: Space.s4, bottom: Space.s2), child: Text('Publications', style: text.titleMedium)),
          ...queue.when(
            loading: () => [const LinearProgressIndicator()],
            error: (e, _) => [ErrorBox(e)],
            data: (items) => items.isEmpty
                ? [const Text('Aucune publication signalée.')]
                : [
                    for (final r in items)
                      Card(
                        child: Padding(
                          padding: const EdgeInsets.all(Space.s3),
                          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            Text('${r.targetType == ReportTarget.publication ? 'Publication' : 'Commentaire'} · ${r.authorName}${r.escalated ? ' · transmis à l\'administration' : ''}',
                                style: text.bodySmall),
                            const SizedBox(height: Space.s1),
                            Text(r.excerpt),
                            Text('${r.reportCount} signalement${r.reportCount > 1 ? 's' : ''}${r.comments.isNotEmpty ? ' · « ${r.comments.join(' », « ')} »' : ''}', style: text.bodySmall),
                            Wrap(spacing: Space.s2, children: [
                              TextButton(onPressed: () => remove(r.targetType, r.targetId), child: Text('Retirer', style: TextStyle(color: context.tokens.danger))),
                              TextButton(
                                onPressed: () => _act(context,
                                    () => guard(api.communities.restoreCommunityContent(type: r.targetType, targetId: r.targetId, body: const CommunityModerationRequest(reason: null, note: null))), changed),
                                child: const Text('Remettre en ligne'),
                              ),
                              if (!r.escalated)
                                TextButton(
                                  onPressed: () => _act(context, () => guard(api.communities.escalateReport(type: r.targetType, targetId: r.targetId)), changed, 'Transmis à l\'administration.'),
                                  child: const Text('Transmettre'),
                                ),
                            ]),
                          ]),
                        ),
                      ),
                  ],
          ),
        ],
        Padding(padding: const EdgeInsets.only(top: Space.s4, bottom: Space.s2), child: Text('Commentaires', style: text.titleMedium)),
        ...comments.when(
          loading: () => [const LinearProgressIndicator()],
          error: (e, _) => [ErrorBox(e)],
          data: (items) => items.isEmpty
              ? [const Text('Aucun commentaire signalé.')]
              : [
                  for (final i in items)
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.all(Space.s3),
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text('${i.comment.author.name}${i.contentLabel != null ? ' · ${i.contentLabel}' : ''}', style: text.bodySmall),
                          const SizedBox(height: Space.s1),
                          Text(i.comment.body ?? '(retiré)'),
                          if (i.reasons.isNotEmpty)
                            Text(i.reasons.entries.map((e) => '${reasonLabel(ReportReason.fromJson(e.key))} · ${e.value}').join(', '), style: text.bodySmall),
                          Wrap(spacing: Space.s2, children: [
                            TextButton(
                              onPressed: () => _act(context,
                                  () => guard(api.interactions.moderateInteractionComment(id: i.comment.id, decision: 'remove', body: const CommentDecisionRequest(reason: ReportReason.inapproprie, note: null))),
                                  changed, 'Commentaire retiré.'),
                              child: Text('Retirer', style: TextStyle(color: context.tokens.danger)),
                            ),
                            TextButton(
                              onPressed: () => _act(
                                  context,
                                  () => guard(api.interactions.moderateInteractionComment(
                                      id: i.comment.id, decision: i.comment.status == InteractionCommentStatus.masque ? 'restore' : 'dismiss', body: const CommentDecisionRequest(reason: null, note: null))),
                                  changed),
                              child: Text(i.comment.status == InteractionCommentStatus.masque ? 'Rétablir' : 'Rejeter les signalements'),
                            ),
                            if (isGroup)
                              TextButton(
                                onPressed: () => _act(context, () => guard(api.communities.escalateReport(type: ReportTarget.commentaire, targetId: i.comment.id)), changed, 'Transmis à l\'administration.'),
                                child: const Text('Transmettre'),
                              ),
                          ]),
                        ]),
                      ),
                    ),
                ],
        ),
      ]),
    );
  }
}

Future<String?> _askNote(BuildContext context) {
  final note = TextEditingController();
  return showDialog<String>(
    context: context,
    builder: (dialog) => AlertDialog(
      title: const Text('Retirer ce contenu'),
      content: TextField(controller: note, autofocus: true, maxLines: 3, maxLength: 500, decoration: const InputDecoration(labelText: 'Explication (obligatoire)')),
      actions: [
        TextButton(onPressed: () => Navigator.pop(dialog), child: const Text('Annuler')),
        FilledButton(onPressed: () => note.text.trim().isEmpty ? null : Navigator.pop(dialog, note.text.trim()), child: const Text('Retirer')),
      ],
    ),
  ).whenComplete(note.dispose);
}

class _Settings extends ConsumerWidget {
  const _Settings({required this.d, required this.onChanged});
  final CommunityDetail d;
  final ValueChanged<CommunityDetail> onChanged;

  static const _actions = {
    CommunityAction.validation: 'Validation',
    CommunityAction.refus: 'Refus',
    CommunityAction.suspension: 'Suspension',
    CommunityAction.reactivation: 'Réactivation',
    CommunityAction.suppression: 'Suppression',
    CommunityAction.passation: 'Passation',
    CommunityAction.changementRole: 'Changement de rôle',
    CommunityAction.retraitMembre: 'Retrait d\'un membre',
    CommunityAction.masquageAutomatique: 'Masquage automatique',
    CommunityAction.retrait: 'Retrait',
    CommunityAction.restauration: 'Restauration',
    CommunityAction.escalade: 'Transmis à l\'administration',
  };

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final c = d.community;
    final isClub = c.kind == CommunityKind.club;
    final history = ref.watch(_historyProvider(c.id)).value ?? const <CommunityLogDto>[];
    final text = Theme.of(context).textTheme;
    return CommunityForm(
      club: isClub,
      initial: d,
      onDone: onChanged,
      above: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (isClub && d.videoQuotaBytes != null) ...[
          Text('Stockage vidéo', style: text.titleMedium),
          Text('${formatBytes(d.videoUsedBytes ?? 0)} utilisés sur ${formatBytes(d.videoQuotaBytes!)}', style: text.bodySmall),
          const SizedBox(height: Space.s2),
          LinearProgressIndicator(value: ((d.videoUsedBytes ?? 0) / d.videoQuotaBytes!).clamp(0, 1).toDouble()),
          const Divider(height: Space.s6),
        ],
        if (history.isNotEmpty) ...[
          Text('Historique', style: text.titleMedium),
          for (final h in history.take(10))
            Padding(
              padding: const EdgeInsets.only(top: Space.s1),
              child: Text('${_actions[h.action] ?? ''} · ${h.actorName} · ${formatDateTime(h.createdAt)}${h.note != null ? '\n${h.note}' : ''}', style: text.bodySmall),
            ),
          const Divider(height: Space.s6),
        ],
        if (c.myRole == CommunityRole.responsable) ...[
          Text('Supprimer', style: text.titleMedium),
          Text('Le contenu disparaît immédiatement ; les fichiers sont effacés ensuite. Cette action ne peut pas être annulée.', style: text.bodySmall),
          Align(
            alignment: Alignment.centerLeft,
            child: TextButton(
              onPressed: () async {
                if (!await confirmAction(context, 'Supprimer définitivement « ${c.name} » ?', action: 'Supprimer', danger: true)) return;
                if (!context.mounted) return;
                try {
                  await guard(ref.read(apiProvider).communities.deleteCommunity(id: c.id));
                  if (!context.mounted) return;
                  showToast(context, isClub ? 'Club supprimé.' : 'Groupe supprimé.');
                  context.go(isClub ? '/clubs' : '/groupes');
                } catch (e) {
                  if (context.mounted) showToast(context, e.toString());
                }
              },
              child: Text(isClub ? 'Supprimer le club' : 'Supprimer le groupe', style: TextStyle(color: context.tokens.danger)),
            ),
          ),
          const Divider(height: Space.s6),
        ],
        Text('Modifier', style: text.titleLarge),
        const SizedBox(height: Space.s3),
      ]),
    );
  }
}
