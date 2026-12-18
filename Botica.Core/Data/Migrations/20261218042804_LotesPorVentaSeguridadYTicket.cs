using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Botica.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class LotesPorVentaSeguridadYTicket : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Lotes_ProductoId",
                table: "Lotes");

            migrationBuilder.AddColumn<DateTime>(
                name: "BloqueadoHasta",
                table: "Usuarios",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IntentosFallidos",
                table: "Usuarios",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CostoUnitario",
                table: "DetallesVenta",
                type: "TEXT",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "AnchoTicketMm",
                table: "ConfiguracionSistema",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ImpresoraTicket",
                table: "ConfiguracionSistema",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MensajeTicket",
                table: "ConfiguracionSistema",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SerieTicket",
                table: "ConfiguracionSistema",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "NumeroLote",
                table: "AjustesInventario",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DetallesVentaLote",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DetalleVentaId = table.Column<int>(type: "INTEGER", nullable: false),
                    LoteId = table.Column<int>(type: "INTEGER", nullable: false),
                    Cantidad = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DetallesVentaLote", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DetallesVentaLote_DetallesVenta_DetalleVentaId",
                        column: x => x.DetalleVentaId,
                        principalTable: "DetallesVenta",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DetallesVentaLote_Lotes_LoteId",
                        column: x => x.LoteId,
                        principalTable: "Lotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ventas_Serie_Numero",
                table: "Ventas",
                columns: new[] { "Serie", "Numero" },
                unique: true,
                filter: "[Numero] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Lotes_ProductoId_FechaVencimiento",
                table: "Lotes",
                columns: new[] { "ProductoId", "FechaVencimiento" });

            migrationBuilder.CreateIndex(
                name: "IX_DetallesVentaLote_DetalleVentaId",
                table: "DetallesVentaLote",
                column: "DetalleVentaId");

            migrationBuilder.CreateIndex(
                name: "IX_DetallesVentaLote_LoteId",
                table: "DetallesVentaLote",
                column: "LoteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DetallesVentaLote");

            migrationBuilder.DropIndex(
                name: "IX_Ventas_Serie_Numero",
                table: "Ventas");

            migrationBuilder.DropIndex(
                name: "IX_Lotes_ProductoId_FechaVencimiento",
                table: "Lotes");

            migrationBuilder.DropColumn(
                name: "BloqueadoHasta",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "IntentosFallidos",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "CostoUnitario",
                table: "DetallesVenta");

            migrationBuilder.DropColumn(
                name: "AnchoTicketMm",
                table: "ConfiguracionSistema");

            migrationBuilder.DropColumn(
                name: "ImpresoraTicket",
                table: "ConfiguracionSistema");

            migrationBuilder.DropColumn(
                name: "MensajeTicket",
                table: "ConfiguracionSistema");

            migrationBuilder.DropColumn(
                name: "SerieTicket",
                table: "ConfiguracionSistema");

            migrationBuilder.DropColumn(
                name: "NumeroLote",
                table: "AjustesInventario");

            migrationBuilder.CreateIndex(
                name: "IX_Lotes_ProductoId",
                table: "Lotes",
                column: "ProductoId");
        }
    }
}
