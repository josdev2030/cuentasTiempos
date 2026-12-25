using System.Text.Json;

namespace CuentasTiempos;

/// <summary>Error cuyo mensaje se le puede mostrar tal cual a la persona.</summary>
public sealed class ErrorDatos(string mensaje) : Exception(mensaje);

public sealed class Almacen(string carpeta, Func<DateTime>? ahora = null) : IDisposable
{
    private const int MaxCopias = 30;
    private readonly string _archivo = Path.Combine(carpeta, "datos.json");
    private readonly string _copias = Path.Combine(carpeta, "copias");
    private readonly Func<DateTime> _ahora = ahora ?? (() => DateTime.Now);
    private FileStream? _candado;
    private bool _cargado;

    public string Carpeta => carpeta;

    /// <summary>Junto al programa: al .exe en Windows, al .app en Mac.</summary>
    public static string CarpetaPorDefecto()
    {
        var dir = Environment.GetEnvironmentVariable("CUENTAS_DIR");
        if (string.IsNullOrEmpty(dir))
        {
            dir = Path.GetDirectoryName(Environment.ProcessPath)!;
            if (dir.EndsWith(".app/Contents/MacOS", StringComparison.Ordinal)) dir = Path.GetFullPath(Path.Combine(dir, "../../.."));
        }
        return Path.Combine(dir, "CuentasTiempos-datos");
    }

    private string[] ListarCopias() =>
        Directory.Exists(_copias) ? [.. Directory.GetFiles(_copias, "datos-*.json").Order(StringComparer.Ordinal)] : [];

    public Datos Cargar()
    {
        try
        {
            Directory.CreateDirectory(carpeta);
            var prueba = Path.Combine(carpeta, "prueba.tmp");
            File.WriteAllText(prueba, "");
            File.Delete(prueba);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErrorDatos("El programa no puede guardar en su carpeta. Muévelo a otra, por ejemplo Documentos, y ábrelo de nuevo.");
        }
        // Dos ventanas a la vez podrían pisarse los datos.
        try { _candado ??= new FileStream(Path.Combine(carpeta, "abierto.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { throw new ErrorDatos("El programa ya está abierto en otra ventana. Cierra esta y usa la otra."); }

        if (!File.Exists(_archivo))
        {
            if (ListarCopias().Length > 0)
                throw new ErrorDatos("No se encuentra datos.json, pero sí hay copias de seguridad. Cierra el programa, copia la más reciente de la carpeta \"copias\" a la carpeta de datos y ponle el nombre datos.json.");
            _cargado = true;
            return Datos.Vacio;
        }

        Datos? datos = null;
        try { datos = JsonSerializer.Deserialize(File.ReadAllText(_archivo), Json.Legible.Datos); }
        catch (JsonException) { }
        if (datos?.Clientes is null || datos.Movimientos is null || !datos.Movimientos.All(m => Cuentas.EsTipo(m.Tipo)))
            throw new ErrorDatos("El archivo datos.json está dañado. No se ha modificado. Cierra el programa y cámbialo por la copia más reciente de la carpeta \"copias\".");
        _cargado = true;
        return datos;
    }

    /// <summary>Guarda cómo estaban los datos antes del primer cambio del día.</summary>
    private void CopiaDiaria()
    {
        if (!File.Exists(_archivo)) return;
        var destino = Path.Combine(_copias, $"datos-{_ahora():yyyy-MM-dd}.json");
        if (File.Exists(destino)) return;
        Directory.CreateDirectory(_copias);
        File.Copy(_archivo, destino);
        foreach (var vieja in ListarCopias().SkipLast(MaxCopias)) File.Delete(vieja);
    }

    public void Guardar(Datos datos)
    {
        if (!_cargado) throw new ErrorDatos("No se puede guardar: los datos no se cargaron bien.");
        try
        {
            CopiaDiaria();
            // Escribir aparte y renombrar evita un archivo a medias si se va la luz.
            var temporal = _archivo + ".tmp";
            using (var f = File.Create(temporal))
            {
                JsonSerializer.Serialize(f, datos, Json.Legible.Datos);
                f.Flush(flushToDisk: true);
            }
            File.Move(temporal, _archivo, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErrorDatos("No se guardó: " + e.Message);
        }
    }

    public void Dispose() => _candado?.Dispose();
}
