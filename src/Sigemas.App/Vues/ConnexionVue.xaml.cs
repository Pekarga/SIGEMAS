using System.Windows;
using System.Windows.Controls;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.App.Vues;

public partial class ConnexionVue : UserControl
{
    public ConnexionVue()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
            BoutonConnexion.Visibility = Vm?.PremierLancement == true ? Visibility.Collapsed : Visibility.Visible;
    }

    private ConnexionViewModel? Vm => DataContext as ConnexionViewModel;

    // Un PasswordBox ne se lie pas : on recopie le mot de passe dans le ViewModel.
    private void MdpChange(object sender, RoutedEventArgs e) { if (Vm is { } vm) vm.MotDePasse = Mdp.Password; }

    private void ConfirmationChange(object sender, RoutedEventArgs e) { if (Vm is { } vm) vm.Confirmation = Confirmation.Password; }
}
