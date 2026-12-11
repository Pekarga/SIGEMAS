using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Services;

/// <summary>M3 : fiches agents d'un EPN.</summary>
public sealed class ServiceAgents(SigemasContext db)
{
    public IReadOnlyList<Agent> Lister(int epnId)
    {
        Droits.ExigerSaisie(db, epnId);
        return db.Agents.AsNoTracking().Where(a => a.EpnId == epnId).OrderBy(a => a.Nom).ThenBy(a => a.Matricule).ToList();
    }

    /// <summary>Crée l'agent (Id 0) ou met à jour la fiche existante.</summary>
    public Agent Enregistrer(Agent agent)
    {
        Droits.ExigerSaisie(db, agent.EpnId);
        Verifier(agent);
        var matricule = agent.Matricule.Trim();
        if (db.Agents.Any(a => a.EpnId == agent.EpnId && a.Matricule == matricule && a.Id != agent.Id))
            throw new ErreurMetier($"Le matricule {matricule} existe déjà dans cet EPN.");
        if (!db.Epns.Any(e => e.Id == agent.EpnId && e.CampagneId == agent.CampagneId))
            throw new ErreurMetier("Cet EPN n'appartient pas à la campagne choisie.");

        Agent cible;
        if (agent.Id == 0)
        {
            cible = new Agent { CampagneId = agent.CampagneId, EpnId = agent.EpnId, Matricule = matricule, Nom = "" };
            db.Agents.Add(cible);
        }
        else
        {
            cible = db.Agents.SingleOrDefault(a => a.Id == agent.Id && a.EpnId == agent.EpnId)
                ?? throw new ErreurMetier($"Agent {agent.Id} introuvable.");
            Droits.ExigerSaisie(db, cible.EpnId);
        }
        cible.Matricule = matricule;
        cible.Nom = agent.Nom.Trim();
        cible.Emploi = string.IsNullOrWhiteSpace(agent.Emploi) ? null : agent.Emploi.Trim();
        cible.Categorie = agent.Categorie;
        cible.Indice = agent.Indice;
        cible.SoldeBase = agent.SoldeBase;
        cible.Its = agent.Its;
        cible.BrutImposable = agent.BrutImposable;
        cible.Indemnites = [.. agent.Indemnites];
        db.SaveChanges();
        return cible;
    }

    private static void Verifier(Agent a)
    {
        if (string.IsNullOrWhiteSpace(a.Matricule)) throw new ErreurMetier("Le matricule est obligatoire.");
        if (string.IsNullOrWhiteSpace(a.Nom)) throw new ErreurMetier("Le nom de l'agent est obligatoire.");
        if (a.Indice <= 0) throw new ErreurMetier("L'indice doit être positif.");
        if (a.SoldeBase < 0 || a.Its < 0 || a.BrutImposable < 0 || a.Indemnites.Any(i => i.Montant < 0))
            throw new ErreurMetier("Les montants ne peuvent pas être négatifs.");
        if (a.BrutImposable > 0 && a.Its > a.BrutImposable) throw new ErreurMetier("L'ITS ne peut pas dépasser le brut imposable.");
    }
}
