using CuentasTiempos;
using Xunit;

public class CuentasPruebas
{
    private static Movimiento Mov(string tipo, long monto, string fecha = "2026-12-24", long creado = 1, bool anulado = false) =>
        new() { Tipo = tipo, Monto = monto, Fecha = fecha, Creado = creado, Anulado = anulado };

    [Theory]
    [InlineData("5000", 5000L)] [InlineData("5.000", 5000L)] [InlineData("5,000", 5000L)] [InlineData("₡5 000", 5000L)]
    [InlineData(" 5000 ", 5000L)] [InlineData("1.250.000", 1250000L)]
    [InlineData("", null)] [InlineData(null, null)] [InlineData("0", null)] [InlineData("-500", null)] [InlineData("abc", null)]
    [InlineData("5.00", null)] [InlineData("50.5", null)] [InlineData("5.0000", null)] [InlineData("99999999999", null)]
    public void LeerMonto(string? texto, long? esperado) => Assert.Equal(esperado, Cuentas.LeerMonto(texto));

    [Fact]
    public void SaldoSumaYRestaLoQueToca()
    {
        Assert.Equal(-37500, Cuentas.Saldo([Mov("jugada", 5000), Mov("premio", 42500)]));
        Assert.Equal(0, Cuentas.Saldo([Mov("jugada", 5000), Mov("premio", 42500), Mov("pago", 37500)]));
        Assert.Equal(3000, Cuentas.Saldo([Mov("jugada", 5000), Mov("abono", 2000)]));
    }

    [Fact]
    public void LosAnuladosNoCuentan()
    {
        Movimiento[] movs = [Mov("jugada", 5000), Mov("jugada", 9000, anulado: true)];
        Assert.Equal(5000, Cuentas.Saldo(movs));
        Assert.DoesNotContain("9.000", Cuentas.Resumen(new Cliente { Nombre = "Ana" }, movs));
    }

    [Fact]
    public void EnElLimiteTodaviaNoSePasa()
    {
        Assert.Equal(Estado.Debe, Cuentas.EstadoDe(5000, 5000));
        Assert.Equal(Estado.Pasado, Cuentas.EstadoDe(5001, 5000));
        Assert.Equal(Estado.Debe, Cuentas.EstadoDe(5000, null));
        Assert.Equal(Estado.AlDia, Cuentas.EstadoDe(0, 5000));
        Assert.Equal(Estado.AFavor, Cuentas.EstadoDe(-1, 5000));
    }

    [Fact]
    public void AcumuladoOrdenaPorFechaAunqueSeAnoteDespues() => Assert.Equal([3000L, 2000L],
        Cuentas.ConAcumulado([Mov("abono", 1000), Mov("jugada", 3000, "2026-12-20", 2)]).Select(x => x.Acumulado));

    [Theory]
    [InlineData(10, "Mediodía")] [InlineData(15, "Tarde")] [InlineData(19, "Nica 6pm")]
    public void SugiereElSorteoPorHoraYSiNoElUltimoUsado(int hora, string esperado) => Assert.Equal(esperado, Cuentas.SorteoSugerido(
        ["Mediodía", "Tarde", "Nica 6pm"],
        [Mov("jugada", 1, creado: 1) with { Sorteo = "Tarde" }, Mov("jugada", 1, creado: 2) with { Sorteo = "Nica 6pm" }], hora));

    [Fact]
    public void SiElUltimoSorteoSeQuitoSugiereElPrimero() =>
        Assert.Equal("Nica", Cuentas.SorteoSugerido(["Nica", "Panamá"], [Mov("jugada", 1) with { Sorteo = "Noche" }], 19));

    [Fact]
    public void ResumenConservaElSaldoAnterior()
    {
        var t = Cuentas.Resumen(new Cliente { Nombre = "María" }, Enumerable.Range(0, 20).Select(i => Mov("jugada", 1000, creado: i)));
        Assert.Contains("Estado de cuenta: María", t);
        Assert.Contains("Saldo anterior: debe ₡5.000", t);
        Assert.EndsWith("*Debe ₡20.000*", t);
    }
}
