import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';
import 'auth_scaffold.dart';
import 'group_picker.dart';

const universityDomain = 'fsm.u-monastir.tn';

/// Inscription en deux étapes, comme le web : vos informations (prénom, nom, e-mail, mot de passe), puis votre
/// classe. Pas de second champ « confirmation » : le bouton « Afficher » permet de vérifier le mot de passe.
class RegisterPage extends ConsumerStatefulWidget {
  const RegisterPage({super.key});

  @override
  ConsumerState<RegisterPage> createState() => _RegisterPageState();
}

class _RegisterPageState extends ConsumerState<RegisterPage> {
  static const _steps = ['Vos informations', 'Votre classe'];
  final _first = TextEditingController(), _last = TextEditingController(), _email = TextEditingController(), _password = TextEditingController();
  int _step = 0;
  final _tried = [false, false];
  ({String id, String name})? _group;
  bool _busy = false;
  Object? _error;

  @override
  void dispose() {
    for (final c in [_first, _last, _email, _password]) {
      c.dispose();
    }
    super.dispose();
  }

  bool get _universityEmail => _email.text.trim().toLowerCase().endsWith('@$universityDomain');

  Map<String, String?> get _errors => {
        'first': _first.text.trim().isEmpty ? 'Indiquez votre prénom.' : null,
        'last': _last.text.trim().isEmpty ? 'Indiquez votre nom.' : null,
        'email': _email.text.trim().isEmpty
            ? 'Indiquez votre e-mail personnel.'
            : _universityEmail
                ? "Utilisez une adresse personnelle (Gmail, Outlook…), pas l'adresse @$universityDomain."
                : null,
        'password': _password.text.length < 8 ? '8 caractères minimum.' : null,
        'group': _group == null ? 'Choisissez votre classe.' : null,
      };

  static const _fieldsOf = [
    ['first', 'last', 'email', 'password'],
    ['group'],
  ];

  // L'adresse universitaire est signalée tout de suite, sans attendre « Continuer ».
  String? _show(String key, int step) => _tried[step] || (key == 'email' && _universityEmail) ? _errors[key] : null;

  Future<void> _submit() async {
    setState(() => _tried[_step] = true);
    final errors = _errors;
    if (_fieldsOf[_step].any((k) => errors[k] != null)) return;
    if (_step == 0) {
      setState(() => _step = 1);
      return;
    }
    setState(() { _busy = true; _error = null; });
    try {
      await ref.read(sessionProvider.notifier).register(RegisterRequest(
            firstName: _first.text.trim(),
            lastName: _last.text.trim(),
            email: _email.text.trim(),
            password: _password.text,
            confirmPassword: _password.text,
            groupId: _group!.id,
          ));
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  void _refresh(String _) => setState(() {});

  @override
  Widget build(BuildContext context) {
    return AuthScaffold(
      title: 'Créer mon compte',
      steps: AuthSteps(labels: _steps, index: _step),
      footer: Wrap(
        crossAxisAlignment: WrapCrossAlignment.center,
        children: [const Text('Déjà inscrit ? '), TextButton(onPressed: () => context.go('/connexion'), child: const Text('Se connecter'))],
      ),
      children: [
        if (_step == 0) ...[
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: AppTextField(
                  label: 'Prénom',
                  controller: _first,
                  autofillHints: const [AutofillHints.givenName],
                  textCapitalization: TextCapitalization.words,
                  textInputAction: TextInputAction.next,
                  error: _show('first', 0),
                  onChanged: _refresh,
                ),
              ),
              const SizedBox(width: Space.s3),
              Expanded(
                child: AppTextField(
                  label: 'Nom',
                  controller: _last,
                  autofillHints: const [AutofillHints.familyName],
                  textCapitalization: TextCapitalization.words,
                  textInputAction: TextInputAction.next,
                  error: _show('last', 0),
                  onChanged: _refresh,
                ),
              ),
            ],
          ),
          AppTextField(
            label: 'E-mail personnel',
            controller: _email,
            keyboardType: TextInputType.emailAddress,
            autofillHints: const [AutofillHints.email],
            textInputAction: TextInputAction.next,
            error: _show('email', 0),
            hint: "Pour vous connecter. L'adresse @$universityDomain servira seulement à vérifier votre statut.",
            onChanged: _refresh,
          ),
          PasswordField(
            label: 'Mot de passe',
            controller: _password,
            newPassword: true,
            error: _show('password', 0),
            hint: '8 caractères minimum.',
            textInputAction: TextInputAction.done,
            onSubmitted: (_) => _submit(),
          ),
        ] else ...[
          GroupPicker(error: _show('group', 1), onChanged: (g) => setState(() => _group = g)),
          Text('Vous pourrez changer de classe librement pendant 24 h.', style: Theme.of(context).textTheme.bodySmall),
          if (_error != null) ErrorBox(_error),
        ],
        Row(
          children: [
            if (_step > 0) ...[
              OutlinedButton(onPressed: () => setState(() => _step = 0), child: const Text('Retour')),
              const SizedBox(width: Space.s3),
            ],
            Expanded(child: SubmitButton(label: _step == 0 ? 'Continuer' : 'Créer mon compte', loading: _busy, onPressed: _submit)),
          ],
        ),
      ],
    );
  }
}
