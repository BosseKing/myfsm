# myFsm — application mobile (Flutter, Android et iOS)

Même plateforme que le site : même API, mêmes règles, même design system (jetons repris de `web/src/styles.css`).

> **Identifiant de l'appli : `tn.myfsm.app` — provisoire, pour le développement.**
> Il devient définitif à la première publication sur le Play Store / l'App Store (et dans Firebase).
> À confirmer avant toute publication : `android/app/build.gradle.kts` (`applicationId`) et
> `ios/Runner.xcodeproj/project.pbxproj` (`PRODUCT_BUNDLE_IDENTIFIER`).

## Organisation

```
lib/
  core/        API (client généré + session), thème (jetons), navigation, stockage, composants communs
  features/    auth, home (Aujourd'hui + fil), timetable, rooms, notifications, me, shell (onglets, menu)
```

- **Riverpod** (état), **go_router** (navigation : mêmes chemins que le site, un lien de notification ouvre le
  bon écran), **dio** (requêtes).
- **Session** : jeton d'accès en mémoire ; cookie de session chiffré dans le coffre du téléphone (Keychain /
  Keystore) ; renouvellement automatique sur 401, un seul à la fois (jeton à usage unique).
- **Hors connexion** : chaque semaine d'emploi du temps consultée est gardée sur le téléphone ; sans réseau,
  l'écran affiche « Hors connexion · Mis à jour le … ».
- Pages des lots suivants : « Bientôt dans l'appli », avec un bouton qui ouvre la même page sur le site.

## Lancer l'appli sur un téléphone Android (développement)

Le site local doit tourner (`docker compose up -d` à la racine du dépôt) et le téléphone doit être sur le même
Wi-Fi que le PC.

1. Adresse IP du PC : `ipconfig` → « Adresse IPv4 » de la carte Wi-Fi (ex. `192.168.1.20`).
2. Téléphone branché en USB, débogage USB activé (voir `docs/TESTS-MANUELS.md`, section 28).
3. `flutter run --dart-define=API_BASE_URL=http://192.168.1.20:3000`

L'adresse du serveur se change aussi **dans l'appli**, sans recompiler : lien « Serveur : … » (premier écran,
connexion, Moi), bouton « Tester » puis « Enregistrer ». Ce réglage n'existe que dans les versions de
développement : la version publiée utilise toujours l'adresse de compilation.

En développement seulement, l'appli accepte le http (réglage du manifeste `debug`) ; la version finale n'accepte
que https. **Images** : les adresses du stockage sont signées avec leur hôte ; pour qu'elles s'ouvrent sur le
téléphone, mettre dans `.env` du serveur `STORAGE_PUBLIC_URL=http://<IP du PC>:9000` puis `docker compose up -d api`.

## Client API

Généré depuis `../web/openapi/v1.json` (même source que le client TypeScript du web). Après un changement d'API :

```
dart run swagger_parser
dart run build_runner build --delete-conflicting-outputs
```

## Tests

```
flutter analyze
flutter test
```

Captures des écrans (revue de design, données d'exemple, clair et sombre) dans `test/captures/` (non versionnées) :

```
flutter test test/captures_test.dart --update-goldens --dart-define=CAPTURES=true
```

## Compilation

- Android (debug) : `flutter build apk --debug --dart-define=API_BASE_URL=http://192.168.1.20:3000`
- iOS : sur Codemagic (macOS), `.ipa` non signé, signé ensuite avec Sideloadly (identifiant Apple gratuit).
