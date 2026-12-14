using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Imports;
using Sigemas.Noyau;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Colonne du fichier proposée à l'utilisateur.</summary>
public sealed record ColonneProposee(int Numero, string Libelle)
{
    public override string ToString() => Libelle;
}

/// <summary>Correspondance entre une donnée attendue et une colonne du fichier (null : non importée).</summary>
public sealed partial class ChoixColonne(Donnee donnee, Action changement) : ObservableObject
{
    public Donnee Donnee { get; } = donnee;
    public string Libelle { get; } = Correspondances.Libelle(donnee);

    [ObservableProperty] private ColonneProposee? _colonne;

    partial void OnColonneChanged(ColonneProposee? value) => changement();
}

/// <summary>M6 : import d'un fichier Excel ou PDF pour l'EPN, avec écran de vérification (CI-06, CI-07) avant intégration.</summary>
public sealed partial class ImportViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;
    private readonly IDialogues _dialogues;
    private readonly int _exerciceId;
    private readonly int _epnId;
    private byte[]? _contenu;
    private string? _nomFichier;
    private bool _chargement;

    public ImportViewModel(FabriqueContexte fabrique, IDialogues dialogues, int exerciceId, int epnId)
    {
        (_fabrique, _dialogues, _exerciceId, _epnId) = (fabrique, dialogues, exerciceId, epnId);
        PreparerColonnes();
        Executer(ChargerInteressement);
    }

    /// <summary>Les paquets d'échange s'importent depuis l'accueil.</summary>
    public IReadOnlyList<KeyValuePair<TypeImport, string>> Types { get; } =
        [.. Enum.GetValues<TypeImport>().Where(t => t != TypeImport.Paquet).Select(t => KeyValuePair.Create(t, LibelleType(t)))];
    public ObservableCollection<string> Onglets { get; } = [];
    public ObservableCollection<ChoixColonne> Colonnes { get; } = [];
    public ObservableCollection<ColonneProposee?> ColonnesDisponibles { get; } = [];

    [ObservableProperty] private TypeImport _type = TypeImport.Budget;
    [ObservableProperty] private string? _onglet;
    [ObservableProperty] private string? _fichier;
    [ObservableProperty] private AnalyseImport? _analyse;
    [ObservableProperty] private string? _resume;
    [ObservableProperty] private string? _information;

    /// <summary>Prime d'intéressement estimée sur les recettes recouvrées (compte 665950).</summary>
    [ObservableProperty] private string? _interessement;

    /// <summary>Taux de la prime d'intéressement de l'EPN en pourcentage ; vide si l'EPN n'y a pas droit.</summary>
    [ObservableProperty] private string _tauxInteressement = "";

    public static string LibelleType(TypeImport t) => t switch
    {
        TypeImport.Budget => "Budget voté, actuel et exécution (SIGOBE)",
        TypeImport.Recettes => "Recettes recouvrées (SIGOBE) : prime d'intéressement",
        TypeImport.ProjetEpn => "Projet de masse salariale de l'EPN (Excel, PDF ou Word)",
        _ => "Données de la Solde",
    };

    private void ChargerInteressement()
    {
        using var db = _fabrique.Ouvrir();
        var e = new ServiceInteressement(db).Estimer(_exerciceId, _epnId);
        TauxInteressement = e.Taux is decimal t ? (t * 100m).ToString("0.##", Format.Fr) : "";
        if (e.N is { } recN && e.Taux is null)
        {
            Interessement = $"Recouvré {recN.Annee} estimé au 31/12/{recN.Annee} : {Format.Montant(e.EstimationFinN ?? 0m)}. "
                + "Indiquez le taux de la prime d'intéressement si l'EPN y a droit.";
            return;
        }
        if (e.N is not { } n || e.Prime is not decimal prime)
        {
            Interessement = $"Importez la situation des recettes {e.ExerciceN} (et {e.ExerciceN - 1} pour mémoire) pour estimer la prime d'intéressement.";
            return;
        }
        Interessement = string.Join(Environment.NewLine,
            e.NMoins1 is { } r1 ? $"Recouvré {r1.Annee} : {Format.Montant(r1.Recouvre)}" : $"Recettes {e.ExerciceN - 1} non importées.",
            $"Recouvré {n.Annee} au {n.DateComptable.ToString("dd/MM/yyyy", Format.Fr)} : {Format.Montant(n.Recouvre)}, soit {Format.Montant(e.EstimationFinN ?? 0m)} au 31/12/{n.Annee}",
            $"Prime estimée ({((e.Taux ?? 0m) * 100).ToString("0.##", Format.Fr)} %) : {Format.Montant(prime)} ; projet actuel du compte {ServiceInteressement.Compte} : {Format.Montant(e.ProjetActuel)}");
    }

    /// <summary>Le chargé d'étude indique le taux de l'EPN (vide : pas de droit à la prime).</summary>
    [RelayCommand]
    private void EnregistrerTauxInteressement() => Executer(() =>
    {
        Information = null;
        decimal? taux = string.IsNullOrWhiteSpace(TauxInteressement) ? null : Format.ExigerMontant(TauxInteressement, "Taux d'intéressement") / 100m;
        using (var db = _fabrique.Ouvrir()) new ServiceInteressement(db).DefinirTaux(_exerciceId, _epnId, taux);
        ChargerInteressement();
        Information = taux is null ? "L'EPN n'a pas droit à la prime d'intéressement." : $"Taux d'intéressement de l'EPN : {TauxInteressement} %.";
    });

    /// <summary>Porte le projet du compte 665950 à la prime estimée (mouvement validé, justifié par le calcul).</summary>
    [RelayCommand]
    private void ReporterInteressement() => Executer(() =>
    {
        Information = null;
        using (var db = _fabrique.Ouvrir()) new ServiceInteressement(db).Reporter(_exerciceId, _epnId);
        ChargerInteressement();
        using var v = _fabrique.Ouvrir();
        var prime = new ServiceInteressement(v).Estimer(_exerciceId, _epnId).Prime ?? 0m;
        Information = $"Prime d'intéressement reportée : compte {ServiceInteressement.Compte} porté à {Format.Montant(prime)}.";
    });

    partial void OnTypeChanged(TypeImport value)
    {
        Analyse = null;
        Resume = null;
        if (_contenu is null) PreparerColonnes();
        else Executer(() => Lire(null));
    }

    partial void OnOngletChanged(string? value)
    {
        if (_chargement) return;
        Executer(() => Lire(value));
    }

    /// <summary>Dernier fichier lu : sa mise en page fixe les correspondances proposées.</summary>
    private TableauLu? _tableau;

    private bool EstPdf => Path.GetExtension(_nomFichier ?? "").Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    private void PreparerColonnes()
    {
        _chargement = true;
        Colonnes.Clear();
        var defauts = _tableau is null ? Correspondances.ParDefaut(Type, EstPdf) : Correspondances.ParDefaut(Type, _tableau);
        foreach (var d in Correspondances.Attendues(Type))
            Colonnes.Add(new ChoixColonne(d, Relancer)
            {
                Colonne = ColonnesDisponibles.FirstOrDefault(c => c?.Numero == defauts[d]),
            });
        _chargement = false;
    }

    private void Relancer()
    {
        if (_chargement || _contenu is null) return;
        Executer(Analyser);
    }

    [RelayCommand]
    private void ChoisirFichier() => Executer(() =>
    {
        Information = null;
        var chemin = _dialogues.ChoisirFichier("Classeur Excel, PDF ou Word (*.xlsx;*.pdf;*.docx)|*.xlsx;*.xlsm;*.pdf;*.docx");
        if (chemin is null) return;
        try
        {
            if (new FileInfo(chemin).Length > ServiceImports.TailleMax) throw new ErreurMetier("Le fichier dépasse 20 Mo.");
            _contenu = File.ReadAllBytes(chemin);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Impossible de lire le fichier : il est peut-être ouvert dans un autre programme.");
        }
        _nomFichier = Path.GetFileName(chemin);
        Fichier = chemin;
        Lire(null);
    });

    private void Lire(string? onglet)
    {
        if (_contenu is null || _nomFichier is null) return;
        Analyse = null;
        Resume = null;
        var tableau = _tableau = LecteurTableaux.Lire(_nomFichier, _contenu, onglet, ServiceImports.OngletsPreferes(Type));
        _chargement = true;
        Onglets.Clear();
        foreach (var o in tableau.Onglets) Onglets.Add(o);
        Onglet = tableau.Onglet;
        ColonnesDisponibles.Clear();
        ColonnesDisponibles.Add(null);
        foreach (var (numero, libelle) in tableau.Colonnes) ColonnesDisponibles.Add(new ColonneProposee(numero, libelle));
        _chargement = false;
        PreparerColonnes();
        Analyser();
    }

    private Dictionary<Donnee, int> Correspondance()
        => Colonnes.Where(c => c.Colonne is not null).ToDictionary(c => c.Donnee, c => c.Colonne!.Numero);

    private void Analyser()
    {
        Analyse = null;
        Resume = null;
        using var db = _fabrique.Ouvrir();
        Analyse = new ServiceImports(db).Analyser(_exerciceId, _epnId, Type, _nomFichier!, _contenu!, EstPdf ? null : Onglet, Correspondance());
        var a = Analyse;
        Resume = $"{a.LignesLues} {(a.LignesLues > 1 ? "lignes lues" : "ligne lue")} : {a.LignesRetenues} {(a.LignesRetenues > 1 ? "lignes retenues" : "ligne retenue")}, "
            + $"{a.LignesRejetees} {(a.LignesRejetees > 1 ? "rejetées" : "rejetée")}. "
            + string.Join(" · ", a.TotauxRetenus.Select(t => $"{Correspondances.Libelle(t.Key)} : {Format.Montant(t.Value)} (fichier {Format.Montant(a.TotauxFichier[t.Key])})"));
    }

    [RelayCommand]
    private void Integrer() => Executer(() =>
    {
        if (Analyse is null || _contenu is null) throw new ErreurMetier("Choisissez d'abord un fichier et vérifiez son contenu.");
        var question = Analyse.DejaImporte is null
            ? $"Intégrer {Analyse.LignesRetenues} lignes de « {Analyse.NomFichier} » ?"
            : $"{Analyse.DejaImporte}\nL'importer à nouveau ?";
        if (Analyse.Type == TypeImport.Solde) question += "\nLes mouvements d'un import précédent des données de la Solde seront annulés et remplacés.";
        if (!_dialogues.Confirmer(question)) return;
        using (var db = _fabrique.Ouvrir())
            new ServiceImports(db).Integrer(_exerciceId, _epnId, Analyse, _contenu, EstPdf ? null : Onglet, Correspondance());
        Information = $"Import terminé : {Analyse.LignesRetenues} lignes intégrées depuis « {Analyse.NomFichier} ».";
        ChargerInteressement();
        Analyse = null;
        Resume = null;
        _contenu = null;
    });
}
