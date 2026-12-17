# Session Launcher

Outil Windows **portable** (aucune installation) qui lance, en un seul clic, une liste
d'applications dans l'ordre que vous choisissez — puis referme, sur demande, toutes
les applications lancées ainsi que leurs processus liés.

## Fonctionnalités

- **Lancer tout** : démarre, l'une après l'autre, toutes les applications cochées,
  avec un délai réglable entre chaque lancement.
- **Tout fermer** : referme chaque application lancée et **tous ses processus
  enfants** (les processus « liés » sont détectés pendant les premières secondes
  après le lancement, puis à la fermeture via l'arbre de processus).
- **Réordonnancement** : glisser-déposer d'une ligne, ou boutons ▲ / ▼.
- **Zone de notification** : après le lancement, la fenêtre se réduit automatiquement
  près de l'horloge (info-bulle avec le nombre de processus suivis). Un clic sur
  l'icône réaffiche la fenêtre ; menu contextuel : Afficher, Tout fermer, Quitter.
- **Par application** : lancement individuel (▶), modification (✎), suppression (✕),
  case à cocher pour l'inclure ou non dans « Lancer tout »,
  et option **« Lancer en arrière-plan »** (le processus démarre avec sa fenêtre
  masquée ; certaines applications ignorent ce réglage et s'affichent quand même).
- **Portabilité** : un seul fichier `SessionLauncher.exe`, sans installation ;
  la configuration est enregistrée dans `session-launcher.json`, à côté de l'exécutable
  (ou dans `%APPDATA%\SessionLauncher\` si le dossier n'est pas accessible en écriture).
  **Un dossier = un lanceur** : copiez l'exe dans plusieurs dossiers pour disposer
  de plusieurs listes indépendantes (une par activité), chacune avec sa propre session.

## Télécharger le programme

Le dépôt ne contient pas l'exécutable compilé : il est produit par l'intégration continue.

1. Ouvrir l'onglet **Actions** du dépôt.
2. Cliquer sur le dernier workflow **build** (branche `main`).
3. Dans la section **Artifacts**, télécharger **SessionLauncher-win-x64**.
4. Placer `SessionLauncher.exe` où vous voulez (par exemple `D:\Outils\`) et le lancer
   par double-clic. Aucune installation, aucune écriture dans le registre.

À la première exécution, Windows SmartScreen peut afficher un avertissement
(l'exécutable n'est pas signé) : cliquer sur « Informations complémentaires »
puis « Exécuter quand même ».

## Utilisation

1. Cliquer sur **Ajouter** pour déclarer chaque application
   (nom, chemin de l'exécutable, arguments et dossier de travail facultatifs).
2. Cocher les applications à lancer ensemble, ajuster l'ordre et le délai.
   La liste est enregistrée automatiquement (ou via le bouton **Enregistrer**).
3. Cliquer sur **Lancer tout** : les applications démarrent l'une après l'autre
   (sans confirmation), puis la fenêtre se réduit dans la zone de notification.
4. À la fin de votre activité, cliquer sur **Tout fermer** (bouton ou menu de
   l'icône de notification, après confirmation) : chaque application lancée
   et ses processus liés sont refermés, et la fenêtre se réaffiche. La fermeture
   est également proposée automatiquement à la sortie du programme si une session
   est encore active.

## Fichier de configuration

`session-launcher.json`, à côté de l'exécutable :

```json
{
  "LaunchDelayMs": 1500,
  "ChildWatchSeconds": 10,
  "Apps": [
    {
      "Id": "…",
      "Name": "Navigateur",
      "ExecutablePath": "C:\\Program Files\\Mozilla Firefox\\firefox.exe",
      "Arguments": "",
      "WorkingDirectory": "",
      "Enabled": true,
      "WatchChildren": true,
      "LaunchInBackground": false
    }
  ]
}
```

Les anciens fichiers de configuration (version 1.0 à plat ou version 1.1 avec
profils) sont migrés automatiquement : la version 1.2 utilise la liste des
applications du profil qui était actif.

- `LaunchDelayMs` : délai (ms) entre deux lancements.
- `ChildWatchSeconds` : durée (s) de détection des processus enfants après chaque
  lancement — utile pour les applications dont le lanceur initial se referme
  aussitôt au profit d'un vrai processus.
- `WatchChildren` : par application, activer ou non cette détection.

## Compilation

Le projet WPF se compile sous Windows uniquement (la bibliothèque `SessionLauncher.Core`
et les tests se compilent partout) :

```bash
dotnet test tests/SessionLauncher.SelfTest
dotnet publish src/SessionLauncher.App -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

Le workflow GitHub Actions `.github/workflows/build.yml` exécute ces étapes à chaque
push et publie l'artefact ; un tag `v*` crée une version avec l'exécutable en pièce jointe.

## Structure

```
src/SessionLauncher.Core        logique métier (modèles, réglages, session, tests intégrés)
src/SessionLauncher.App         interface graphique WPF (Windows)
tests/SessionLauncher.SelfTest  exécuteur de tests autonome (aucune dépendance externe)
```
