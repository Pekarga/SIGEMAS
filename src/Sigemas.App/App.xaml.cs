using System.IO;
using System.Windows;
using System.Windows.Threading;
using Sigemas.Presentation;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += Imprevue;
        AjouterEcransDuChef();
        var chemin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SIGEMAS", "sigemas.db");
        try
        {
            var fabrique = FabriqueContexte.PourFichier(chemin);
            new FenetrePrincipale { DataContext = new PrincipalViewModel(fabrique, new DialoguesWpf(), e.Args.FirstOrDefault(File.Exists)) }.Show();
        }
        catch (Exception ex)
        {
            // Sans fenêtre, le programme resterait ouvert en arrière-plan : on l'arrête après avoir prévenu.
            MessageBox.Show($"SIGEMAS ne peut pas démarrer.\n\nBase : {chemin}\n\n{ex.Message}", "SIGEMAS", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    /// <summary>
    /// Écrans du chef d'équipe, absents de l'édition chargé d'étude : leurs modèles sont ajoutés ici plutôt que dans App.xaml.
    /// </summary>
    public void AjouterEcransDuChef()
    {
#if !EDITION_CHARGE_ETUDE
        var cle = new DataTemplateKey(typeof(ComptesViewModel));
        if (!Resources.Contains(cle))
            Resources.Add(cle, new DataTemplate(typeof(ComptesViewModel)) { VisualTree = new FrameworkElementFactory(typeof(Vues.ComptesVue)) });
#endif
    }

    private static void Imprevue(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show("Erreur inattendue : " + e.Exception.Message, "SIGEMAS", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
        if (Current.MainWindow is null) Current.Shutdown(1);
    }
}
