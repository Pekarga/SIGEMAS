using CommunityToolkit.Mvvm.ComponentModel;
using Sigemas.Noyau;

namespace Sigemas.Presentation.ViewModels;

public abstract partial class ViewModelBase : ObservableObject
{
    /// <summary>Dernier refus métier, affiché tel quel dans l'écran ; vide après une action réussie.</summary>
    [ObservableProperty]
    private string? _erreur;

    protected bool Executer(Action action)
    {
        try
        {
            action();
            Erreur = null;
            return true;
        }
        catch (ErreurMetier e)
        {
            Erreur = e.Message;
            return false;
        }
    }
}
