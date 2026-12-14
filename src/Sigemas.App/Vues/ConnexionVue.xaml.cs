using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.App.Vues;

public partial class ConnexionVue : UserControl
{
    public ConnexionVue()
    {
        InitializeComponent();
        ChargerPhoto();
        DataContextChanged += (_, _) =>
            BoutonConnexion.Visibility = Vm?.PremierLancement == true ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Photo de fond facultative : « fond-connexion.jpg » (ou .png) dans le dossier du programme.</summary>
    private void ChargerPhoto()
    {
        foreach (var nom in new[] { "fond-connexion.jpg", "fond-connexion.png" })
        {
            var chemin = Path.Combine(AppContext.BaseDirectory, nom);
            if (!File.Exists(chemin)) continue;
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(chemin);
                image.EndInit();
                Photo.Source = image;
                Photo.Visibility = Visibility.Visible;
            }
            catch (Exception) { /* photo illisible : le fond reste uni */ }
            return;
        }
    }

    private ConnexionViewModel? Vm => DataContext as ConnexionViewModel;

    // Un PasswordBox ne se lie pas : on recopie le mot de passe dans le ViewModel.
    private void MdpChange(object sender, RoutedEventArgs e) { if (Vm is { } vm) vm.MotDePasse = Mdp.Password; }

    private void ConfirmationChange(object sender, RoutedEventArgs e) { if (Vm is { } vm) vm.Confirmation = Confirmation.Password; }
}
