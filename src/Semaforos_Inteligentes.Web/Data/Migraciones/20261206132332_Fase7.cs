using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Semaforos_Inteligentes.Web.Data.Migraciones
{
    /// <inheritdoc />
    public partial class Fase7 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MotivoFin",
                table: "EventosFase",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_EventosFase_MotivoFin",
                table: "EventosFase",
                sql: "[MotivoFin] IN ('SinDemanda', 'Maximo', 'Manual', 'Emergencia', 'Coordinacion')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_EventosFase_MotivoFin",
                table: "EventosFase");

            migrationBuilder.DropColumn(
                name: "MotivoFin",
                table: "EventosFase");
        }
    }
}
