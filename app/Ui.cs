using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CuentasTiempos;

/// <summary>Colores y piezas pequeñas que comparten las pantallas.</summary>
internal static class Ui
{
    public static readonly IBrush Fondo = Brush.Parse("#f4f5f2"), Papel = Brushes.White, Tinta = Brush.Parse("#1d2521"),
        Suave = Brush.Parse("#5d6862"), Borde = Brush.Parse("#dde1dc"), Elegido = Brush.Parse("#e3ede7"),
        Verde = Brush.Parse("#17694a"), Rojo = Brush.Parse("#b3261e"), Ambar = Brush.Parse("#8a5300");

    public static IBrush Color(Estado e) => e switch
    {
        Estado.AFavor => Verde, Estado.Debe => Ambar, Estado.Pasado => Rojo, _ => Tinta
    };

    public static string Etiqueta(Estado e) => e switch
    {
        Estado.AFavor => "A favor", Estado.Debe => "Debe", Estado.Pasado => "Pasó su límite", _ => "Al día"
    };

    public static TextBlock Texto(string texto, double tamano = 14, IBrush? color = null, bool negrita = false) => new()
    {
        Text = texto, FontSize = tamano, Foreground = color ?? Tinta, TextWrapping = TextWrapping.Wrap,
        FontWeight = negrita ? FontWeight.SemiBold : FontWeight.Normal
    };

    public static T En<T>(this T control, int columna, int fila = 0) where T : Control
    {
        Grid.SetColumn(control, columna);
        Grid.SetRow(control, fila);
        return control;
    }

    public static T ALaDerecha<T>(this T control) where T : Control
    {
        control.HorizontalAlignment = HorizontalAlignment.Right;
        return control;
    }

    public static Button Boton(string texto, Action accion, bool principal = false)
    {
        var b = new Button { Content = texto, Padding = new Thickness(14, 8) };
        if (principal) b.Classes.Add("accent");
        b.Click += (_, _) => accion();
        return b;
    }

    public static HyperlinkButton Enlace(string texto, Action accion)
    {
        var b = new HyperlinkButton { Content = texto, Padding = new Thickness(4, 2) };
        b.Click += (_, _) => accion();
        return b;
    }

    public static StackPanel Pila(double espacio, params Control?[] hijos)
    {
        var p = new StackPanel { Spacing = espacio };
        p.Children.AddRange(hijos.OfType<Control>());
        return p;
    }

    public static StackPanel Fila(double espacio, params Control?[] hijos)
    {
        var p = Pila(espacio, hijos);
        p.Orientation = Orientation.Horizontal;
        return p;
    }

    public static Grid Columnas(string anchos, params Control[] hijos)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(anchos) };
        g.Children.AddRange(hijos);
        return g;
    }

    public static StackPanel Campo(string nombre, Control control, string? ayuda = null)
    {
        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        Avalonia.Automation.AutomationProperties.SetName(control, nombre);
        return Pila(4, Texto(nombre, 13, negrita: true), control, ayuda is null ? null : Texto(ayuda, 12, Suave));
    }
}
