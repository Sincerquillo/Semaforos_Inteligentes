using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Semaforos_Inteligentes.Web.Data.Migraciones
{
    /// <inheritdoc />
    public partial class Fase6 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_EventosFase_Turno",
                table: "EventosFase");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CambiosConfiguracion_Categoria",
                table: "CambiosConfiguracion");

            migrationBuilder.InsertData(
                table: "Parametros",
                columns: new[] { "Clave", "Descripcion", "FechaModificacionUtc", "ModificadoPorId", "Valor" },
                values: new object[,]
                {
                    { "CORACT", "Corredor: tiempo con los 6 sensores de un sentido llenos para activarlo, en milisegundos", null, null, "4000" },
                    { "CORMAX", "Corredor: duración máxima si esperan vehículos en Norte o Sur, en milisegundos (PC-02)", null, null, "35000" },
                    { "RETMAX", "Retención máxima de un acceso por vía receptora llena, en milisegundos (PC-05)", null, null, "20000" },
                    { "SATUR", "Tiempo con los 3 sensores activos para considerar llena una vía, en milisegundos (PC-05)", null, null, "3000" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_EventosFase_Turno",
                table: "EventosFase",
                sql: "[Turno] IN ('Normal', 'Manual', 'Emergencia', 'Corredor')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CambiosConfiguracion_Categoria",
                table: "CambiosConfiguracion",
                sql: "[Categoria] IN ('Parametro', 'Usuario', 'Simulacion')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_EventosFase_Turno",
                table: "EventosFase");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CambiosConfiguracion_Categoria",
                table: "CambiosConfiguracion");

            migrationBuilder.DeleteData(
                table: "Parametros",
                keyColumn: "Clave",
                keyValue: "CORACT");

            migrationBuilder.DeleteData(
                table: "Parametros",
                keyColumn: "Clave",
                keyValue: "CORMAX");

            migrationBuilder.DeleteData(
                table: "Parametros",
                keyColumn: "Clave",
                keyValue: "RETMAX");

            migrationBuilder.DeleteData(
                table: "Parametros",
                keyColumn: "Clave",
                keyValue: "SATUR");

            migrationBuilder.AddCheckConstraint(
                name: "CK_EventosFase_Turno",
                table: "EventosFase",
                sql: "[Turno] IN ('Normal', 'Manual', 'Emergencia')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CambiosConfiguracion_Categoria",
                table: "CambiosConfiguracion",
                sql: "[Categoria] IN ('Parametro', 'Usuario')");
        }
    }
}
