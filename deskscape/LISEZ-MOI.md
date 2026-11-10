# DeskScape — un paysage vivant autour de vos icônes (Windows)

DeskScape remplace le fond d'écran de Windows par un paysage animé qui **pousse autour
de vos icônes** : chaque groupe d'icônes devient une île, une clairière ou un nuage.
Déplacez une icône ou créez un fichier : le rivage, la forêt ou les nuages se
redessinent en douceur.

## Thèmes (13)

Prairie · Plage · Lagon · Lac · Ciel · Océan · Forêt · Forêt rose · Automne · Hiver ·
Désert · Étang · Carte ancienne

Choix depuis la fenêtre **« Choisissez votre paysage. »** (double-clic sur l'icône de
DeskScape dans la zone de notification, près de l'horloge).

## Récupérer le programme (sans rien installer)

1. Onglet **Actions** du dépôt GitHub → workflow **DeskScape (Windows)**.
   Il se lance tout seul à chaque modification du dossier `deskscape/`
   (ou bouton **Run workflow**).
2. Quand c'est vert, ouvre l'exécution et télécharge l'artefact **DeskScape-Windows**
   (un zip qui contient `DeskScape.exe`).
3. Dézippe et lance `DeskScape.exe`. Windows SmartScreen peut afficher
   « Windows a protégé votre ordinateur » (le programme n'est pas signé) :
   **Informations complémentaires → Exécuter quand même**.

Windows 10 et 11, 64 bits. Aucune installation : le `.exe` contient tout.

## Utilisation

- **Double-clic** sur l'icône dans la zone de notification : galerie des paysages.
- **Clic droit** : changer de thème, pause, tester dans une fenêtre, quitter.
- Dans la galerie : *Cycle jour / nuit* (le paysage suit l'heure réelle, lucioles
  et étoiles le soir), *Lancer au démarrage*, *Pause*, *Fluidité* (15 / 30 / 60 images/s).
- Pour tester sans toucher au bureau : `DeskScape.exe --apercu`
  (glisser les fausses icônes à la souris, clic droit pour en ajouter, touches 1 à 9
  pour les thèmes, N pour la nuit).

## Discret et respectueux

- DeskScape lit **uniquement la position** des icônes, jamais leur nom ni le contenu
  des fichiers, et n'envoie rien sur Internet.
- L'animation se met **en pause automatiquement** quand une fenêtre agrandie ou un jeu
  en plein écran recouvre le bureau, et quand la session est verrouillée.
- À la fermeture, votre fond d'écran Windows d'origine revient.
- Seul l'écran principal est décoré pour l'instant.

## Antivirus

Comme tout fond d'écran animé, DeskScape lit la position des icônes dans l'Explorateur
et peut démarrer avec Windows. Certains antivirus peuvent donc le signaler. Le code
source complet est dans ce dossier.

## Code

| Fichier | Rôle |
|---|---|
| `src/Scene.cs` | moteur : champ calculé depuis les icônes, transitions, lumière, nuages, dessin lissé |
| `src/Themes.cs` | les 13 paysages |
| `src/Upscaler.cs` | agrandissement lissé du rendu à la taille de l'écran |
| `src/DesktopHost.cs` | fenêtre derrière les icônes, lecture des positions, détection plein écran |
| `src/Engine.cs` | boucle d'animation sur un fil séparé |
| `src/ThemePickerForm.cs` | galerie « Choisissez votre paysage. » |
| `src/TrayApp.cs` | icône de notification, réglages, surveillance du bureau |
| `src/PreviewForm.cs` | fenêtre de test |
