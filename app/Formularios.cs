using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace CuentasTiempos;

/// <summary>Ventana de diálogo. <paramref name="alGuardar"/> devuelve un texto de error, o null si salió bien.</summary>
public class Formulario : Window
{
    private readonly TextBlock _error = Ui.Texto("", color: Ui.Rojo);

    protected Control? Foco;

    public Formulario(string titulo, string boton, Func<string?>? alGuardar = null, bool peligro = false, params Control[] cuerpo)
    {
        Title = titulo;
        Width = 460;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.Papel;
        AlGuardar = alGuardar;

        _error.IsVisible = false;
        var cancelar = Ui.Boton("Cancelar", Close);
        cancelar.IsCancel = true;
        var guardar = Ui.Boton(boton, Enviar, principal: true);
        guardar.IsDefault = true;
        if (peligro)
        {
            guardar.Resources["AccentButtonBackground"] = Ui.Rojo;
            guardar.Resources["AccentButtonBackgroundPointerOver"] = guardar.Resources["AccentButtonBackgroundPressed"] = Brush.Parse("#8f1d17");
        }
        var pie = Ui.Pila(12, _error, Ui.Fila(8, cancelar, guardar).ALaDerecha());
        pie.Margin = new Thickness(24, 12, 24, 20);
        DockPanel.SetDock(pie, Dock.Bottom);

        Cuerpo = Ui.Pila(14, [Ui.Texto(titulo, 20, negrita: true), .. cuerpo]);
        Cuerpo.Margin = new Thickness(24, 20, 24, 4);
        Content = new DockPanel { Children = { pie, new ScrollViewer { Content = Cuerpo } } };

        Opened += (_, _) =>
        {
            // En pantallas pequeñas el cuerpo se desplaza y los botones siguen a la vista.
            if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } p) MaxHeight = p.WorkingArea.Height / p.Scaling - 50;
            Foco?.Focus();
        };
    }

    protected StackPanel Cuerpo { get; }
    protected Func<string?>? AlGuardar { get; set; }

    private void Enviar()
    {
        var error = AlGuardar?.Invoke();
        MostrarError(error);
        if (error is null) Close();
    }

    protected void MostrarError(string? error)
    {
        _error.Text = error;
        _error.IsVisible = error is not null;
    }
}

public sealed class FormCliente : Formulario
{
    public FormCliente(Cliente? cliente, IReadOnlyList<Cliente> todos, Func<Cliente, string?> guardar)
        : base(cliente is null ? "Nuevo cliente" : "Editar cliente", "Guardar cliente")
    {
        var siguiente = todos.Count == 0 ? 1 : todos.Max(c => c.Numero) + 1;
        var numero = new TextBox { Text = (cliente?.Numero ?? siguiente).ToString(), MaxLength = 6 };
        var nombre = new TextBox { Text = cliente?.Nombre, MaxLength = 80 };
        var telefono = new TextBox { Text = cliente?.Telefono, MaxLength = 30 };
        var limite = new TextBox { Text = cliente?.Limite is { } l ? Cuentas.Colones(l) : "", MaxLength = 20 };
        var nota = new TextBox { Text = cliente?.Nota, MaxLength = 200 };
        var fila = Ui.Columnas("90,*", Ui.Campo("Número", numero), Ui.Campo("Nombre", nombre).En(1));
        fila.ColumnSpacing = 12;
        Cuerpo.Children.AddRange([fila, Ui.Campo("Teléfono", telefono),
            Ui.Campo("Límite de deuda", limite, "Opcional. Si debe más que esto, sale en rojo."), Ui.Campo("Nota", nota)]);
        Foco = nombre;

        AlGuardar = () =>
        {
            if (!int.TryParse(numero.Text?.Trim(), out var n) || n < 1) return "El número de cliente debe ser 1 o mayor.";
            if (todos.Any(c => c.Numero == n && c.Id != cliente?.Id)) return $"Ya hay un cliente con el número {n}.";
            if (string.IsNullOrWhiteSpace(nombre.Text)) return "Escribe el nombre.";
            var conLimite = !string.IsNullOrWhiteSpace(limite.Text);
            var tope = Cuentas.LeerMonto(limite.Text);
            if (conLimite && tope is null) return "El límite no se entiende. Ejemplo: 10.000";
            return guardar(new Cliente
            {
                Id = cliente?.Id ?? Guid.NewGuid().ToString(), Numero = n, Nombre = nombre.Text.Trim(),
                Telefono = telefono.Text?.Trim() ?? "", Nota = nota.Text?.Trim() ?? "", Limite = tope
            });
        };
    }
}

/// <summary>Lista de sorteos que se ofrece al anotar jugadas y premios de cualquier cliente.</summary>
public sealed class FormSorteos : Formulario
{
    private readonly List<string> _sorteos;
    private readonly StackPanel _filas = new() { Margin = new Thickness(0, 0, 14, 0) };
    private readonly TextBox _nuevo = new() { MaxLength = 40, PlaceholderText = "Nombre del sorteo" };

