using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Services;

namespace Botica.App.Servicios;

/// <summary>Ticket de venta para impresora térmica de 80 o 58 mm.</summary>
public class TicketService
{
    private readonly ConfiguracionService _configuracion;
    private double _ancho = 280;
    private double _escala = 1;

    public TicketService(ConfiguracionService configuracion)
    {
        _configuracion = configuracion;
    }

    public async Task<FlowDocument> ConstruirAsync(Venta v)
    {
        var c = await _configuracion.ObtenerAsync();
        // Área imprimible: ~72 mm en papel de 80 mm y ~48 mm en papel de 58 mm.
        _ancho = c.AnchoTicketMm == 58 ? 185 : 280;
        _escala = c.AnchoTicketMm == 58 ? 0.85 : 1;

        var doc = new FlowDocument
        {
            PageWidth = _ancho + 16,
            ColumnWidth = _ancho + 16,
            PagePadding = new Thickness(8),
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11 * _escala,
            Background = Brushes.White,
            Foreground = Brushes.Black
        };

        Parrafo(doc, c.NombreEmpresa, 14, true, TextAlignment.Center);
        if (!string.IsNullOrWhiteSpace(c.Ruc)) Parrafo(doc, $"RUC {c.Ruc}", 11, true, TextAlignment.Center);
        if (!string.IsNullOrWhiteSpace(c.Direccion)) Parrafo(doc, c.Direccion, 10, false, TextAlignment.Center);
        if (!string.IsNullOrWhiteSpace(c.Telefono)) Parrafo(doc, $"Telf: {c.Telefono}", 10, false, TextAlignment.Center);
        Linea(doc);

        Parrafo(doc, "TICKET DE VENTA", 12, true, TextAlignment.Center);
        Parrafo(doc, v.Numero is null ? $"N° {v.Id}" : $"{v.Serie}-{v.Numero:D6}", 12, true, TextAlignment.Center);
        Linea(doc);
        Parrafo(doc, $"Fecha: {v.FechaHora:dd/MM/yyyy HH:mm}", 10);
        if (v.Usuario is not null) Parrafo(doc, $"Atendido por: {v.Usuario.NombreCompleto}", 10);
        Linea(doc);

        var tabla = new Table { CellSpacing = 0 };
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.14) });
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.57) });
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.29) });
        var grupo = new TableRowGroup();
        grupo.Rows.Add(Fila(true, "CANT", "DESCRIPCIÓN", "IMPORTE"));
        foreach (var d in v.Detalles)
        {
            grupo.Rows.Add(Fila(false, d.Cantidad.ToString(), d.Producto?.Nombre ?? $"Producto {d.ProductoId}", d.Subtotal.ToString("N2")));
            var pu = d.Descuento > 0 ? $"  P.U. {d.PrecioUnitario:N2}  Dscto {d.Descuento:N2}" : $"  P.U. {d.PrecioUnitario:N2}";
            grupo.Rows.Add(Fila(false, "", pu, ""));
        }

        tabla.RowGroups.Add(grupo);
        doc.Blocks.Add(tabla);
        Linea(doc);

        Total(doc, "OP. GRAVADA", v.Subtotal);
        Total(doc, $"IGV ({c.TasaIgv:P0})", v.Igv);
        Total(doc, $"TOTAL {c.Moneda}", v.Total, true);
        Linea(doc);
        Total(doc, NombreMetodo(v.MetodoPago).ToUpperInvariant(), v.MontoRecibido ?? v.Total);
        if (v.Vuelto > 0) Total(doc, "VUELTO", v.Vuelto.Value);

        if (v.Estado == EstadoVenta.Anulada) Parrafo(doc, "*** ANULADO ***", 14, true, TextAlignment.Center);
        Linea(doc);
        Parrafo(doc, "Documento interno, no válido como comprobante de pago.", 8, false, TextAlignment.Center);
        if (!string.IsNullOrWhiteSpace(c.MensajeTicket)) Parrafo(doc, c.MensajeTicket, 10, true, TextAlignment.Center);
        return doc;
    }

    /// <summary>Imprime en la impresora configurada; si no hay una, pregunta.</summary>
    public async Task<bool> ImprimirAsync(FlowDocument doc)
    {
        var c = await _configuracion.ObtenerAsync();
        var dialogo = new PrintDialog();
        var asignada = false;
        if (!string.IsNullOrWhiteSpace(c.ImpresoraTicket))
        {
            try
            {
                dialogo.PrintQueue = new PrintQueue(new LocalPrintServer(), c.ImpresoraTicket);
                asignada = true;
            }
            catch (PrintQueueException)
            {
                asignada = false;
            }
        }

        if (!asignada && dialogo.ShowDialog() != true)
        {
            return false;
        }

        doc.PageHeight = double.NaN;
        dialogo.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, "Ticket de venta");
        return true;
    }

    public static List<string> Impresoras()
    {
        try
        {
            return new LocalPrintServer().GetPrintQueues().Select(q => q.Name).OrderBy(n => n).ToList();
        }
        catch (PrintSystemException)
        {
            return [];
        }
    }

    public static string NombreMetodo(MetodoPago metodo) => metodo switch
    {
        MetodoPago.Efectivo => "Efectivo",
        MetodoPago.Yape => "Yape",
        MetodoPago.Plin => "Plin",
        MetodoPago.Tarjeta => "Tarjeta",
        MetodoPago.Transferencia => "Transferencia",
        _ => metodo.ToString()
    };

    private void Parrafo(FlowDocument d, string texto, double tam = 11, bool negrita = false, TextAlignment alin = TextAlignment.Left) =>
        d.Blocks.Add(new Paragraph(new Run(texto))
        {
            FontSize = tam * _escala,
            FontWeight = negrita ? FontWeights.Bold : FontWeights.Normal,
            TextAlignment = alin,
            Margin = new Thickness(0, 1, 0, 1)
        });

    private void Linea(FlowDocument d) =>
        d.Blocks.Add(new Paragraph(new Run(new string('-', _ancho < 200 ? 30 : 40)))
        {
            Margin = new Thickness(0),
            FontSize = 10,
            TextAlignment = TextAlignment.Center
        });

    private void Total(FlowDocument d, string etiqueta, decimal monto, bool grande = false)
    {
        var tabla = new Table { CellSpacing = 0, Margin = new Thickness(0) };
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.64) });
        tabla.Columns.Add(new TableColumn { Width = new GridLength(_ancho * 0.36) });
        var grupo = new TableRowGroup();
        var fila = new TableRow();
        var peso = grande ? FontWeights.Bold : FontWeights.Normal;
        var tam = (grande ? 13 : 11) * _escala;
        fila.Cells.Add(new TableCell(new Paragraph(new Run(etiqueta)) { TextAlignment = TextAlignment.Right, FontWeight = peso, FontSize = tam }));
        fila.Cells.Add(new TableCell(new Paragraph(new Run(monto.ToString("N2"))) { TextAlignment = TextAlignment.Right, FontWeight = peso, FontSize = tam }));
        grupo.Rows.Add(fila);
        tabla.RowGroups.Add(grupo);
        d.Blocks.Add(tabla);
    }

    private static TableRow Fila(bool cabecera, string a, string b, string c)
    {
        var fila = new TableRow();
        var peso = cabecera ? FontWeights.Bold : FontWeights.Normal;
        fila.Cells.Add(new TableCell(new Paragraph(new Run(a)) { FontWeight = peso, Margin = new Thickness(0) }));
        fila.Cells.Add(new TableCell(new Paragraph(new Run(b)) { FontWeight = peso, Margin = new Thickness(0) }));
        fila.Cells.Add(new TableCell(new Paragraph(new Run(c)) { FontWeight = peso, TextAlignment = TextAlignment.Right, Margin = new Thickness(0) }));
        return fila;
    }
}
