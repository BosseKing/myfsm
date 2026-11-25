import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

/// Onglets du bas, comme le site sur téléphone : Accueil · Emploi · Réseau · Ressources · Menu.
/// Onglet actif : icône pleine et couleur d'accent, sans pastille ni trait.
class AppShell extends StatelessWidget {
  const AppShell({super.key, required this.shell});
  final StatefulNavigationShell shell;

  static const _tabs = [
    (Icons.home_outlined, Icons.home, 'Accueil'),
    (Icons.calendar_today_outlined, Icons.calendar_today, 'Emploi'),
    (Icons.people_outline, Icons.people, 'Réseau'),
    (Icons.menu_book_outlined, Icons.menu_book, 'Ressources'),
    (Icons.menu, Icons.menu, 'Menu'),
  ];

  @override
  Widget build(BuildContext context) => Scaffold(
        body: shell,
        bottomNavigationBar: DecoratedBox(
          decoration: BoxDecoration(border: Border(top: BorderSide(color: Theme.of(context).dividerColor))),
          child: NavigationBar(
            selectedIndex: shell.currentIndex,
            // Un second appui sur l'onglet actif revient au début de l'onglet.
            onDestinationSelected: (i) => shell.goBranch(i, initialLocation: i == shell.currentIndex),
            destinations: [
              for (final (icon, selected, label) in _tabs)
                NavigationDestination(icon: Icon(icon), selectedIcon: Icon(selected), label: label),
            ],
          ),
        ),
      );
}
