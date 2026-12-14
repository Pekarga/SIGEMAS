# Échanges par messagerie entre les deux éditions : plan de mise en œuvre

> Exécution « native » (choix d'ABDEL pour ce projet), TDD à chaque tâche.

**But :** le chargé d'étude envoie le paquet de son EPN au chef d'équipe par un brouillon de mail Outlook ; le chef renvoie un fichier de retour (décisions, motifs, cadrage, EPN affectés) ; un double-clic sur la pièce jointe l'intègre.

**Conception validée par ABDEL le 14/12** (« oui ») : messagerie Outlook, l'envoi reste un clic de l'utilisateur.

## Contraintes
- Pas de serveur ; chaque poste garde sa base locale (décision du 11/12).
- SIGEMAS n'envoie jamais de mail lui-même : il prépare un brouillon `.eml` (en-tête `X-Unsent: 1`) que la messagerie ouvre en mode rédaction.
- Chaque fichier échangé porte une empreinte SHA-256 vérifiée avant d'écrire quoi que ce soit.
- Dépôt public : pas de vraies données dans les tests.

## Tâches
1. **Adresses** : `Utilisateur.Courriel`, `Utilisateur.CourrielChef` (migration `Courriels`) ; `ServiceComptes.DefinirCourriel(utilisateurId, courriel)` (soi-même ou chef d'équipe), `DefinirCourrielChef(courriel)` (soi-même). Adresse refusée sans « @ ».
2. **Brouillon** : `BrouillonMail.Creer(a, objet, corps, nomPiece, piece) -> byte[]` (MIME multipart, UTF-8, pièce en base64). Test : en-têtes, objet encodé, pièce décodée identique.
3. **Retour** : fichier `.sgr` (zip : manifeste + retour.json, empreinte). `ServiceRetours.Exporter(exerciceId, codeEpn)` réservé au chef : destinataire = chargé d'étude affecté à l'EPN et membre de son équipe ; contenu = décisions (dernière version de fiche de chaque EPN du chargé), cadrage de l'exercice, EPN affectés. `Importer(octets)` : destinataire = utilisateur connecté, exercice ouvert sur le poste ; crée les EPN manquants et les affectations, enregistre les décisions (nouvelle table `DecisionsChef`, une par EPN, remplacée à chaque retour) et le cadrage ; journalisé.
4. **Écrans** : fiche → « Envoyer au chef d'équipe » ; accueil (chef) → « Envoyer le retour au chargé d'étude » sur l'EPN choisi ; accueil (chargé) → « Importer un retour du chef… » ; fiche → décision du chef affichée ; compte → adresses. `IDialogues.Ouvrir(chemin)` ouvre le brouillon.
5. **Double-clic** : argument de ligne de commande `.sgp`/`.sgr` intégré après la connexion ; installateur : `.sgp` associé à l'édition chef d'équipe, `.sgr` à l'édition chargé d'étude (HKCU, sans droits administrateur).
6. **Version 1.3.0**, historique, CI.

## Choix faits (réversibles)
- La décision du chef est affichée sur le poste du chargé mais ne verrouille pas sa fiche (la validation fait foi sur le poste du chef).
- Le retour concerne tous les EPN du chargé affecté à l'EPN choisi.
