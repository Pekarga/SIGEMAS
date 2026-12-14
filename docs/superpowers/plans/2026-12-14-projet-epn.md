# Projet de masse salariale de l'EPN : plan

**Objectif (ABDEL, 14/12)** : enregistrer le projet N+1 proposé par l'EPN, compte par compte, depuis un fichier Excel, PDF ou Word (ou à la main), le comparer au projet retenu par la DCB, et pouvoir partir de ce projet quand rien n'est saisi.

**Existant** : la ligne de budget a déjà un montant « Demande de l'EPN » (saisie à la main, colonne de la fiche, des états et du récapitulatif). Le plan s'appuie dessus.

## Tâches

1. **Lecture des fichiers Word** (`LecteurTableaux`) : `.docx` lu par DocumentFormat.OpenXml. Chaque ligne de tableau qui contient un code de compte à 6 chiffres est retenue. Les colonnes sont numérotées dans l'ordre des cellules, et leur intitulé vient de la première ligne du tableau. La population est lue dans les lignes ou paragraphes de titre. Test : `LireWord_LignesDeComptesEtColonnes`.
2. **Import « Projet de l'EPN »** : `TypeImport.ProjetEpn`, `Donnee.Demande`, colonne par défaut = la première colonne de montants. L'intégration remplit `LigneBudgetSaisie.Demande` sans toucher au voté, à l'actuel ni à l'exécution. Le journal le note « Projet de l'EPN ». Tests : `ImporterProjetEpn_RemplitLaDemandeSeulement`, `ImporterProjetEpn_Word`.
3. **Écart** : `LigneFiche.Ecart = Projet − Demande` et `TotalFiche.Ecart`, affichés dans la fiche et dans les états Excel et PDF. Test : `Ecart_ProjetMoinsDemande`.
4. **Partir du projet de l'EPN** : `ServiceBudget.ReprendreProjetEpn(exerciceId, epnId)` met, sur chaque compte où la demande est non nulle, `Ajustement = Demande − Projection`, avec l'observation « Repris du projet de l'EPN ». Le chargé d'étude de l'EPN y a droit, l'opération est journalisée et elle est refusée si la fiche est validée. Tests : `ReprendreProjetEpn_ProjetEgalDemande`, `ReprendreProjetEpn_EpnNonAffecte_Refuse`.
5. **Écrans** : le type « Projet de l'EPN (Excel, PDF ou Word) » dans les imports, avec un filtre de fichier qui accepte le `.docx`. Bouton « Partir du projet de l'EPN » dans la fiche, avec confirmation.
