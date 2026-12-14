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
        var chemin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SIGEMAS", "sigemas.db");
        try
        {
            var fabrique = FabriqueContexte.PourFichier(chemin);
            new FenetrePrincipale { DataContext = new PrincipalViewModel(fabrique, new DialoguesWpf()) }.Show();
        }
        catch (Exception ex)
        {
            // Sans fenêtre, le programme resterait ouvert en arrière-plan : on l'arrête après avoir prévenu.
            MessageBox.Show($"SIGEMAS ne peut pas démarrer.\n\nBase : {chemin}\n\n{ex.Message}", "SIGEMAS", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static void Imprevue(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show("Erreur inattendue : " + e.Exception.Message, "SIGEMAS", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
        if (Current.MainWindow is null) Current.Shutdown(1);
    }
}
