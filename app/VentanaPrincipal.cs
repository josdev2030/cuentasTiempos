using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace CuentasTiempos;

public sealed class VentanaPrincipal : Window
{
    private const string AnchosTabla = "100,*,130,180,80";
    private readonly Almacen _almacen;
    private readonly StackPanel _lista = new();
    private readonly ContentControl _cuenta = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly TextBox _buscar = new() { PlaceholderText = "Buscar nombre, número o teléfono" };
    private readonly TextBlock _teDeben = Ui.Texto("", 20, Ui.Ambar, true), _debes = Ui.Texto("", 20, Ui.Verde, true);
    private readonly TextBlock _aviso = Ui.Texto("", color: Brushes.White);
    private readonly Border _cajaAviso;
    private readonly DispatcherTimer _reloj = new();
    private List<Cliente> _clientes = [];
    private List<Movimiento> _movs = [];
    private List<string> _sorteos = Datos.SorteosIniciales;
    private string _orden = Cuentas.Ordenes[0].Clave;
    private string? _elegido;
    private readonly ComboBox _ordenar = new() { ItemsSource = Cuentas.Ordenes.Select(o => o.Nombre).ToList() };
    private readonly StackPanel _mover;

    public VentanaPrincipal(Almacen almacen)
    {
        _almacen = almacen;
        Title = "Cuentas Tiempos";
        (Width, Height, MinWidth, MinHeight) = (1180, 740, 900, 540);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.Fondo;
        using (var icono = AssetLoader.Open(new Uri("avares://CuentasTiempos/icono.png"))) Icon = new WindowIcon(icono);

        var nuevo = Ui.Boton("Nuevo cliente", () => EditarCliente(null), principal: true);
        nuevo.HorizontalAlignment = HorizontalAlignment.Stretch;
        nuevo.HorizontalContentAlignment = HorizontalAlignment.Center;
        _ordenar.HorizontalAlignment = HorizontalAlignment.Stretch;
        Avalonia.Automation.AutomationProperties.SetName(_ordenar, "Ordenar clientes");
        var rotulo = Ui.Texto("Ordenar", 13, Ui.Suave);
        rotulo.VerticalAlignment = VerticalAlignment.Center;
        var orden = Ui.Columnas("Auto,*", rotulo, _ordenar.En(1));
        orden.ColumnSpacing = 10;
        _mover = Ui.Fila(8, Ui.Texto("Mover:", 13, Ui.Suave), Ui.Enlace("Al inicio", () => Mover(int.MinValue)),
            Ui.Enlace("Subir", () => Mover(-1)), Ui.Enlace("Bajar", () => Mover(1)));
        foreach (var hijo in _mover.Children) hijo.VerticalAlignment = VerticalAlignment.Center;
        var arriba = Ui.Pila(10,
            Ui.Columnas("*,*", Ui.Pila(0, Ui.Texto("Te deben", 13, Ui.Suave), _teDeben),
                Ui.Pila(0, Ui.Texto("Debes a clientes", 13, Ui.Suave), _debes).En(1)),
            _buscar, nuevo, orden, _mover);
        arriba.Margin = new Thickness(16);
        var sorteos = Ui.Enlace("Sorteos", EditarSorteos);
        var pie = Ui.Fila(12, sorteos, Ui.Enlace("Abrir carpeta de datos", AbrirCarpeta));
        pie.Margin = new Thickness(12, 8);
        DockPanel.SetDock(arriba, Dock.Top);
        DockPanel.SetDock(pie, Dock.Bottom);
        var lado = new Border
        {
            Background = Ui.Papel, BorderBrush = Ui.Borde, BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new DockPanel { Children = { arriba, pie, new ScrollViewer { Content = _lista } } }
        };
        _cajaAviso = new Border
        {
            Background = Ui.Tinta, CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 10), Margin = new Thickness(20),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, IsVisible = false, Child = _aviso
        };
        Content = Ui.Columnas("350,*", lado, _cuenta.En(1), _cajaAviso.En(1));
        _reloj.Tick += (_, _) => { _reloj.Stop(); _cajaAviso.IsVisible = false; };
        Closed += (_, _) => _almacen.Dispose();

