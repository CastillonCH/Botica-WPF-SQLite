#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Botica.App.Views;
using Botica.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Botica.App.Servicios;

/// <summary>
/// "Botica.exe --datos-demo --capturas C:\carpeta": abre cada pantalla con datos de ejemplo y guarda un PNG.
/// </summary>
public static class Capturas
{
    public static async Task GenerarAsync(string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var sp = App.Servicios;

        var login = sp.GetRequiredService<LoginWindow>();
        login.Show();
        await Esperar();
        Guardar(login, Path.Combine(carpeta, "00_login.png"));
        login.Close();

        var primerUso = sp.GetRequiredService<PrimerUsoWindow>();
        primerUso.Show();
        await Esperar();
        Guardar(primerUso, Path.Combine(carpeta, "00_primer_uso.png"));
        primerUso.Close();

        var (admin, _) = await sp.GetRequiredService<AuthService>().IniciarSesionAsync("admin", DatosDemo.ClaveAdmin);
        var main = ((App)Application.Current).MostrarPrincipal(admin!);
        main.WindowState = WindowState.Normal;
        main.Width = 1366;
        main.Height = 768;
        await Esperar(900);

        var menu = new[]
        {
            main.MenuInicio, main.MenuVentas, main.MenuCaja, main.MenuCompras, main.MenuInventario, main.MenuVencimientos,
            main.MenuReportes, main.MenuProductos, main.MenuCategorias, main.MenuLaboratorios, main.MenuProveedores,
            main.MenuUsuarios, main.MenuRespaldos, main.MenuConfiguracion, main.MenuAuditoria, main.MenuImportacion
        };
        var n = 1;
        foreach (var boton in menu)
        {
            main.Navegar(boton);
            await Esperar(900);
            Guardar(main, Path.Combine(carpeta, $"{n++:00}_{boton.Content}.png"));
        }

        // Venta en curso
        main.Navegar(main.MenuVentas);
        await Esperar(700);
        if (main.Pagina.Content is VentasView ventas)
        {
            var vm = ventas.ViewModel;
            vm.ImprimirTicket = false;
            foreach (var texto in new[] { "amoxi", "paracetamol", "vitamina" })
            {
                vm.TextoBusqueda = texto;
                await vm.BuscarCommand.ExecuteAsync(null);
                vm.AgregarAlCarritoCommand.Execute(null);
            }

            vm.Carrito[1].Cantidad = 10;
            vm.TextoBusqueda = "gripal";
            await vm.BuscarCommand.ExecuteAsync(null);
            vm.MontoRecibido = 20;
            await Esperar(700);
            Guardar(main, Path.Combine(carpeta, "20_venta_en_curso.png"));
        }

        // Ticket
        var ventaService = sp.GetRequiredService<VentaService>();
        var caja = await sp.GetRequiredService<CajaService>().ObtenerCajaAbiertaAsync();
        var ultima = (await ventaService.ObtenerPorCajaAsync(caja!.Id)).First();
        var doc = await sp.GetRequiredService<TicketService>().ConstruirAsync((await ventaService.ObtenerConDetalleAsync(ultima.Id))!);
        var visor = new Window
        {
            Width = 340, Height = 640, Content = new FlowDocumentScrollViewer { Document = doc, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled },
            Background = Brushes.White, Title = "Ticket"
        };
        visor.Show();
        await Esperar(500);
        Guardar(visor, Path.Combine(carpeta, "21_ticket.png"));
        visor.Close();

        // Pantalla pequeña (1100 x 650)
        main.Width = 1100;
        main.Height = 650;
        main.Navegar(main.MenuVentas);
        await Esperar(800);
        Guardar(main, Path.Combine(carpeta, "30_pantalla_pequena_ventas.png"));
        main.Close();
    }

    private static async Task Esperar(int ms = 500)
    {
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Task.Delay(ms);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }

    private static void Guardar(Window ventana, string ruta)
    {
        var contenido = (FrameworkElement)ventana.Content;
        var ancho = (int)Math.Ceiling(contenido.ActualWidth);
        var alto = (int)Math.Ceiling(contenido.ActualHeight);
        var bmp = new RenderTargetBitmap(Math.Max(ancho, 1), Math.Max(alto, 1), 96, 96, PixelFormats.Pbgra32);
        var fondo = new DrawingVisual();
        using (var dc = fondo.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ancho, alto));
        }

        bmp.Render(fondo);
        bmp.Render(contenido);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using var archivo = File.Create(ruta);
        png.Save(archivo);
    }
}
#endif
