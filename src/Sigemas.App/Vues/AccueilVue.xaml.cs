using System.Windows.Controls;
using System.Windows.Input;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.App.Vues;

public partial class AccueilVue : UserControl
{
    public AccueilVue() => InitializeComponent();

    private void OuvrirParDoubleClic(object sender, MouseButtonEventArgs e)
        => (DataContext as AccueilViewModel)?.OuvrirEpnCommand.Execute(null);
}