        try
        {
            var datos = _almacen.Cargar();
            (_clientes, _movs) = (datos.Clientes!, datos.Movimientos!);
            if (datos.Sorteos is { Count: > 0 }) _sorteos = datos.Sorteos;
            if (Cuentas.Ordenes.Any(o => o.Clave == datos.Orden)) _orden = datos.Orden!;
            ElegirOrden();
            _ordenar.SelectionChanged += (_, _) => CambiarOrden();
            _buscar.TextChanged += (_, _) => PintarLista();
            Pintar();
        }
        catch (Exception e) when (e is ErrorDatos or IOException or UnauthorizedAccessException)
        {
            _buscar.IsEnabled = nuevo.IsEnabled = sorteos.IsEnabled = _ordenar.IsEnabled = _mover.IsVisible = false;
            _cuenta.Content = Mensaje("No se pudieron abrir los datos", e.Message, Ui.Boton("Abrir carpeta de datos", AbrirCarpeta, true));
        }
    }

    // ---------- acciones ----------

    /// <summary>Primero guarda en disco; la pantalla cambia solo si se guardó. Devuelve el error, o null.</summary>
    private string? Guardar(List<Cliente> clientes, List<Movimiento> movs, string? mensaje, List<string>? sorteos = null, string? orden = null)
    {
        sorteos ??= _sorteos;
        orden ??= _orden;
        try { _almacen.Guardar(new Datos { Clientes = clientes, Movimientos = movs, Sorteos = sorteos, Orden = orden }); }
        catch (ErrorDatos e) { return e.Message; }
        (_clientes, _movs, _sorteos, _orden) = (clientes, movs, sorteos, orden);
        Pintar();
        if (mensaje is not null) Avisar(mensaje);
        return null;
    }

    private void ElegirOrden() => _ordenar.SelectedIndex = Array.FindIndex(Cuentas.Ordenes, o => o.Clave == _orden);

    private void CambiarOrden()
    {
        var clave = Cuentas.Ordenes[Math.Max(0, _ordenar.SelectedIndex)].Clave;
        if (clave == _orden || Guardar(_clientes, _movs, null, orden: clave) is not { } error) return;
        ElegirOrden();
        Avisar(error);
    }

    /// <summary>Mueve al cliente elegido en "Mi orden", que es el orden en que se guardan los clientes.</summary>
    private void Mover(int pasos)
    {
        var de = _clientes.FindIndex(c => c.Id == _elegido);
        if (de < 0) return;
        var a = pasos == int.MinValue ? 0 : Math.Clamp(de + pasos, 0, _clientes.Count - 1);
        if (a == de) return;
        List<Cliente> nuevos = [.. _clientes];
        nuevos.RemoveAt(de);
        nuevos.Insert(a, _clientes[de]);
        if (Guardar(nuevos, _movs, null) is { } error) { Avisar(error); return; }
        // La lista se acaba de pintar: hay que esperar a que tenga medidas.
        Dispatcher.UIThread.Post(() => { if (a < _lista.Children.Count) _lista.Children[a].BringIntoView(); }, DispatcherPriority.Background);
    }

    private void Avisar(string texto)
    {
        _aviso.Text = texto;
        _cajaAviso.IsVisible = true;
        _reloj.Stop();
        _reloj.Interval = TimeSpan.FromSeconds(2.5);
        _reloj.Start();
    }

    private async void AbrirCarpeta()
    {
        try
        {
            if (await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(_almacen.Carpeta))) return;
        }
        catch (Exception) { }
        Avisar("La carpeta está en " + _almacen.Carpeta);
    }

    private async void Copiar(Cliente c)
    {
        try
        {
            await Clipboard!.SetTextAsync(Cuentas.Resumen(c, MovsDe(c.Id)));
            Avisar("Resumen copiado. Pégalo en WhatsApp.");
        }
        catch (Exception) { Avisar("No se pudo copiar. Inténtalo de nuevo."); }
    }

    private void EditarCliente(Cliente? cliente) => new FormCliente(cliente, _clientes, nuevo =>
    {
        var antes = _elegido;
        _elegido = nuevo.Id;
        var error = Guardar(cliente is null ? [.. _clientes, nuevo] : [.. _clientes.Select(c => c.Id == nuevo.Id ? nuevo : c)],
            _movs, "Cliente guardado");
        if (error is not null) _elegido = antes;
        return error;
    }).ShowDialog(this);

    private void Anotar(Cliente c, string tipo) => new FormMovimiento(c, tipo, Cuentas.Saldo(MovsDe(c.Id)),
        _sorteos, Cuentas.SorteoSugerido(_sorteos, _movs, DateTime.Now.Hour),
        nuevos => Guardar(_clientes, [.. _movs, .. nuevos], nuevos.Count == 1
            ? $"{Cuentas.NombreDe(tipo)} por {Cuentas.Colones(nuevos[0].Monto)} guardado"
            : $"{nuevos.Count} jugadas por {Cuentas.Colones(nuevos.Sum(m => m.Monto))} guardadas")).ShowDialog(this);

    private void EditarSorteos() =>
        new FormSorteos(_sorteos, nuevos => Guardar(_clientes, _movs, "Sorteos guardados", nuevos)).ShowDialog(this);

    private void Anular(Movimiento m) => new Formulario("Anular movimiento", "Anular",
        () => Guardar(_clientes, [.. _movs.Select(x => x.Id == m.Id ? x with { Anulado = true } : x)], "Movimiento anulado"), true,
        Ui.Texto($"{Cuentas.NombreDe(m.Tipo)} de {Cuentas.Colones(m.Monto)} del {Cuentas.FechaCorta(m.Fecha)}."),
        Ui.Texto("Dejará de contar en el saldo, pero seguirá visible y tachado.")).ShowDialog(this);

    private void BorrarCliente(Cliente c) => new Formulario("Borrar cliente", "Borrar",
        () => Guardar([.. _clientes.Where(x => x.Id != c.Id)], _movs, "Cliente borrado"), true,
        Ui.Texto($"Se borrará a {c.Nombre}. No tiene movimientos.")).ShowDialog(this);

    // ---------- pantallas ----------

    private List<Movimiento> MovsDe(string id) => [.. _movs.Where(m => m.ClienteId == id)];

    private void Pintar()
    {
        PintarLista();
        PintarCuenta();
    }

    private void PintarLista()
    {
        var saldos = _movs.ToLookup(m => m.ClienteId);
        var todos = Cuentas.Ordenar(_clientes, saldos, _orden);
        _teDeben.Text = Cuentas.Colones(todos.Sum(x => Math.Max(0, x.Saldo)));
        _debes.Text = Cuentas.Colones(todos.Sum(x => Math.Min(0, x.Saldo)));

        var q = Cuentas.SinAcentos(_buscar.Text).Trim();
        // Con una búsqueda activa no se ve entre quiénes se mueve.
        _mover.IsVisible = _orden == Cuentas.OrdenManual && q == "" && _clientes.Exists(c => c.Id == _elegido);
        _lista.Children.Clear();
        foreach (var (c, s) in todos)
            if (q == "" || Cuentas.SinAcentos($"{c.Numero} {c.Nombre} {c.Telefono}").Contains(q, StringComparison.Ordinal))
                _lista.Children.Add(FilaCliente(c, s));
        if (_lista.Children.Count == 0)
        {
            var vacio = Ui.Texto(q == "" ? "Todavía no hay clientes." : "Ningún cliente coincide.", color: Ui.Suave);
            vacio.Margin = new Thickness(16);
            _lista.Children.Add(vacio);
        }
    }

    private Button FilaCliente(Cliente c, long saldo)
    {
        var estado = Cuentas.EstadoDe(saldo, c.Limite);
        var boton = Ui.Boton("", () => { _elegido = c.Id; Pintar(); });
        boton.Content = Ui.Columnas("38,*,Auto",
            Ui.Texto(c.Numero.ToString(), color: Ui.Suave),
            Ui.Texto(c.Nombre).En(1),
            Ui.Pila(0, Ui.Texto(Cuentas.Colones(saldo), 14, Ui.Color(estado), true).ALaDerecha(),
                Ui.Texto(Ui.Etiqueta(estado), 12, Ui.Color(estado)).ALaDerecha()).En(2));
        foreach (var hijo in ((Grid)boton.Content).Children) hijo.VerticalAlignment = VerticalAlignment.Center;
        boton.HorizontalAlignment = HorizontalAlignment.Stretch;
        boton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        boton.Padding = new Thickness(16, 10);
        boton.CornerRadius = default;
        boton.Background = c.Id == _elegido ? Ui.Elegido : Ui.Papel;
        boton.BorderBrush = Ui.Borde;
        boton.BorderThickness = new Thickness(0, 0, 0, 1);
        Avalonia.Automation.AutomationProperties.SetName(boton, $"{c.Numero} {c.Nombre}, {Cuentas.SaldoTexto(saldo)}");
        return boton;
    }

    private static StackPanel Mensaje(string titulo, string texto, Control? extra = null)
    {
        var p = Ui.Pila(12, Ui.Texto(titulo, 24, negrita: true), Ui.Texto(texto), extra);
        p.MaxWidth = 460;
        p.VerticalAlignment = VerticalAlignment.Center;
        return p;
    }

    private void PintarCuenta()
    {
        if (_clientes.Find(x => x.Id == _elegido) is not { } c)
        {
            _cuenta.Content = _clientes.Count == 0
                ? Mensaje("Agrega tu primer cliente", "Después podrás anotarle jugadas, premios y abonos.")
                : Mensaje("Elige un cliente", "Aquí verás lo que jugó, lo que pegó y lo que ha abonado.");
            return;
        }
        var movs = MovsDe(c.Id);
        var saldo = Cuentas.Saldo(movs);
        var estado = Cuentas.EstadoDe(saldo, c.Limite);
        var info = string.Join(" · ", new[] { c.Telefono, c.Limite is { } l ? $"Límite {Cuentas.Colones(l)}" : "", c.Nota }.Where(t => t != ""));

        var cabeza = Ui.Columnas("*,Auto",
            Ui.Pila(2, Ui.Texto($"{c.Numero} · {c.Nombre}", 24, negrita: true),
                info == "" ? null : Ui.Texto(info, 13, Ui.Suave),
                Ui.Fila(8, Ui.Enlace("Editar cliente", () => EditarCliente(c)),
                    movs.Count == 0 ? Ui.Enlace("Borrar", () => BorrarCliente(c)) : null)),
            Ui.Pila(0, Ui.Texto(Ui.Etiqueta(estado), 14, Ui.Color(estado), true).ALaDerecha(),
                new TextBlock
                {
                    Name = "Saldo", Text = Cuentas.Colones(saldo), FontSize = 34, FontWeight = FontWeight.Bold, Foreground = Ui.Color(estado)
                }.ALaDerecha()).En(1));
        var botones = Ui.Columnas("*,Auto",
            Ui.Fila(8, Ui.Boton("Anotar jugada", () => Anotar(c, Cuentas.Jugada), true), Ui.Boton("Premio", () => Anotar(c, Cuentas.Premio)),
                Ui.Boton("Abono", () => Anotar(c, Cuentas.Abono)), Ui.Boton("Pagarle", () => Anotar(c, Cuentas.Pago))),
            Ui.Boton("Copiar resumen", () => Copiar(c)).En(1));
        var arriba = Ui.Pila(18, cabeza, botones);
        arriba.Margin = new Thickness(0, 0, 0, 18);
        DockPanel.SetDock(arriba, Dock.Top);

        var titulos = Ui.Columnas(AnchosTabla, Ui.Texto("Fecha", 13, Ui.Suave, true), Ui.Texto("Movimiento", 13, Ui.Suave, true).En(1),
            Ui.Texto("Monto", 13, Ui.Suave, true).ALaDerecha().En(2), Ui.Texto("Saldo", 13, Ui.Suave, true).ALaDerecha().En(3));
        titulos.Margin = new Thickness(14, 10);
        DockPanel.SetDock(titulos, Dock.Top);
        var leyenda = Ui.Fila(16, Ui.Texto("● Entra: jugadas y abonos", 12, Ui.Verde), Ui.Texto("● Sale: premios y pagos", 12, Ui.Rojo));
        leyenda.Margin = new Thickness(2, 0, 0, 8);
        DockPanel.SetDock(leyenda, Dock.Top);
        // Solo crea las filas visibles: la cuenta sigue ágil con miles de movimientos.
        var filas = new ItemsControl
        {
            ItemsSource = Enumerable.Reverse(Cuentas.ConAcumulado(movs)).Select(x => new FilaTabla(x.Mov, x.Acumulado)).ToList(),
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<FilaTabla>((f, _) => f is null ? null : FilaMovimiento(f.Mov, f.Acumulado))
        };
        leyenda.IsVisible = movs.Count > 0;
        Control tabla = movs.Count == 0
            ? Ui.Texto("Sin movimientos. Empieza con \"Anotar jugada\".", color: Ui.Suave)
            : new Border
            {
                Background = Ui.Papel, BorderBrush = Ui.Borde, BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top,
                Child = new DockPanel { Children = { titulos, new ScrollViewer { Content = filas } } }
            };
        _cuenta.Content = new DockPanel { Margin = new Thickness(28, 24), Children = { arriba, leyenda, tabla } };
    }

    private sealed record FilaTabla(Movimiento Mov, long Acumulado);

    private Border FilaMovimiento(Movimiento m, long acumulado)
    {
        var suma = Cuentas.Signo(m.Tipo) > 0;
        var tinta = m.Anulado ? Ui.Suave : Ui.Tinta;
        var color = m.Anulado ? Ui.Suave : Cuentas.EsEntrada(m.Tipo) ? Ui.Verde : Ui.Rojo;
        var detalle = Cuentas.Detalle(m);
        TextBlock[] tachables =
        [
            Ui.Texto(Cuentas.FechaCorta(m.Fecha), color: tinta), Ui.Texto(Cuentas.NombreDe(m.Tipo), color: color, negrita: true),
            Ui.Texto(detalle, 13, Ui.Suave), Ui.Texto((suma ? "+" : "−") + Cuentas.Colones(m.Monto), color: color, negrita: true)
        ];
        if (m.Anulado) foreach (var t in tachables) t.TextDecorations = TextDecorations.Strikethrough;
        var fila = Ui.Columnas(AnchosTabla, tachables[0], Ui.Pila(0, tachables[1], detalle == "" ? null : tachables[2]).En(1),
            tachables[3].ALaDerecha().En(2),
            Ui.Texto(m.Anulado ? "Anulado" : Cuentas.SaldoTexto(acumulado), color: tinta).ALaDerecha().En(3));
        if (!m.Anulado)
        {
            var anular = Ui.Enlace("Anular", () => Anular(m)).ALaDerecha().En(4);
            anular.VerticalAlignment = VerticalAlignment.Top;
            anular.Padding = new Thickness(4, 0);
            fila.Children.Add(anular);
        }
        return new Border
        {
            BorderBrush = Ui.Borde, BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new Border { BorderBrush = m.Anulado ? Ui.Borde : color, BorderThickness = new Thickness(4, 0, 0, 0), Padding = new Thickness(10, 10, 14, 10), Child = fila }
        };
    }
}
