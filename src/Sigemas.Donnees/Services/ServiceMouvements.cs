using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;

namespace Sigemas.Donnees.Services;

/// <summary>M4/M5 : saisie des mouvements ; RG-09 : pièce obligatoire pour valider.</summary>
public class ServiceMouvements(SigemasContext db)
{
    public MouvementSaisi Ajouter(int campagneId, int epnId, int? agentId, Mouvement m)
    {
        var campagne = db.Campagnes.SingleOrDefault(c => c.Id == campagneId)
            ?? throw new ErreurMetier($"Campagne {campagneId} introuvable.");
        if (!db.Epns.Any(e => e.Id == epnId && e.CampagneId == campagneId))
            throw new ErreurMetier("Cet EPN n'appartient pas à la campagne choisie.");
        Droits.ExigerSaisie(db, epnId);
        ServiceControles.ControlerAjout(campagne.Parametres, agentId, m);
        if (agentId is int a && !db.Agents.Any(x => x.Id == a && x.EpnId == epnId))
            throw new ErreurMetier("Cet agent n'appartient pas à l'EPN choisi.");

        // Rejette tout de suite une saisie invalide, et un compte hors nomenclature qui rendrait la fiche incalculable.
        var resultat = MoteurCalcul.Calculer(m, campagne.Parametres);
        foreach (var cle in resultat.Total.Lignes.Keys)
            if (!db.Comptes.Any(c => c.Code == cle.Code && c.Population == cle.Population))
                throw new CompteInconnu(cle);
        var saisi = new MouvementSaisi
        {
            CampagneId = campagneId, EpnId = epnId, AgentId = agentId, Type = m.Type, Sens = m.Sens,
            Statut = StatutMouvement.Brouillon, DonneesJson = MouvementSaisi.EnJson(m), CreeLe = DateTime.UtcNow,
            CreePar = Droits.Exiger(db).UtilisateurId,
        };
        db.Mouvements.Add(saisi);
        db.SaveChanges();
        return saisi;
    }

    public void JoindrePiece(int mouvementId, string nomFichier, byte[] contenu)
    {
        if (contenu.Length == 0) throw new ErreurMetier("La pièce justificative est vide.");
        var m = Charger(mouvementId);
        var piece = db.Pieces.SingleOrDefault(p => p.MouvementId == mouvementId);
        if (piece is null)
            db.Pieces.Add(new PieceJustificative { CampagneId = m.CampagneId, MouvementId = mouvementId, NomFichier = nomFichier, Contenu = contenu });
        else
            (piece.NomFichier, piece.Contenu) = (nomFichier, contenu);
        db.SaveChanges();
    }

    public void Valider(int mouvementId)
    {
        var m = Charger(mouvementId);
        if (m.Statut == StatutMouvement.Annule) throw new ErreurMetier("Ce mouvement est annulé.");
        if (!db.Pieces.Any(p => p.MouvementId == mouvementId))
            throw new ErreurMetier("Pièce justificative obligatoire pour valider le mouvement.");
        m.Statut = StatutMouvement.Valide;
        db.SaveChanges();
    }

    /// <summary>Annule un mouvement en gardant sa trace et sa pièce ; il ne compte plus dans la fiche.</summary>
    public void Annuler(int mouvementId, string motif)
    {
        if (string.IsNullOrWhiteSpace(motif)) throw new ErreurMetier("Le motif d'annulation est obligatoire.");
        var m = Charger(mouvementId);
        if (m.Statut == StatutMouvement.Annule) throw new ErreurMetier("Ce mouvement est déjà annulé.");
        (m.Statut, m.MotifAnnulation) = (StatutMouvement.Annule, motif.Trim());
        db.SaveChanges();
    }

    /// <summary>Charge le mouvement et vérifie que la session peut saisir sur son EPN.</summary>
    private MouvementSaisi Charger(int mouvementId)
    {
        var m = db.Mouvements.SingleOrDefault(x => x.Id == mouvementId)
                ?? throw new ErreurMetier($"Mouvement {mouvementId} introuvable.");
        Droits.ExigerSaisie(db, m.EpnId);
        return m;
    }
}
