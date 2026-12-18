namespace Botica.Core.Entities;

/// <summary>Cantidad que una línea de venta tomó de cada lote (permite devolverla al anular).</summary>
public class DetalleVentaLote
{
    public int Id { get; set; }
    public int DetalleVentaId { get; set; }
    public DetalleVenta DetalleVenta { get; set; } = null!;
    public int LoteId { get; set; }
    public Lote Lote { get; set; } = null!;
    public int Cantidad { get; set; }
}
