using System.Windows;
using Microsoft.Win32;
using Sigemas.Presentation;

namespace Sigemas.App;

public sealed class DialoguesWpf : IDialogues
{
    public string? ChoisirFichier(string filtre)
    {
        var d = new OpenFileDialog { Filter = filtre };
        return d.ShowDialog() == true ? d.FileName : null;
    }

    public IReadOnlyList<string> ChoisirFichiers(string filtre)
    {
        var d = new OpenFileDialog { Filter = filtre, Multiselect = true };
        return d.ShowDialog() == true ? d.FileNames : [];
    }

    public string? ChoisirEmplacement(string filtre, string nomPropose)
    {
        var d = new SaveFileDialog { Filter = filtre, FileName = nomPropose, OverwritePrompt = true };
        return d.ShowDialog() == true ? d.FileName : null;
    }

    public void Ouvrir(string chemin)
        => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(chemin) { UseShellExecute = true });

    public bool Confirmer(string question)
        => MessageBox.Show(question, "SIGEMAS", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public string? Demander(string question)
    {
        var f = new FenetreQuestion(question) { Owner = Application.Current.MainWindow };
        return f.ShowDialog() == true ? f.Reponse : null;
    }
}
