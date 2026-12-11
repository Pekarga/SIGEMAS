using System.Windows;

namespace Sigemas.App;

public partial class FenetreQuestion : Window
{
    public FenetreQuestion(string question)
    {
        InitializeComponent();
        Question.Text = question;
        Loaded += (_, _) => Texte.Focus();
    }

    public string Reponse => Texte.Text;

    private void Ok(object sender, RoutedEventArgs e) => DialogResult = true;
}
