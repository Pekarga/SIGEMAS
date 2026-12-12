using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Sigemas.Noyau;

namespace Sigemas.Donnees;

/// <summary>Sérialisation polymorphe des mouvements du noyau, discriminant « $genre ».</summary>
public static class JsonMouvements
{
    public static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { DeclarerGenres } },
    };

    private static void DeclarerGenres(JsonTypeInfo info)
    {
        if (info.Type != typeof(Mouvement)) return;
        info.PolymorphismOptions = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = "$genre",
            UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization,
            DerivedTypes =
            {
                new JsonDerivedType(typeof(ChangementIndice), nameof(ChangementIndice)),
                new JsonDerivedType(typeof(SituationAgent), nameof(SituationAgent)),
                new JsonDerivedType(typeof(VariationIndemnite), nameof(VariationIndemnite)),
                new JsonDerivedType(typeof(MontantForfaitaire), nameof(MontantForfaitaire)),
                new JsonDerivedType(typeof(RecrutementContractuel), nameof(RecrutementContractuel)),
            },
        };
    }
}
