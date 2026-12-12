using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Sigemas.Donnees.Entites;
using Sigemas.Noyau;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Genre de saisie : détermine les champs du formulaire et le record du noyau construit.</summary>
public enum GenreSaisie { ChangementIndice, SituationAgent, VariationIndemnite, MontantForfaitaire, Contractuel }

/// <summary>Formulaire de saisie d'un mouvement (M4, M5) ; les nombres restent en texte jusqu'à la construction.</summary>
public sealed partial class FormulaireMouvement : ObservableObject
{
    private static readonly HashSet<TypeMouvement> Entrees =
    [
        TypeMouvement.GlissementCategoriel, TypeMouvement.Avancement, TypeMouvement.Recrutement, TypeMouvement.SpecialiteMedicale,
        TypeMouvement.PrimeExceptionnelle, TypeMouvement.CapitalDeces, TypeMouvement.FraisObseques, TypeMouvement.Arrieres,
        TypeMouvement.Regularisation, TypeMouvement.RecrutementContractuel,
    ];

    private static readonly HashSet<TypeMouvement> Sorties =
        [TypeMouvement.Retraite, TypeMouvement.Deces, TypeMouvement.MiseADisposition, TypeMouvement.AvantageHorsBulletin, TypeMouvement.MesurePonctuelleN, TypeMouvement.DepartContractuel];

    public static GenreSaisie GenreDe(TypeMouvement t) => t switch
    {
        TypeMouvement.GlissementCategoriel or TypeMouvement.Avancement => GenreSaisie.ChangementIndice,
        TypeMouvement.Retraite or TypeMouvement.Deces or TypeMouvement.MiseADisposition
            or TypeMouvement.Recrutement or TypeMouvement.TransfertSolde => GenreSaisie.SituationAgent,
        TypeMouvement.PrimeIndemnite or TypeMouvement.SpecialiteMedicale => GenreSaisie.VariationIndemnite,
        TypeMouvement.RecrutementContractuel or TypeMouvement.DepartContractuel => GenreSaisie.Contractuel,
        _ => GenreSaisie.MontantForfaitaire,
    };

    public ObservableCollection<Agent> Agents { get; } = [];
    public IReadOnlyList<TypeMouvement> Types { get; } = Enum.GetValues<TypeMouvement>();
    public IReadOnlyList<Sens> SensPossibles { get; } = Enum.GetValues<Sens>();
    public IReadOnlyList<Categorie> Categories { get; } = Enum.GetValues<Categorie>();
    public IReadOnlyList<Population> Populations { get; } = Enum.GetValues<Population>();
    public IReadOnlyList<Periodicite> Periodicites { get; } = Enum.GetValues<Periodicite>();
    public IReadOnlyList<Periode> Periodes { get; } = Enum.GetValues<Periode>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Genre), nameof(SensModifiable), nameof(AvecIndice), nameof(AvecCompte), nameof(AvecVariation), nameof(AvecForfait), nameof(AvecContractuel))]
    private TypeMouvement _type = TypeMouvement.GlissementCategoriel;

    [ObservableProperty] private Sens _sens = Sens.Entree;
    [ObservableProperty] private Agent? _agent;
    [ObservableProperty] private DateTime? _dateEffet;
    [ObservableProperty] private Categorie _categorie = Categorie.A;
    [ObservableProperty] private string _ancienIndice = "";
    [ObservableProperty] private string _nouvelIndice = "";
    [ObservableProperty] private string _codeCompte = "";
    [ObservableProperty] private Population _population = Population.Permanent;
    [ObservableProperty] private string _ancienMontant = "";
    [ObservableProperty] private string _nouveauMontant = "";
    [ObservableProperty] private Periodicite _periodicite = Periodicite.Mensuelle;
    [ObservableProperty] private string _montant = "";
    [ObservableProperty] private Periode _periode = Periode.Encours;
    [ObservableProperty] private string _brutImposable = "";
    [ObservableProperty] private string _impotSalarie = "";
    /// <summary>Taux accident du travail en pourcentage (2 à 5 selon l'activité de l'EPN).</summary>
    [ObservableProperty] private string _tauxAccidentTravail = "2";

    public GenreSaisie Genre => GenreDe(Type);
    public bool SensModifiable => !Entrees.Contains(Type) && !Sorties.Contains(Type);
    public bool AvecIndice => Genre == GenreSaisie.ChangementIndice;
    public bool AvecCompte => Genre is GenreSaisie.VariationIndemnite or GenreSaisie.MontantForfaitaire;
    public bool AvecVariation => Genre == GenreSaisie.VariationIndemnite;
    public bool AvecForfait => Genre == GenreSaisie.MontantForfaitaire;
    public bool AvecContractuel => Genre == GenreSaisie.Contractuel;

    partial void OnTypeChanged(TypeMouvement value)
    {
        if (Entrees.Contains(value)) Sens = Sens.Entree;
        else if (Sorties.Contains(value)) Sens = Sens.Sortie;
    }

    partial void OnAgentChanged(Agent? value)
    {
        if (value is null) return;
        Categorie = value.Categorie;
        AncienIndice = value.Indice.ToString(Format.Fr);
    }

    /// <summary>Record du noyau correspondant à la saisie ; <see cref="ErreurMetier"/> nommant le champ manquant.</summary>
    public Mouvement Construire()
    {
        var date = DateEffet is DateTime d ? DateOnly.FromDateTime(d) : throw new ErreurMetier("Indiquez la date d'effet.");
        switch (Genre)
        {
            case GenreSaisie.ChangementIndice:
            {
                var agent = Agent ?? throw new ErreurMetier("Choisissez l'agent concerné par ce mouvement.");
                return new ChangementIndice(Type, Sens, date, Categorie, Entier(AncienIndice, "Ancien indice"), Entier(NouvelIndice, "Nouvel indice"), agent.Bulletin);
            }
            case GenreSaisie.SituationAgent:
            {
                var agent = Agent ?? throw new ErreurMetier("Choisissez l'agent concerné par ce mouvement.");
                return new SituationAgent(Type, Sens, date, agent.Categorie, agent.Bulletin, [.. agent.Indemnites]);
            }
            case GenreSaisie.VariationIndemnite:
                return new VariationIndemnite(Type, Sens, date, Compte(),
                    Format.ExigerMontant(AncienMontant, "Ancien montant"), Format.ExigerMontant(NouveauMontant, "Nouveau montant"), Periodicite);
            case GenreSaisie.Contractuel:
                return new RecrutementContractuel(Type, Sens, date, Format.ExigerMontant(BrutImposable, "Salaire brut imposable"),
                    Format.ExigerMontant(ImpotSalarie, "Impôt salarié"), Format.ExigerMontant(TauxAccidentTravail, "Taux accident du travail") / 100m);
            default:
                return new MontantForfaitaire(Type, Sens, date, Compte(), Format.ExigerMontant(Montant, "Montant"), Periode);
        }
    }

    private CleCompte Compte()
        => string.IsNullOrWhiteSpace(CodeCompte) ? throw new ErreurMetier("Indiquez le compte.") : new CleCompte(CodeCompte.Trim(), Population);

    private static int Entier(string texte, string libelle)
        => int.TryParse(texte?.Trim(), out var n) ? n : throw new ErreurMetier($"{libelle} : nombre illisible ({texte}).");
}
