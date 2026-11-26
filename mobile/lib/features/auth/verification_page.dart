import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_error.dart';
import '../../core/api/generated/export.dart';
import '../../core/auth/session.dart';
import '../../core/theme/tokens.dart';
import '../../core/widgets/feedback.dart';
import 'register_page.dart' show universityDomain;

/// Vérifier son compte : code à 6 chiffres envoyé sur l'adresse universitaire (comme le web).
class VerificationPage extends ConsumerStatefulWidget {
  const VerificationPage({super.key});

  @override
  ConsumerState<VerificationPage> createState() => _VerificationPageState();
}

class _VerificationPageState extends ConsumerState<VerificationPage> {
  final _local = TextEditingController(), _code = TextEditingController();
  bool _sent = false, _busy = false, _tried = false;
  DateTime? _resendAt;
  Timer? _timer;
  Object? _error;

  @override
  void dispose() {
    _timer?.cancel();
    _local.dispose();
    _code.dispose();
    super.dispose();
  }

  int get _wait => _resendAt == null ? 0 : _resendAt!.difference(DateTime.now()).inSeconds.clamp(0, 3600);

  void _startTimer(DateTime at) {
    _resendAt = at;
    _timer?.cancel();
    _timer = Timer.periodic(const Duration(seconds: 1), (t) {
      if (!mounted || _wait == 0) t.cancel();
      if (mounted) setState(() {});
    });
  }

  Future<void> _send() async {
    setState(() => _tried = true);
    if (_local.text.trim().isEmpty) return;
    setState(() { _busy = true; _error = null; });
    try {
      final r = await guard(ref.read(apiProvider).verification.sendUniversityVerificationCode(
            body: StartUniversityVerificationRequest(universityEmail: '${_local.text.trim().toLowerCase()}@$universityDomain'),
          ));
      if (!mounted) return;
      _startTimer(r.resendAvailableAt.toLocal());
      setState(() { _sent = true; _tried = false; });
    } on ApiError catch (e) {
      if (!mounted) return;
      if (e.code == 'code_resend_too_soon') _startTimer(DateTime.now().add(const Duration(seconds: 60)));
      setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _confirm() async {
    setState(() => _tried = true);
    if (_code.text.trim().length != 6) return;
    setState(() { _busy = true; _error = null; });
    try {
      final auth = await guard(ref.read(apiProvider).verification.confirmUniversityVerification(
            body: ConfirmUniversityVerificationRequest(code: _code.text.trim()),
          ));
      ref.read(sessionProvider.notifier).apply(auth);
      if (mounted) {
        showToast(context, 'Compte vérifié : bienvenue sur myFsm !');
        context.go('/');
      }
    } catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    return Scaffold(
      appBar: AppBar(title: const Text('Vérifier mon compte')),
      body: ListView(
        padding: const EdgeInsets.all(Space.s4),
        children: [
          Text('Un code à 6 chiffres sera envoyé sur votre adresse universitaire.', style: Theme.of(context).textTheme.bodySmall),
          const SizedBox(height: Space.s4),
          if (_error != null) ...[ErrorBox(_error), const SizedBox(height: Space.s4)],
          TextField(
            controller: _local,
            keyboardType: TextInputType.emailAddress,
            autocorrect: false,
            decoration: InputDecoration(
              labelText: 'Adresse universitaire',
              suffixText: '@$universityDomain',
              suffixStyle: TextStyle(color: t.textSecondary),
              errorText: !_sent && _tried && _local.text.trim().isEmpty ? 'Indiquez votre identifiant universitaire.' : null,
            ),
          ),
          const SizedBox(height: Space.s3),
          OutlinedButton(
            onPressed: _busy || _wait > 0 ? null : _send,
            child: Text(_wait > 0 ? 'Renvoyer le code dans $_wait s' : (_sent ? 'Renvoyer le code' : 'Envoyer le code')),
          ),
          if (_sent) ...[
            const SizedBox(height: Space.s5),
            TextField(
              controller: _code,
              keyboardType: TextInputType.number,
              autofillHints: const [AutofillHints.oneTimeCode],
              inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(6)],
              decoration: InputDecoration(
                labelText: 'Code reçu',
                errorText: _tried && _code.text.trim().length != 6 ? 'Le code contient 6 chiffres.' : null,
              ),
              onSubmitted: (_) => _confirm(),
            ),
            const SizedBox(height: Space.s3),
            FilledButton(onPressed: _busy ? null : _confirm, child: const Text('Vérifier mon compte')),
          ],
        ],
      ),
    );
  }
}
