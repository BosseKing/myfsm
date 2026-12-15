import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../config.dart';
import '../server.dart';
import '../theme/tokens.dart';

/// Lien « Serveur : 192.168.1.20:3000 » (développement seulement) qui ouvre le réglage de l'adresse.
class ServerLink extends ConsumerWidget {
  const ServerLink({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    if (!Server.editable) return const SizedBox.shrink();
    final url = ref.watch(serverUrlProvider);
    return TextButton.icon(
      onPressed: () => showServerSettings(context),
      icon: const Icon(Icons.dns_outlined, size: 18),
      label: Text('Serveur : ${Uri.parse(url).authority}'),
      style: TextButton.styleFrom(foregroundColor: context.tokens.textSecondary),
    );
  }
}

Future<void> showServerSettings(BuildContext context) => showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (_) => const _ServerSheet(),
    );

class _ServerSheet extends ConsumerStatefulWidget {
  const _ServerSheet();

  @override
  ConsumerState<_ServerSheet> createState() => _ServerSheetState();
}

enum _Check { none, running, ok, failed }

class _ServerSheetState extends ConsumerState<_ServerSheet> {
  late final _url = TextEditingController(text: ref.read(serverUrlProvider));
  _Check _check = _Check.none;
  String? _error;

  @override
  void dispose() {
    _url.dispose();
    super.dispose();
  }

  void _fail(String message) => setState(() {
        _check = _Check.failed;
        _error = message;
      });

  /// Ferme la fenêtre PUIS change d'adresse : le changement recrée la session (déconnexion, retour à
  /// l'accueil) et retire la page sous la fenêtre ; fermer après ferait planter l'appli (contexte détruit).
  Future<void> _apply(Future<void> Function(ServerUrlNotifier) change) async {
    final notifier = ref.read(serverUrlProvider.notifier);
    Navigator.pop(context);
    await change(notifier);
  }

  /// Le serveur répond-il ? (réglages publics, sans compte, 5 s au plus).
  Future<bool> _test(String url) async {
    setState(() {
      _check = _Check.running;
      _error = null;
    });
    try {
      final dio = Dio(BaseOptions(connectTimeout: const Duration(seconds: 5), receiveTimeout: const Duration(seconds: 5)));
      final r = await dio.get<Map<String, dynamic>>('$url/api/app/config');
      final ok = r.statusCode == 200 && r.data?.containsKey('fsmBranding') == true;
      if (!mounted) return ok;
      setState(() {
        _check = ok ? _Check.ok : _Check.failed;
        _error = ok ? null : "Ce serveur ne répond pas comme myFsm.";
      });
      return ok;
    } on DioException catch (e) {
      if (!mounted) return false;
      setState(() {
        _check = _Check.failed;
        _error = e.response == null
            ? 'Serveur injoignable. Vérifiez l\'adresse IP du PC, que le téléphone est sur le même Wi-Fi et que le port est ouvert.'
            : 'Le serveur a répondu ${e.response!.statusCode}.';
      });
      return false;
    }
  }

  Future<void> _save() async {
    final url = Server.normalize(_url.text);
    if (url == null) {
      _fail('Adresse invalide (ex. http://192.168.1.20:3000).');
      return;
    }
    _url.text = url;
    if (!await _test(url) || !mounted) return;
    await _apply((n) => n.set(url));
  }

  @override
  Widget build(BuildContext context) {
    final t = context.tokens;
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: EdgeInsets.fromLTRB(Space.s5, 0, Space.s5, Space.s5 + MediaQuery.viewInsetsOf(context).bottom),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text('Adresse du serveur', style: text.titleLarge),
          const SizedBox(height: Space.s1),
          Text(
            "Développement. Téléphone branché en USB (adb reverse tcp:3000 et tcp:9000) : http://localhost:3000. "
            'Par Wi-Fi (même réseau que le PC) : l\'adresse IP du PC (ipconfig → Adresse IPv4) et le port du site, ex. http://192.168.1.20:3000.',
            style: text.bodySmall,
          ),
          const SizedBox(height: Space.s4),
          TextField(
            controller: _url,
            keyboardType: TextInputType.url,
            autocorrect: false,
            decoration: InputDecoration(
              labelText: 'Adresse',
              errorText: _check == _Check.failed ? _error : null,
              helperText: _check == _Check.ok ? 'Le serveur répond.' : null,
              helperStyle: TextStyle(color: t.mintInk, fontWeight: FontWeight.w600),
            ),
            onSubmitted: (_) => _save(),
          ),
          const SizedBox(height: Space.s4),
          Row(children: [
            OutlinedButton(
              onPressed: _check == _Check.running
                  ? null
                  : () {
                      final url = Server.normalize(_url.text);
                      url == null ? _fail('Adresse invalide (ex. http://192.168.1.20:3000).') : _test(url);
                    },
              child: const Text('Tester'),
            ),
            const SizedBox(width: Space.s3),
            Expanded(
              child: FilledButton(
                onPressed: _check == _Check.running ? null : _save,
                child: _check == _Check.running
                    ? SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: t.onAccent))
                    : const Text('Enregistrer'),
              ),
            ),
          ]),
          if (ref.watch(serverUrlProvider) != apiBaseUrl)
            TextButton(
              onPressed: () => _apply((n) => n.reset()),
              child: Text('Revenir à l\'adresse par défaut ($apiBaseUrl)'),
            ),
        ],
      ),
    );
  }
}
