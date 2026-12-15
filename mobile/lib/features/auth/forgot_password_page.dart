import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/generated/export.dart';
import '../../core/widgets/feedback.dart';
import '../../core/widgets/fields.dart';
import 'auth_scaffold.dart';

/// Mot de passe oublié : e-mail → code reçu par e-mail + nouveau mot de passe (comme le web).
class ForgotPasswordPage extends ConsumerStatefulWidget {
  const ForgotPasswordPage({super.key});

  @override
  ConsumerState<ForgotPasswordPage> createState() => _ForgotPasswordPageState();
}

class _ForgotPasswordPageState extends ConsumerState<ForgotPasswordPage> {
  final _email = TextEditingController(), _code = TextEditingController(), _password = TextEditingController();
  bool _sent = false, _tried = false, _busy = false;
  Object? _error;

  @override
  void dispose() {
    for (final c in [_email, _code, _password]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _run(Future<void> Function() action) async {
    setState(() { _busy = true; _error = null; });
    try {
      await action();
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _send() async {
    setState(() => _tried = true);
    if (_email.text.trim().isEmpty) return;
    await _run(() async {
      await guard(ref.read(apiProvider).auth.forgotPassword(body: ForgotPasswordRequest(email: _email.text.trim())));
      if (mounted) setState(() { _sent = true; _tried = false; });
    });
  }

  Future<void> _reset() async {
    setState(() => _tried = true);
    if (_code.text.trim().length != 6 || _password.text.length < 8) return;
    await _run(() async {
      await guard(ref.read(apiProvider).auth.resetPassword(
            body: ResetPasswordRequest(email: _email.text.trim(), code: _code.text.trim(), newPassword: _password.text, confirmPassword: _password.text),
          ));
      if (mounted) context.go('/connexion', extra: 'Mot de passe modifié : vous pouvez vous connecter.');
    });
  }

  @override
  Widget build(BuildContext context) {
    return AuthScaffold(
      title: 'Mot de passe oublié',
      lede: _sent ? 'Si un compte existe pour ${_email.text.trim()}, un code à 6 chiffres vient d\'être envoyé.' : 'Un code vous sera envoyé par e-mail.',
      footer: TextButton(onPressed: () => context.go('/connexion'), child: const Text('Retour à la connexion')),
      children: [
        if (_error != null) ErrorBox(_error),
        if (!_sent) ...[
          AppTextField(
            label: 'E-mail personnel',
            controller: _email,
            keyboardType: TextInputType.emailAddress,
            autofillHints: const [AutofillHints.email],
            error: _tried && _email.text.trim().isEmpty ? 'Indiquez votre e-mail.' : null,
            onSubmitted: (_) => _send(),
          ),
          SubmitButton(label: 'Envoyer le code', loading: _busy, onPressed: _send),
        ] else ...[
          AppTextField(
            label: 'Code reçu',
            controller: _code,
            keyboardType: TextInputType.number,
            autofillHints: const [AutofillHints.oneTimeCode],
            inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(6)],
            error: _tried && _code.text.trim().length != 6 ? 'Le code contient 6 chiffres.' : null,
          ),
          PasswordField(
            label: 'Nouveau mot de passe',
            controller: _password,
            newPassword: true,
            hint: '8 caractères minimum.',
            error: _tried && _password.text.length < 8 ? '8 caractères minimum.' : null,
            onSubmitted: (_) => _reset(),
          ),
          SubmitButton(label: 'Changer le mot de passe', loading: _busy, onPressed: _reset),
        ],
      ],
    );
  }
}
