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
        var fabrique = FabriqueContexte.PourFichier(chemin);
        new FenetrePrincipale { DataContext = new PrincipalViewModel(fabrique, new DialoguesWpf()) }.Show();
    }

    private static void Imprevue(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show("Erreur inattendue : " + e.Exception.Message, "SIGEMAS", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
