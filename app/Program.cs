using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace CuentasTiempos;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-CR");
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }
}

public sealed class App : Application
{
    public override void Initialize()
    {
        Name = "Cuentas Tiempos";
        RequestedThemeVariant = ThemeVariant.Light;
        var tema = new FluentTheme();
        tema.Palettes[ThemeVariant.Light] = new ColorPaletteResources { Accent = Color.Parse("#17694a") };
        Styles.Add(tema);
        Styles.Add(new Style(x => x.OfType<TextBox>())
        {
            Setters = { new Setter(TextBox.VerticalContentAlignmentProperty, VerticalAlignment.Center) }
        });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime escritorio)
            escritorio.MainWindow = new VentanaPrincipal(new Almacen(Almacen.CarpetaPorDefecto()));
        base.OnFrameworkInitializationCompleted();
    }
}
