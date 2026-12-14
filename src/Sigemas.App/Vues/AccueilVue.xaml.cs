using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Sigemas.Donnees.Entites;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.App.Vues;

public partial class AccueilVue : UserControl
{
    public AccueilVue()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Filtrer();
    }

    private void OuvrirParDoubleClic(object sender, MouseButtonEventArgs e)
        => (DataContext as AccueilViewModel)?.OuvrirEpnCommand.Execute(null);

    private void RechercheChange(object sender, TextChangedEventArgs e) => Filtrer();

    /// <summary>Filtre d'affichage de la liste des EPN (code, sigle, nom, code SIGOBE) : propre à la vue, sans effet sur les données.</summary>
    private void Filtrer()
    {
        var texte = Recherche.Text.Trim();
        IndiceRecherche.Visibility = texte.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (DataContext is not AccueilViewModel vm) return;
        ICollectionView vue = CollectionViewSource.GetDefaultView(vm.Epns);
        vue.Filter = texte.Length == 0 ? null : o => o is Epn epn &&
            (Contient(epn.Code, texte) || Contient(epn.Sigle, texte) || Contient(epn.Nom, texte) || Contient(epn.CodeSigobe, texte));
    }

    private static bool Contient(string? valeur, string texte)
        => valeur?.Contains(texte, StringComparison.CurrentCultureIgnoreCase) == true;
}
