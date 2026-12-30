using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CuentasTiempos;
using Xunit;

public static class AppDePrueba
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>Usa la ventana real con teclado y botones, sin mostrarla en pantalla.</summary>
public class RecorridoPruebas
{
    private static T Uno<T>(Window w, Func<T, bool> f) where T : Control
    {
        Dispatcher.UIThread.RunJobs();
        return w.GetVisualDescendants().OfType<T>().First(f);
    }

    private static void Clic(Window w, string texto)
    {
        Uno<Button>(w, b => b.Content as string == texto).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static void Teclear(Window w, params string[] textos)
    {
        for (var i = 0; i < textos.Length; i++)
        {
            if (i > 0) Enter(w);
            if (textos[i] != "") w.KeyTextInput(textos[i]);
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void Enter(Window w)
    {
        w.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        // Sin soltar la tecla: la ventana puede haberse cerrado ya.
        Dispatcher.UIThread.RunJobs();
    }

    private static Window Dialogo(Window w) { Dispatcher.UIThread.RunJobs(); return w.OwnedWindows.Single(); }
    private static string Saldo(Window w) => Uno<TextBlock>(w, t => t.Name == "Saldo").Text!;
    private static bool Dice(Window w, string texto)
    {
        Dispatcher.UIThread.RunJobs();
        return w.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text?.Contains(texto) == true);
    }

    private static void Foto(Window w, string nombre)
    {
        if (Environment.GetEnvironmentVariable("FOTOS") is not { Length: > 0 } dir) return;
        Dispatcher.UIThread.RunJobs();
        w.CaptureRenderedFrame()?.Save(Path.Combine(dir, nombre + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }

    private static void Anotar(Window w, string boton, string monto, string guardar)
    {
        Clic(w, boton);
        var d = Dialogo(w);
        Teclear(d, monto);
        Clic(d, guardar);
        Assert.Empty(w.OwnedWindows);
    }

    [Fact]
    public async Task ClienteJugadaAbonoPremioPagoAnularYReabrir()
    {
        var dir = Directory.CreateTempSubdirectory("cuentas-").FullName;
        using var sesion = HeadlessUnitTestSession.StartNew(typeof(AppDePrueba));
        await sesion.Dispatch(async () =>
        {
            var w = new VentanaPrincipal(new Almacen(dir));
            w.Show();
            Clic(w, "Nuevo cliente");
            var d = Dialogo(w);
            Teclear(d, "María");
            Uno<TextBox>(d, t => Avalonia.Automation.AutomationProperties.GetName(t) == "Límite de deuda").Text = "10.000";
            Foto(d, "cliente");
            Enter(d);
            Assert.Empty(w.OwnedWindows);

            // Jugada completa solo con el teclado: monto, Enter para agregar y Enter para guardar.
            Clic(w, "Anotar jugada");
            d = Dialogo(w);
            Teclear(d, "11.000");
            Assert.True(Dice(d, "Quedaría: debe ₡11.000. Pasa su límite de ₡10.000."));
            Foto(d, "jugada");
            Enter(d);
            Enter(d);
            Assert.Empty(w.OwnedWindows);
            Assert.Equal("₡11.000", Saldo(w));
            Assert.True(Dice(w, "Pasó su límite"));

            Anotar(w, "Abono", "4.000", "Guardar abono");
            Assert.Equal("₡7.000", Saldo(w));
            Anotar(w, "Premio", "42.500", "Guardar premio");
            Assert.Equal("₡35.500", Saldo(w));
            Assert.True(Dice(w, "A favor"));
            Anotar(w, "Pagarle", "35500", "Guardar pago");
            Assert.Equal("₡0", Saldo(w));

            Clic(w, "Abono");
            d = Dialogo(w);
            Teclear(d, "5.00");
            Clic(d, "Guardar abono");
            Assert.True(Dice(d, "no se entiende"));
            Clic(d, "Cancelar");

            Clic(w, "Anular"); // el más reciente: el pago
            Clic(Dialogo(w), "Anular");
            Assert.Equal("₡35.500", Saldo(w));

            Clic(w, "Copiar resumen");
            Assert.EndsWith("*A favor ₡35.500*", await w.Clipboard!.TryGetTextAsync());

            Clic(w, "Nuevo cliente");
            d = Dialogo(w);
            Teclear(d, "Carlos");
            Enter(d);
            Uno<TextBox>(w, t => t.PlaceholderText?.StartsWith("Buscar") == true).Text = "maria";
            Dispatcher.UIThread.RunJobs();
            Assert.DoesNotContain(w.GetVisualDescendants().OfType<Button>(), b => Nombre(b).StartsWith("2 Carlos"));
            Uno<Button>(w, b => Nombre(b).StartsWith("1 María")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("₡35.500", Saldo(w));
            Uno<TextBox>(w, t => t.PlaceholderText?.StartsWith("Buscar") == true).Text = "";
            Foto(w, "principal");
            w.Close();

            w = new VentanaPrincipal(new Almacen(dir));
            w.Show();
            Assert.True(Dice(w, "₡35.500"));
            Assert.True(Dice(w, "Carlos"));
            w.Close();

            File.WriteAllText(Path.Combine(dir, "datos.json"), "{x");
            w = new VentanaPrincipal(new Almacen(dir));
            w.Show();
            Assert.True(Dice(w, "No se pudieron abrir los datos"));
            w.Close();
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SorteosSeAgreganSeQuitanYQuedanGuardados()
    {
        var dir = Directory.CreateTempSubdirectory("cuentas-").FullName;
        // Archivo de la versión anterior, sin lista de sorteos.
        File.WriteAllText(Path.Combine(dir, "datos.json"), """
            {"clientes":[{"id":"a","numero":1,"nombre":"Ana","telefono":"","nota":""}],
            "movimientos":[{"id":"m","clienteId":"a","tipo":"jugada","fecha":"2026-12-24","creado":1,"monto":5000,"sorteo":"Noche"}]}
            """);
        using var sesion = HeadlessUnitTestSession.StartNew(typeof(AppDePrueba));
        await sesion.Dispatch(() =>
        {
            var w = new VentanaPrincipal(new Almacen(dir));
            w.Show();
            Clic(w, "Sorteos");
            var d = Dialogo(w);
            Assert.True(Dice(d, "Mediodía"));
            Teclear(d, "tarde");
            Enter(d);
            Assert.True(Dice(d, "ya está en la lista"));
            Uno<TextBox>(d, _ => true).Text = "";
            Teclear(d, "Nica 3pm");
            Enter(d);
            foreach (var s in new[] { "Mediodía", "Tarde", "Noche", "Nica 3pm" })
                Uno<Button>(d, b => Nombre(b) == "Quitar " + s).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Clic(d, "Guardar sorteos");
            Assert.True(Dice(d, "Deja al menos un sorteo"));
            Teclear(d, "Nica 3pm", "Panamá"); // el segundo queda escrito, sin agregar
            Foto(d, "sorteos");
            Clic(d, "Guardar sorteos");
            Assert.Empty(w.OwnedWindows);

            Uno<Button>(w, b => Nombre(b).StartsWith("1 Ana")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Foto(w, "principal");
            Assert.True(Dice(w, "Noche")); // lo ya anotado no cambia
            Clic(w, "Anotar jugada");
            d = Dialogo(w);
            var combo = Uno<ComboBox>(d, _ => true);
            Assert.Equal(["Nica 3pm", "Panamá"], combo.Items.Cast<string>());
            combo.SelectedItem = "Panamá";
            Teclear(d, "1000");
            Clic(d, "Guardar jugada");
            Assert.True(Dice(w, "Panamá"));
            w.Close();

            using var a = new Almacen(dir);
            var datos = a.Cargar();
            Assert.Equal(["Nica 3pm", "Panamá"], datos.Sorteos);
            Assert.Equal(["Noche", "Panamá"], datos.Movimientos!.Select(m => m.Sorteo));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task VariasJugadasSeguidasQuedanAparte()
    {
        var dir = Directory.CreateTempSubdirectory("cuentas-").FullName;
        File.WriteAllText(Path.Combine(dir, "datos.json"), """
            {"clientes":[{"id":"a","numero":1,"nombre":"Ana","telefono":"","nota":""}],"movimientos":[]}
            """);
        using var sesion = HeadlessUnitTestSession.StartNew(typeof(AppDePrueba));
        await sesion.Dispatch(() =>
        {
            var w = new VentanaPrincipal(new Almacen(dir));
            w.Show();
            Uno<Button>(w, b => Nombre(b).StartsWith("1 Ana")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Clic(w, "Anotar jugada");
            var d = Dialogo(w);
            Enter(d); // vacío y sin lista: no guarda nada
            Assert.True(Dice(d, "no se entiende"));
            Teclear(d, "1.000", "9.999", "2000");
            Enter(d);
            Teclear(d, "abc");
            Enter(d);
            Assert.True(Dice(d, "no se entiende"));
            Uno<TextBox>(d, t => Nombre(t) == "Monto de la jugada").Text = "";
            Uno<Button>(d, b => Nombre(b) == "Quitar jugada 2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Teclear(d, "500"); // escrito, sin agregar: también cuenta
            Assert.True(Dice(d, "3 jugadas: ₡3.500. Quedaría: debe ₡3.500."));
            Foto(d, "varias");
            Clic(d, "Guardar 3 jugadas");
            Assert.Empty(w.OwnedWindows);
            Assert.Equal("₡3.500", Saldo(w));
            Foto(w, "varias-principal");

            // Anular quita solo una: la más reciente.
            Clic(w, "Anular");
            Clic(Dialogo(w), "Anular");
            Assert.Equal("₡3.000", Saldo(w));

            // Cancelar con jugadas pendientes avisa una vez y luego descarta.
            Clic(w, "Anotar jugada");
            d = Dialogo(w);
            Teclear(d, "7000");
            Enter(d);
            Clic(d, "Cancelar");
            Assert.True(Dice(d, "1 jugada sin guardar"));
            Clic(d, "Cancelar");
            Assert.Empty(w.OwnedWindows);
            Assert.Equal("₡3.000", Saldo(w));
            w.Close();

            using var a = new Almacen(dir);
            var movs = a.Cargar().Movimientos!;
            Assert.Equal([1000L, 2000, 500], movs.OrderBy(m => m.Creado).Select(m => m.Monto));
            Assert.Equal(3, movs.Select(m => m.Id).Distinct().Count());
            Assert.Single(movs.Select(m => (m.Sorteo, m.Fecha)).Distinct());
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ListaSeOrdenaAPreferenciaYLosMovimientosTienenColor()
    {
        var dir = Directory.CreateTempSubdirectory("cuentas-").FullName;
        File.WriteAllText(Path.Combine(dir, "datos.json"), """
            {"clientes":[{"id":"b","numero":3,"nombre":"Beto"},{"id":"a","numero":2,"nombre":"Álvaro"},{"id":"z","numero":1,"nombre":"Zoe"}],
            "movimientos":[{"id":"1","clienteId":"a","tipo":"jugada","fecha":"2026-12-24","creado":1,"monto":5000},
            {"id":"2","clienteId":"b","tipo":"jugada","fecha":"2026-12-24","creado":2,"monto":1000},
            {"id":"3","clienteId":"z","tipo":"jugada","fecha":"2026-12-24","creado":3,"monto":2000},
            {"id":"4","clienteId":"z","tipo":"premio","fecha":"2026-12-24","creado":4,"monto":300},
            {"id":"5","clienteId":"z","tipo":"abono","fecha":"2026-12-24","creado":5,"monto":200},
            {"id":"6","clienteId":"z","tipo":"pago","fecha":"2026-12-24","creado":6,"monto":100},
            {"id":"7","clienteId":"z","tipo":"premio","fecha":"2026-12-24","creado":7,"monto":900,"anulado":true}]}
            """);
        using var sesion = HeadlessUnitTestSession.StartNew(typeof(AppDePrueba));
        await sesion.Dispatch(() =>
        {
            var w = new VentanaPrincipal(new Almacen(dir));
            w.Show();
            string Orden()
            {
                Dispatcher.UIThread.RunJobs();
                return string.Concat(w.GetVisualDescendants().OfType<Button>().Select(Nombre)
                    .Where(n => n.Length > 2 && char.IsDigit(n[0])).Select(n => n[2]));
            }
            var combo = Uno<ComboBox>(w, _ => true);
            Assert.Equal("ÁZB", Orden()); // como antes: más deuda primero
            combo.SelectedItem = "Nombre (A-Z)";
            Assert.Equal("ÁBZ", Orden());
            combo.SelectedItem = "Número de cliente";
            Assert.Equal("ZÁB", Orden());
            combo.SelectedItem = "Último movimiento";
            Assert.Equal("ZBÁ", Orden());
            Assert.False(Dice(w, "Mover:"));

            combo.SelectedItem = "Mi orden";
            Assert.Equal("BÁZ", Orden());
            Uno<Button>(w, b => Nombre(b).StartsWith("1 Zoe")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(Dice(w, "Mover:"));
            Clic(w, "Subir");
            Assert.Equal("BZÁ", Orden());
            Clic(w, "Al inicio");
            Clic(w, "Subir"); // ya está arriba: no cambia
            Assert.Equal("ZBÁ", Orden());
            Clic(w, "Bajar");
            Assert.Equal("BZÁ", Orden());

            foreach (var (monto, color) in new[] { ("+₡2.000", Ui.Verde), ("−₡200", Ui.Verde), ("−₡300", Ui.Rojo), ("+₡100", Ui.Rojo), ("−₡900", Ui.Suave) })
                Assert.Same(color, Uno<TextBlock>(w, t => t.Text == monto).Foreground);
            Foto(w, "orden-colores");
            w.Close();

            w = new VentanaPrincipal(new Almacen(dir));
            w.Show();
            Assert.Equal("BZÁ", Orden());
            Assert.Equal("Mi orden", Uno<ComboBox>(w, _ => true).SelectedItem);
            w.Close();
            return true;
        }, CancellationToken.None);
    }

    private static string Nombre(Control b) => Avalonia.Automation.AutomationProperties.GetName(b) ?? "";
}
