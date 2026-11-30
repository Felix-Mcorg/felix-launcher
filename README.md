# felix-launcher

Le Felix Launcher : un launcher Minecraft pour **Windows, Linux et macOS**.
Écran principal : un décor animé (grand arbre en blocs, aux couleurs de la saison ou de la fête du moment) et un seul bouton **JOUER**.
Tout le reste (pseudo, mémoire, apparence, serveur, mods, journal, installation) est dans **Paramètres**.
Le launcher est prévu pour **un seul serveur** (Felix Factory) : il n'y a pas d'option pour en ajouter d'autres.

## Thèmes (saisons et fêtes)
En mode « Automatique » (Paramètres > Apparence), le décor, les particules et les couleurs de l'interface suivent la date :

| Thème | Quand | Décor |
|---|---|---|
| Printemps | 20 mars - 20 juin | cerisier en fleurs, pétales |
| Été | 21 juin - 22 septembre | feuillage vert, ciel bleu, lucioles, fleurs |
| Automne | 23 septembre - 20 décembre | feuilles orange qui tombent |
| Hiver | 21 décembre - 19 mars | neige, lune, arbre givré |
| Noël | 1er - 26 décembre | guirlandes qui clignotent, cadeaux, neige |
| Nouvel An | 27 décembre - 3 janvier | nuit, confettis, feux d'artifice |
| Nouvel An chinois | 2 jours avant - 15 jours après (date variable) | lanternes rouges, feux d'artifice, rouge et or |
| Saint-Valentin | 12 - 14 février | cœurs qui montent |
| Pâques | vendredi - lundi de Pâques | œufs dans l'herbe, couleurs pastel |
| Halloween | 24 octobre - 1er novembre | grande lune orange, citrouilles, chauves-souris |
| Fête nationale | 12 - 14 juillet | nuit, feux d'artifice bleu-blanc-rouge |

Les fêtes passent avant les saisons. Le joueur peut aussi imposer un thème. Les dates sont dans `src/Felix.Core/Themes/ThemeCatalog.cs`,
les couleurs et décorations dans `src/Felix.Launcher/Controls/SceneTheme.cs`.

## Logo
`python tools/make_logo.py` redessine `Assets/logo.png` et `logo.ico` (cerisier en blocs).

## Installer / mettre à jour
Les joueurs n'ont **pas** besoin de ce dépôt : ils utilisent le démarreur
(https://github.com/Felix-Mcorg/felix-launcher-bootstrap/releases/latest), qui installe et met à jour le launcher.

## Numéro de version (automatique)
Chaque envoi sur `main` publie une release : `VERSION` (ex. `1.0`) + numéro d'exécution → `1.0.1`, `1.0.2`…
Le numéro est injecté à la compilation (`-p:Version=…`) : il apparaît dans Paramètres > Installation
et sert à proposer les mises à jour. Pour passer à `1.1.x`, modifie le fichier `VERSION`.
Lancé depuis le code source, le launcher affiche « dev » (et ne propose aucune mise à jour).

## Plateformes publiées
| Fichier de la release | Système |
|---|---|
| `FelixLauncher-win-x64.zip` | Windows 64 bits |
| `FelixLauncher-linux-x64.zip` | Linux 64 bits (Ubuntu, Fedora, Arch, Steam Deck…) |
| `FelixLauncher-osx-arm64.zip` | macOS Apple Silicon (M1 et plus) |
| `FelixLauncher-osx-x64.zip` | macOS Intel |

Chaque zip a son `.sha256`. Linux ARM n'est pas publié : Mojang ne fournit pas de Java pour cette plateforme.

### Linux : paquets nécessaires
Une interface graphique X11 ou Wayland (XWayland) et `fontconfig`. Sur Ubuntu/Debian :
`sudo apt install libfontconfig1 libx11-6 libice6 libsm6`. Des pilotes OpenGL sont nécessaires pour Minecraft.

## Windows signale un virus ?
Faux positif courant pour un programme non signé. Voir la section dédiée dans le README du démarreur
(`felix-launcher-bootstrap`) : causes, ce qui a été corrigé, et comment obtenir une signature.

## Développer
SDK **.NET 10** : `dotnet test` puis `dotnet run --project src/Felix.Launcher`.

## Où sont les fichiers ?
| | Windows | macOS | Linux |
|---|---|---|---|
| Installation | `%LOCALAPPDATA%\FelixLauncher` | `~/Library/Application Support/FelixLauncher` | `~/.local/share/FelixLauncher` |
| Jeu (mods, mondes) | `Documents\FelixLauncher\<serveur>` | `~/Documents/FelixLauncher/<serveur>` | `~/Documents/FelixLauncher/<serveur>` |
| Journaux | `<installation>/logs/launcher.log`, `crash.log` | idem | idem |

## Arguments donnés par le démarreur
`--bootstrapped`, `--install-root <dossier>`, `--bootstrapper <chemin>`, `--bootstrap-version <v>`,
`--bootstrap-config <chemin de bootstrap.json>`. Voir le README de `felix-launcher-bootstrap`.
