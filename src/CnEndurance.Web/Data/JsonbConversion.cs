using System.Text.Json;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data;

public static class JsonbConversion
{
    /// <summary>
    /// Mapeia um objeto para uma coluna jsonb serializando com <see cref="DomainJson.Options"/>.
    /// Usado no lugar de ToJson()/owned porque a estrutura do treino é recursiva (repetição contém passos).
    /// </summary>
    public static PropertyBuilder<T> HasJsonb<T>(this PropertyBuilder<T> builder)
    {
        builder.HasConversion(
                v => JsonSerializer.Serialize(v, DomainJson.Options),
                v => JsonSerializer.Deserialize<T>(v, DomainJson.Options)!,
                new ValueComparer<T>(
                    (a, b) => JsonSerializer.Serialize(a, DomainJson.Options) == JsonSerializer.Serialize(b, DomainJson.Options),
                    v => v == null ? 0 : JsonSerializer.Serialize(v, DomainJson.Options).GetHashCode(),
                    v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, DomainJson.Options), DomainJson.Options)!))
            .HasColumnType("jsonb");
        return builder;
    }
}
