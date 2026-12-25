using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CuentasTiempos;

public enum Estado { AFavor, AlDia, Debe, Pasado }

public static partial class Cuentas
{
    public const string Jugada = "jugada", Premio = "premio", Abono = "abono", Pago = "pago";
    private const int MaxResumen = 15;
    private static readonly NumberFormatInfo Puntos = new() { NumberGroupSeparator = "." };

    [GeneratedRegex(@"^([0-9]{1,10}|[0-9]{1,3}([.,][0-9]{3}){1,3})\z")] private static partial Regex FormaMonto();
    [GeneratedRegex(@"[₡\s]")] private static partial Regex Adornos();

    public static long? LeerMonto(string? texto)
    {
        var t = Adornos().Replace(texto ?? "", "");
        if (!FormaMonto().IsMatch(t)) return null;
        var n = long.Parse(t.Replace(".", "").Replace(",", ""), CultureInfo.InvariantCulture);
        return n is > 0 and <= 9_999_999_999 ? n : null;
    }

    /// <summary>Para comparar textos sin que importen acentos ni mayúsculas.</summary>
    public static string SinAcentos(string? t) => string.Concat((t ?? "").Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();

    public static bool EsTipo(string tipo) => tipo is Jugada or Premio or Abono or Pago;

    /// <summary>1 aumenta lo que debe el cliente; -1 lo baja.</summary>
    public static int Signo(string tipo) => tipo is Jugada or Pago ? 1 : -1;

    public static string NombreDe(string tipo) => tipo switch
    {
        Jugada => "Jugada", Premio => "Premio", Abono => "Abono", _ => "Pago al cliente"
    };

    public static string Colones(long n) => "₡" + Math.Abs(n).ToString("#,0", Puntos);

    private static long Efecto(Movimiento m) => m.Anulado ? 0 : Signo(m.Tipo) * m.Monto;

    /// <summary>Positivo: el cliente debe. Negativo: tiene a favor.</summary>
    public static long Saldo(IEnumerable<Movimiento> movs) => movs.Sum(Efecto);

    public static Estado EstadoDe(long saldo, long? limite) =>
        saldo < 0 ? Estado.AFavor : saldo == 0 ? Estado.AlDia : saldo > limite ? Estado.Pasado : Estado.Debe;

    public static string SaldoTexto(long s) => s == 0 ? "al día" : (s > 0 ? "debe " : "a favor ") + Colones(s);

    public static List<(Movimiento Mov, long Acumulado)> ConAcumulado(IEnumerable<Movimiento> movs)
    {
        long acumulado = 0;
        return movs.OrderBy(m => m.Fecha, StringComparer.Ordinal).ThenBy(m => m.Creado)
            .Select(m => (m, acumulado += Efecto(m))).ToList();
    }

    /// <summary>El sorteo que toca por la hora; si no está en la lista, el último que se usó.</summary>
    public static string SorteoSugerido(IReadOnlyList<string> sorteos, IEnumerable<Movimiento> movs, int hora)
    {
        var porHora = hora < 13 ? "Mediodía" : hora < 17 ? "Tarde" : "Noche";
        if (sorteos.Contains(porHora)) return porHora;
        var ultimo = movs.Where(m => m.Sorteo is not null).MaxBy(m => m.Creado)?.Sorteo;
        return ultimo is not null && sorteos.Contains(ultimo) ? ultimo : sorteos[0];
    }

    public static string FechaCorta(string f) => string.Join('/', f.Split('-').Reverse());

    public static string Detalle(Movimiento m) =>
        string.Join(" · ", new[] { m.Sorteo, m.Metodo, m.Nota }.Where(t => !string.IsNullOrEmpty(t)));

    /// <summary>Texto para pegar en WhatsApp (los asteriscos ponen negrita).</summary>
    public static string Resumen(Cliente cliente, IEnumerable<Movimiento> movs)
    {
        var vivos = ConAcumulado(movs.Where(m => !m.Anulado));
        var salto = Math.Max(0, vivos.Count - MaxResumen);
        var lineas = new List<string> { $"Estado de cuenta: {cliente.Nombre}", "" };
        if (salto > 0) lineas.Add("Saldo anterior: " + SaldoTexto(vivos[salto - 1].Acumulado));
        foreach (var (m, _) in vivos.Skip(salto))
        {
            var d = Detalle(m);
            lineas.Add($"{FechaCorta(m.Fecha)} {NombreDe(m.Tipo)} {Colones(m.Monto)}{(d == "" ? "" : $" ({d})")}");
        }
        var total = SaldoTexto(vivos.Count == 0 ? 0 : vivos[^1].Acumulado);
        lineas.Add("");
        lineas.Add($"*{char.ToUpperInvariant(total[0])}{total[1..]}*");
        return string.Join('\n', lineas);
    }
}