    public FormSorteos(IEnumerable<string> sorteos, Func<List<string>, string?> guardar) : base("Sorteos", "Guardar sorteos")
    {
        _sorteos = [.. sorteos];
        var agregar = Ui.Boton("Agregar", Agregar);
        agregar.VerticalAlignment = VerticalAlignment.Bottom;
        var alta = Ui.Columnas("*,Auto", Ui.Campo("Agregar sorteo", _nuevo), agregar.En(1));
        alta.ColumnSpacing = 8;
        Cuerpo.Children.AddRange([Ui.Texto("Salen al anotar jugadas y premios de todos los clientes. Quitar uno no cambia lo ya anotado.", color: Ui.Suave),
            new ScrollViewer { Content = _filas, MaxHeight = 260 }, alta]);
        Foco = _nuevo;
        // Enter agrega lo escrito; con el campo vacío, guarda.
        _nuevo.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(_nuevo.Text)) return;
            e.Handled = true;
            Agregar();
        };
        Pintar();

        AlGuardar = () =>
        {
            // Si quedó un nombre escrito sin agregar, también cuenta.
            if (!string.IsNullOrWhiteSpace(_nuevo.Text) && Sumar() is { } error) return error;
            return _sorteos.Count == 0 ? "Deja al menos un sorteo." : guardar([.. _sorteos]);
        };
    }

    private void Agregar()
    {
        MostrarError(Sumar());
        _nuevo.Focus();
    }

    private string? Sumar()
    {
        var nombre = _nuevo.Text?.Trim() ?? "";
        if (nombre == "") return "Escribe el nombre del sorteo.";
        if (_sorteos.Any(s => Cuentas.SinAcentos(s) == Cuentas.SinAcentos(nombre))) return $"\"{nombre}\" ya está en la lista.";
        _sorteos.Add(nombre);
        _nuevo.Text = "";
        Pintar();
        return null;
    }

    private void Pintar()
    {
        _filas.Children.Clear();
        foreach (var s in _sorteos)
        {
            var nombre = Ui.Texto(s);
            nombre.VerticalAlignment = VerticalAlignment.Center;
            var quitar = Ui.Enlace("Quitar", () => { _sorteos.Remove(s); MostrarError(null); Pintar(); }).En(1);
            Avalonia.Automation.AutomationProperties.SetName(quitar, "Quitar " + s);
            _filas.Children.Add(new Border
            {
                BorderBrush = Ui.Borde, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 6),
                Child = Ui.Columnas("*,Auto", nombre, quitar)
            });
        }
    }
}

public sealed class FormMovimiento : Formulario
{
    private readonly Cliente _cliente;
    private readonly string _tipo;
    private readonly long _saldo;
    private readonly TextBox _monto = new() { MaxLength = 20 };
    private readonly TextBlock _queda = Ui.Texto("");

    public FormMovimiento(Cliente cliente, string tipo, long saldo, IReadOnlyList<string> sorteos, string sugerido,
        Func<Movimiento, string?> guardar)
        : base(Titulo(tipo), "Guardar " + (tipo == Cuentas.Pago ? "pago" : tipo))
    {
        (_cliente, _tipo, _saldo) = (cliente, tipo, saldo);
        var fecha = new CalendarDatePicker
        {
            SelectedDate = DateTime.Today, SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd/MM/yyyy"
        };
        var sorteo = new ComboBox { ItemsSource = sorteos, SelectedItem = sugerido };
        var metodo = new ComboBox { ItemsSource = new[] { "SINPE", "Efectivo", "Otro" }, SelectedIndex = 0 };
        var nota = new TextBox { MaxLength = 200 };
        var conSorteo = tipo is Cuentas.Jugada or Cuentas.Premio;

        var pareja = Ui.Columnas("*,*", Ui.Campo("Fecha", fecha),
            (conSorteo ? Ui.Campo("Sorteo", sorteo) : Ui.Campo("Forma de pago", metodo)).En(1));
        pareja.ColumnSpacing = 12;
        Cuerpo.Children.Add(Ui.Texto($"{cliente.Numero} · {cliente.Nombre}"));
        Foco = _monto;
        _monto.TextChanged += (_, _) => Calcular();
        Cuerpo.Children.AddRange([Ui.Campo(tipo switch
        {
            Cuentas.Jugada => "Monto total de la jugada", Cuentas.Premio => "Cuánto pegó",
            Cuentas.Abono => "Cuánto abonó el cliente", _ => "Cuánto se le entregó"
        }, _monto), pareja]);
        Cuerpo.Children.AddRange([Ui.Campo("Nota (opcional)", nota),
            new Border { Background = Ui.Fondo, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10), Child = _queda }]);
        Calcular();

        AlGuardar = () =>
        {
            if (fecha.SelectedDate is not { } dia) return "Elige la fecha.";
            var monto = Cuentas.LeerMonto(_monto.Text);
            if (monto is null) return "El monto no se entiende. Ejemplo: 5.000";
            return guardar(new Movimiento
            {
                Id = Guid.NewGuid().ToString(), ClienteId = cliente.Id, Tipo = tipo, Fecha = dia.ToString("yyyy-MM-dd"),
                Creado = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Monto = monto.Value, Nota = nota.Text?.Trim(),
                Sorteo = conSorteo ? sorteo.SelectedItem as string : null,
                Metodo = conSorteo ? null : metodo.SelectedItem as string
            });
        };
    }

    private static string Titulo(string tipo) => tipo switch
    {
        Cuentas.Jugada => "Anotar jugada", Cuentas.Premio => "Anotar premio", Cuentas.Abono => "Anotar abono", _ => "Pagarle al cliente"
    };

    private void Calcular()
    {
        var total = Cuentas.LeerMonto(_monto.Text) ?? 0;
        var nuevo = _saldo + Cuentas.Signo(_tipo) * total;
        var estado = Cuentas.EstadoDe(nuevo, _cliente.Limite);
        _queda.Foreground = Ui.Color(estado);
        _queda.Text = $"{(total > 0 ? "Quedaría" : "Ahora")}: {Cuentas.SaldoTexto(nuevo)}."
            + (estado == Estado.Pasado ? $" Pasa su límite de {Cuentas.Colones(_cliente.Limite!.Value)}." : "");
    }
}
