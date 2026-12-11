using Sigemas.Noyau;

namespace Sigemas.Noyau.Tests;

public class VentilationTests
{
    [Fact]
    public void Ventilation_CumuleEtAdditionne()
    {
        var c = CleCompte.Permanent("663200");
        var v = Ventilation.Vide.Avec(c, 100m).Avec(c, 50m) + Ventilation.Vide.Avec(CleCompte.Permanent("663300"), 10m);
        Assert.Equal(150m, v.Montant(c));
        Assert.Equal(160m, v.Total);
        Assert.Equal(0m, v.Montant(CleCompte.Permanent("669900")));
    }

    [Fact]
    public void Ventilation_Immuable()
    {
        var c = CleCompte.Permanent("663200");
        var a = Ventilation.Vide.Avec(c, 100m);
        _ = a.Avec(c, 1m);
        Assert.Equal(100m, a.Montant(c));
        Assert.Equal(0m, Ventilation.Vide.Total);
    }
}
