using CuentasTiempos;
using Xunit;

public class AlmacenPruebas
{
    private readonly string _dir = Path.Combine(Directory.CreateTempSubdirectory("cuentas-").FullName, "datos");
    private static Datos Con(string nombre) => new() { Clientes = [new Cliente { Id = "1", Nombre = nombre }], Movimientos = [] };

    [Fact]
    public void EmpiezaVacioGuardaYRecupera()
    {
        using (var a = new Almacen(_dir)) { Assert.Empty(a.Cargar().Clientes!); a.Guardar(Con("Ñoño")); }
        using var b = new Almacen(_dir);
        Assert.Equal("Ñoño", b.Cargar().Clientes![0].Nombre);
        Assert.Contains("Ñoño", File.ReadAllText(Path.Combine(_dir, "datos.json")));
    }

    [Theory]
    [InlineData("{roto")] [InlineData("{}")] [InlineData("null")] [InlineData("")]
    [InlineData("""{"clientes":[],"movimientos":[{"tipo":"raro","monto":5}]}""")]
    public void UnArchivoDanadoNoSeSobrescribe(string malo)
    {
        Directory.CreateDirectory(_dir);
        var f = Path.Combine(_dir, "datos.json");
        File.WriteAllText(f, malo);
        using var a = new Almacen(_dir);
        Assert.Contains("dañado", Assert.Throws<ErrorDatos>(() => a.Cargar()).Message);
        Assert.Throws<ErrorDatos>(() => a.Guardar(Con("X")));
        Assert.Equal(malo, File.ReadAllText(f));
    }

    [Fact]
    public void LeeLosDatosDeLaVersionAnterior()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "datos.json"), """
            {"version":1,"clientes":[{"id":"a","numero":1,"nombre":"Ana","telefono":"","nota":"","limite":null}],
            "movimientos":[{"id":"m","clienteId":"a","tipo":"jugada","fecha":"2026-12-24","creado":1766600000000,"nota":"",
            "lineas":[{"numero":"07","monto":5000}],"monto":5000,"sorteo":"Noche","anulado":true}]}
            """);
        using var a = new Almacen(_dir);
        var m = a.Cargar().Movimientos![0];
        Assert.True(m.Anulado);
        Assert.Equal((5000L, "Noche"), (m.Monto, Cuentas.Detalle(m)));
    }

    [Fact]
    public void UnaCopiaPorDiaYMaximoTreinta()
    {
        var dia = 0;
        using var a = new Almacen(_dir, () => new DateTime(2026, 1, 1).AddDays(dia));
        a.Cargar();
        for (; dia < 40; dia++) { a.Guardar(Con("d" + dia)); a.Guardar(Con("d" + dia)); }
        var copias = Directory.GetFiles(Path.Combine(_dir, "copias")).Order().ToArray();
        Assert.Equal(30, copias.Length);
        Assert.EndsWith("datos-2026-02-09.json", copias[^1]);
    }

    [Fact]
    public void SiFaltaElArchivoPeroHayCopiasAvisa()
    {
        using (var a = new Almacen(_dir)) { a.Cargar(); a.Guardar(Con("Ana")); a.Guardar(Con("Ana")); }
        File.Delete(Path.Combine(_dir, "datos.json"));
        using var b = new Almacen(_dir);
        Assert.Contains("copias", Assert.Throws<ErrorDatos>(() => b.Cargar()).Message);
    }

    [Fact]
    public void NoSeAbreDosVeces()
    {
        using var a = new Almacen(_dir);
        a.Cargar();
        using var b = new Almacen(_dir);
        Assert.Contains("ya está abierto", Assert.Throws<ErrorDatos>(() => b.Cargar()).Message);
    }
}
