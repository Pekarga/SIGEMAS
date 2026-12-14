using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Sigemas.Presentation.Tests;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.App.Tests;

/// <summary>
/// Ouvre chaque écran dans la vraie fenêtre WPF avec le thème : un XAML invalide (ressource introuvable,
/// propriété inconnue) lève une exception ici au lieu de planter au lancement. Chaque écran est aussi
/// enregistré en PNG dans le dossier « captures » (artefact de la CI).
/// </summary>
public class EcransTests() : BaseEcran(avecDonnees: true)
{
    private static readonly string Dossier = Path.Combine(AppContext.BaseDirectory, "captures");

    [Fact]
    public void TousLesEcrans_SAffichentSansErreur() => EnSta(() =>
    {
        if (Application.Current is null) { var app = new App(); app.InitializeComponent(); app.AjouterEcransDuChef(); }
        Directory.CreateDirectory(Dossier);

        var p = new PrincipalViewModel(Fabrique(), Dialogues);
        var fenetre = new FenetrePrincipale
        {
            DataContext = p, WindowState = WindowState.Normal, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = 0, Top = 0, Width = 1440, Height = 900, ShowInTaskbar = false,
        };
        fenetre.Show();
        try
        {
            Capturer(fenetre, "1-connexion");

            var connexion = Assert.IsType<ConnexionViewModel>(p.Courant);
            connexion.Identifiant = "chef";
            connexion.MotDePasse = Mdp;
            connexion.ConnecterCommand.Execute(null);
            Assert.IsType<AccueilViewModel>(p.Courant);
            Capturer(fenetre, "2-accueil");

            Assert.IsType<AccueilViewModel>(p.Courant).OuvrirEpnCommand.Execute(null);
            var espace = Assert.IsType<EspaceEpnViewModel>(p.Courant);
            Capturer(fenetre, "3-agents");
            espace.Onglet = 1;
            Capturer(fenetre, "4-mouvements");

            var fiche = espace.Fiche;
            foreach (var (code, actuel, ajustement) in new[] { ("661100", "845 000 000", "-12 000 000"), ("663200", "212 500 000", "0"), ("664100", "96 300 000", "4 500 000") })
            {
                var ligne = fiche.Lignes.FirstOrDefault(l => l.Compte.Cle.Code == code);
                if (ligne is null) continue;
                fiche.LigneChoisie = ligne;
                fiche.BudgetActuel = actuel;
                fiche.BudgetAjustement = ajustement;
                fiche.EnregistrerBudgetCommand.Execute(null);
            }
            espace.Onglet = 2;
            Capturer(fenetre, "5-fiche");
            espace.Onglet = 3;
            Capturer(fenetre, "6-imports");

            p.OuvrirComptesCommand.Execute(null);
            Assert.IsType<ComptesViewModel>(p.Courant);
            Capturer(fenetre, "7-comptes");
        }
        finally
        {
            fenetre.Close();
        }
    });

    private static void Capturer(Window fenetre, string nom)
    {
        // Laisse WPF construire et disposer l'écran courant (une erreur XAML lève ici).
        fenetre.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        fenetre.UpdateLayout();
        var racine = (FrameworkElement)fenetre.Content;
        var (l, h) = ((int)racine.ActualWidth, (int)racine.ActualHeight);
        Assert.True(l > 0 && h > 0, $"{nom} : écran vide");
        var image = new RenderTargetBitmap(l * 2, h * 2, 192, 192, PixelFormats.Pbgra32);
        var fond = new DrawingVisual();
        using (var dc = fond.RenderOpen())
            dc.DrawRectangle(fenetre.Background, null, new Rect(0, 0, l, h));
        image.Render(fond);
        image.Render(racine);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var f = File.Create(Path.Combine(Dossier, nom + ".png"));
        png.Save(f);
    }

    private static void EnSta(Action action)
    {
        Exception? erreur = null;
        var t = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { erreur = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (erreur is not null) throw new Xunit.Sdk.XunitException(erreur.ToString());
    }
}
