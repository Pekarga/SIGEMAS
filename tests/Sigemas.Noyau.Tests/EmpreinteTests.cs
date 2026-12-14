using System.Security.Cryptography;
using System.Text;
using Sigemas.Noyau.Audit;

namespace Sigemas.Noyau.Tests;

public class EmpreinteTests
{
    [Fact]
    public void Empreinte_ValeurConnue()
        => Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Empreinte.Origine + "\nabc"))),
                        Empreinte.Calculer(Empreinte.Origine, "abc"));

    [Fact]
    public void Origine_SoixanteQuatreZeros() => Assert.Equal(new string('0', 64), Empreinte.Origine);

    [Fact]
    public void Empreinte_DependDeLaPrecedente()
        => Assert.NotEqual(Empreinte.Calculer(Empreinte.Origine, "abc"), Empreinte.Calculer(new string('1', 64), "abc"));
}
