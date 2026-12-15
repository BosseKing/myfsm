import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_error.dart';
import '../../core/auth/session.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';
import '../../core/widgets/server_settings.dart';
import 'auth_scaffold.dart';

class LoginPage extends ConsumerStatefulWidget {
  const LoginPage({super.key, this.notice});
  final String? notice;

  @override
  ConsumerState<LoginPage> createState() => _LoginPageState();
}

class _LoginPageState extends ConsumerState<LoginPage> {
  final _email = TextEditingController();
  final _password = TextEditingController();
  bool _tried = false, _busy = false;
  Object? _error;

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  String? get _emailError => _email.text.trim().isEmpty ? 'Indiquez votre e-mail.' : null;
  String? get _passwordError => _password.text.isEmpty ? 'Indiquez votre mot de passe.' : null;

  // Bouton jamais grisé : un clic sur un formulaire incomplet montre ce qui manque.
  Future<void> _submit() async {
    setState(() => _tried = true);
    if (_emailError != null || _passwordError != null) return;
    setState(() { _busy = true; _error = null; });
    try {
      await ref.read(sessionProvider.notifier).login(_email.text, _password.text);
      // La redirection vers l'accueil est faite par le routeur dès que la session existe.
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final error = _error;
    final tooMany = error is ApiError && error.code == 'too_many_login_attempts';
    return AuthScaffold(
      title: 'Connexion',
      lede: 'Avec votre e-mail personnel.',
      footer: Column(children: [
        Wrap(
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [
            const Text('Pas encore de compte ? '),
            TextButton(onPressed: () => context.go('/inscription'), child: const Text('Créer un compte')),
          ],
        ),
        const ServerLink(),
      ]),
      children: [
        if (widget.notice != null) NoticeBox(widget.notice!),
        if (tooMany)
          const ErrorBox('Trop de tentatives de connexion. Patientez quelques minutes avant de réessayer.')
        else if (error != null)
          ErrorBox(error),
        AppTextField(
          label: 'E-mail',
          controller: _email,
          keyboardType: TextInputType.emailAddress,
          autofillHints: const [AutofillHints.email],
          textInputAction: TextInputAction.next,
          error: _tried ? _emailError : null,
          onChanged: (_) => _tried ? setState(() {}) : null,
        ),
        Column(
          crossAxisAlignment: CrossAxisAlignment.end,
          children: [
            PasswordField(
              label: 'Mot de passe',
              controller: _password,
              error: _tried ? _passwordError : null,
              textInputAction: TextInputAction.done,
              onSubmitted: (_) => _submit(),
            ),
            TextButton(onPressed: () => context.push('/mot-de-passe-oublie'), child: const Text('Mot de passe oublié ?')),
          ],
        ),
        SubmitButton(label: 'Se connecter', loading: _busy, onPressed: _submit),
      ],
    );
  }
}
