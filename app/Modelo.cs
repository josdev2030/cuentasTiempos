using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CuentasTiempos;

public sealed record Cliente
{
    public string Id { get; init; } = "";
    public int Numero { get; init; }
    public string Nombre { get; init; } = "";
    public string Telefono { get; init; } = "";
    public string Nota { get; init; } = "";
    public long? Limite { get; init; }
}

public sealed record Movimiento
{
    public string Id { get; init; } = "";
    public string ClienteId { get; init; } = "";
    public string Tipo { get; init; } = "";
    /// <summary>AAAA-MM-DD, para que ordenar el texto ordene por fecha.</summary>
    public string Fecha { get; init; } = "";
    public long Creado { get; init; }
    public long Monto { get; init; }
    public string? Sorteo { get; init; }
    public string? Metodo { get; init; }
    public string? Nota { get; init; }
    public bool Anulado { get; init; }
}

public sealed record Datos
{
    public int Version { get; init; } = 1;
    public List<Cliente>? Clientes { get; init; }
    public List<Movimiento>? Movimientos { get; init; }
    /// <summary>Nulo en archivos de versiones anteriores: se usan los de siempre.</summary>
    public List<string>? Sorteos { get; init; }

    /// <summary>Cómo se ordena la lista de clientes; ver <see cref="Cuentas.Ordenes"/>. El orden manual es el de <see cref="Clientes"/>.</summary>
    public string? Orden { get; init; }

    public static List<string> SorteosIniciales => ["Mediodía", "Tarde", "Noche"];

    public static Datos Vacio => new() { Clientes = [], Movimientos = [] };
}

// Generado al compilar: hace falta porque el .exe se recorta y no admite reflexión.
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(Datos))]
internal partial class JsonBase : JsonSerializerContext;

internal static class Json
{
    // Deja los acentos legibles en el archivo.
    public static JsonBase Legible { get; } =
        new(new JsonSerializerOptions(JsonBase.Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
