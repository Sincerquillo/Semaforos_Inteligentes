using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Semaforos_Inteligentes.Web.Data.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Intersecciones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Codigo = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Intersecciones", x => x.Id);
                    table.CheckConstraint("CK_Intersecciones_Tipo", "[Tipo] IN ('Fisica', 'Virtual')");
                });

            migrationBuilder.CreateTable(
                name: "Usuarios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NombreUsuario = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    HashContrasena = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Perfil = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Habilitado = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuarios", x => x.Id);
                    table.CheckConstraint("CK_Usuarios_NombreUsuario", "LEN(LTRIM([NombreUsuario])) > 0");
                    table.CheckConstraint("CK_Usuarios_Perfil", "[Perfil] IN ('Administrador', 'Operador', 'Visualizador', 'SolicitanteEmergencia')");
                });

            migrationBuilder.CreateTable(
                name: "Accesos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    InterseccionId = table.Column<int>(type: "int", nullable: false),
                    Orientacion = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Accesos", x => x.Id);
                    table.CheckConstraint("CK_Accesos_Orientacion", "[Orientacion] IN ('Norte', 'Sur', 'Este', 'Oeste')");
                    table.ForeignKey(
                        name: "FK_Accesos_Intersecciones_InterseccionId",
                        column: x => x.InterseccionId,
                        principalTable: "Intersecciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CambiosConfiguracion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Categoria = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Elemento = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ValorAnterior = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ValorNuevo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Detalle = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CambiosConfiguracion", x => x.Id);
                    table.CheckConstraint("CK_CambiosConfiguracion_Categoria", "[Categoria] IN ('Parametro', 'Usuario')");
                    table.CheckConstraint("CK_CambiosConfiguracion_Elemento", "LEN(LTRIM([Elemento])) > 0");
                    table.ForeignKey(
                        name: "FK_CambiosConfiguracion_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EventosSesion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventosSesion", x => x.Id);
                    table.CheckConstraint("CK_EventosSesion_Tipo", "[Tipo] IN ('Inicio', 'Cierre')");
                    table.ForeignKey(
                        name: "FK_EventosSesion_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Parametros",
                columns: table => new
                {
                    Clave = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Valor = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Descripcion = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FechaModificacionUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ModificadoPorId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Parametros", x => x.Clave);
                    table.CheckConstraint("CK_Parametros_Valor", "LEN(LTRIM([Valor])) > 0");
                    table.ForeignKey(
                        name: "FK_Parametros_Usuarios_ModificadoPorId",
                        column: x => x.ModificadoPorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AccionesManuales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    AccesoId = table.Column<int>(type: "int", nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EstadoPrevio = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Resultado = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DetalleResultado = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    FechaUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    Origen = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccionesManuales", x => x.Id);
                    table.CheckConstraint("CK_AccionesManuales_Motivo", "LEN(LTRIM([Motivo])) > 0");
                    table.CheckConstraint("CK_AccionesManuales_Origen", "[Origen] IN ('Real', 'Emulado', 'Simulado')");
                    table.CheckConstraint("CK_AccionesManuales_Resultado", "[Resultado] IN ('Aceptada', 'Rechazada', 'SinRespuesta')");
                    table.ForeignKey(
                        name: "FK_AccionesManuales_Accesos_AccesoId",
                        column: x => x.AccesoId,
                        principalTable: "Accesos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccionesManuales_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CambiosSemaforo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AccesoId = table.Column<int>(type: "int", nullable: false),
                    ColorAnterior = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ColorNuevo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    Origen = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CambiosSemaforo", x => x.Id);
                    table.CheckConstraint("CK_CambiosSemaforo_ColorAnterior", "[ColorAnterior] IN ('Rojo', 'Amarillo', 'Verde')");
                    table.CheckConstraint("CK_CambiosSemaforo_ColorDistinto", "[ColorAnterior] <> [ColorNuevo]");
                    table.CheckConstraint("CK_CambiosSemaforo_ColorNuevo", "[ColorNuevo] IN ('Rojo', 'Amarillo', 'Verde')");
                    table.CheckConstraint("CK_CambiosSemaforo_Origen", "[Origen] IN ('Real', 'Emulado', 'Simulado')");
                    table.ForeignKey(
                        name: "FK_CambiosSemaforo_Accesos_AccesoId",
                        column: x => x.AccesoId,
                        principalTable: "Accesos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EventosCoordinacion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tipo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AccesoId = table.Column<int>(type: "int", nullable: true),
                    Motivo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    Origen = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventosCoordinacion", x => x.Id);
                    table.CheckConstraint("CK_EventosCoordinacion_Motivo", "LEN(LTRIM([Motivo])) > 0");
                    table.CheckConstraint("CK_EventosCoordinacion_Origen", "[Origen] IN ('Real', 'Emulado', 'Simulado')");
                    table.CheckConstraint("CK_EventosCoordinacion_Tipo", "[Tipo] IN ('CorredorActivado', 'CorredorDesactivado', 'RetencionIniciada', 'RetencionFinalizada')");
                    table.ForeignKey(
                        name: "FK_EventosCoordinacion_Accesos_AccesoId",
                        column: x => x.AccesoId,
                        principalTable: "Accesos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EventosFase",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InterseccionId = table.Column<int>(type: "int", nullable: false),
                    Fase = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AccesoActivoId = table.Column<int>(type: "int", nullable: true),
                    Turno = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    Origen = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventosFase", x => x.Id);
                    table.CheckConstraint("CK_EventosFase_Fase", "[Fase] IN ('Reposo', 'Verde', 'Amarillo', 'Despeje')");
                    table.CheckConstraint("CK_EventosFase_Origen", "[Origen] IN ('Real', 'Emulado', 'Simulado')");
                    table.CheckConstraint("CK_EventosFase_Turno", "[Turno] IN ('Normal', 'Manual', 'Emergencia')");
                    table.ForeignKey(
                        name: "FK_EventosFase_Accesos_AccesoActivoId",
                        column: x => x.AccesoActivoId,
                        principalTable: "Accesos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EventosFase_Intersecciones_InterseccionId",
                        column: x => x.InterseccionId,
                        principalTable: "Intersecciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Sensores",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    AccesoId = table.Column<int>(type: "int", nullable: false),
                    Posicion = table.Column<byte>(type: "tinyint", nullable: false),
                    DistanciaCm = table.Column<decimal>(type: "decimal(4,1)", precision: 4, scale: 1, nullable: false),
                    Ubicacion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sensores", x => x.Id);
                    table.CheckConstraint("CK_Sensores_DistanciaCm", "[DistanciaCm] > 0");
                    table.CheckConstraint("CK_Sensores_Posicion", "[Posicion] BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_Sensores_Accesos_AccesoId",
                        column: x => x.AccesoId,
                        principalTable: "Accesos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SolicitudesEmergencia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SolicitanteId = table.Column<int>(type: "int", nullable: false),
                    TipoVehiculo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Descripcion = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    AccesoId = table.Column<int>(type: "int", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FechaRecepcionUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    FechaVerdeUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    FechaCierreUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    AccionEjecutada = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CerradaPorId = table.Column<int>(type: "int", nullable: true),
                    Origen = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SolicitudesEmergencia", x => x.Id);
                    table.CheckConstraint("CK_SolicitudesEmergencia_Descripcion", "LEN(LTRIM([Descripcion])) > 0");
                    table.CheckConstraint("CK_SolicitudesEmergencia_Estado", "[Estado] IN ('Pendiente', 'Atendida', 'Rechazada', 'Cancelada')");
                    table.CheckConstraint("CK_SolicitudesEmergencia_FechaCierre", "[FechaCierreUtc] IS NULL OR [FechaCierreUtc] >= [FechaRecepcionUtc]");
                    table.CheckConstraint("CK_SolicitudesEmergencia_FechaVerde", "[FechaVerdeUtc] IS NULL OR [FechaVerdeUtc] >= [FechaRecepcionUtc]");
                    table.CheckConstraint("CK_SolicitudesEmergencia_Origen", "[Origen] IN ('Real', 'Emulado', 'Simulado')");
                    table.CheckConstraint("CK_SolicitudesEmergencia_TipoVehiculo", "[TipoVehiculo] IN ('Ambulancia', 'Bomberos', 'Policia')");
                    table.ForeignKey(
                        name: "FK_SolicitudesEmergencia_Accesos_AccesoId",
                        column: x => x.AccesoId,
                        principalTable: "Accesos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SolicitudesEmergencia_Usuarios_CerradaPorId",
                        column: x => x.CerradaPorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SolicitudesEmergencia_Usuarios_SolicitanteId",
                        column: x => x.SolicitanteId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EventosSensor",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SensorId = table.Column<int>(type: "int", nullable: false),
                    Detecta = table.Column<bool>(type: "bit", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    Origen = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventosSensor", x => x.Id);
                    table.CheckConstraint("CK_EventosSensor_Origen", "[Origen] IN ('Real', 'Emulado', 'Simulado')");
                    table.ForeignKey(
                        name: "FK_EventosSensor_Sensores_SensorId",
                        column: x => x.SensorId,
                        principalTable: "Sensores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Intersecciones",
                columns: new[] { "Id", "Codigo", "Nombre", "Tipo" },
                values: new object[,]
                {
                    { 1, "A", "Intersección A (maqueta)", "Fisica" },
                    { 2, "B", "Intersección B (virtual)", "Virtual" }
                });

            migrationBuilder.InsertData(
                table: "Parametros",
                columns: new[] { "Clave", "Descripcion", "FechaModificacionUtc", "ModificadoPorId", "Valor" },
                values: new object[,]
                {
                    { "AMA", "Amarillo, en milisegundos (nunca menos de 2000)", null, null, "3000" },
                    { "DES", "Despeje con todo en rojo, en milisegundos", null, null, "1000" },
                    { "DESEMPATE", "Orden de desempate de los accesos", null, null, "NSEO" },
                    { "EMG", "Duración del verde de emergencia, en milisegundos", null, null, "10000" },
                    { "EXT", "Fin del verde tras este tiempo sin detección, en milisegundos", null, null, "2000" },
                    { "MAN", "Duración del turno manual, en milisegundos", null, null, "8000" },
                    { "VMAX", "Verde máximo, en milisegundos", null, null, "20000" },
                    { "VMIN", "Verde mínimo, en milisegundos", null, null, "6000" }
                });

            migrationBuilder.InsertData(
                table: "Accesos",
                columns: new[] { "Id", "InterseccionId", "Orientacion" },
                values: new object[,]
                {
                    { 1, 1, "Norte" },
                    { 2, 1, "Sur" },
                    { 3, 1, "Este" },
                    { 4, 1, "Oeste" },
                    { 5, 2, "Norte" },
                    { 6, 2, "Sur" },
                    { 7, 2, "Este" },
                    { 8, 2, "Oeste" }
                });

            migrationBuilder.InsertData(
                table: "Sensores",
                columns: new[] { "Id", "AccesoId", "DistanciaCm", "Posicion", "Ubicacion" },
                values: new object[,]
                {
                    { 1, 1, 3m, (byte)1, "Junto a la línea de pare" },
                    { 2, 1, 9m, (byte)2, "Zona intermedia" },
                    { 3, 1, 15m, (byte)3, "Zona lejana" },
                    { 4, 2, 3m, (byte)1, "Junto a la línea de pare" },
                    { 5, 2, 9m, (byte)2, "Zona intermedia" },
                    { 6, 2, 15m, (byte)3, "Zona lejana" },
                    { 7, 3, 3m, (byte)1, "Junto a la línea de pare" },
                    { 8, 3, 9m, (byte)2, "Zona intermedia" },
                    { 9, 3, 15m, (byte)3, "Zona lejana" },
                    { 10, 4, 3m, (byte)1, "Junto a la línea de pare" },
                    { 11, 4, 9m, (byte)2, "Zona intermedia" },
                    { 12, 4, 15m, (byte)3, "Zona lejana" },
                    { 13, 5, 3m, (byte)1, "Junto a la línea de pare" },
                    { 14, 5, 9m, (byte)2, "Zona intermedia" },
                    { 15, 5, 15m, (byte)3, "Zona lejana" },
                    { 16, 6, 3m, (byte)1, "Junto a la línea de pare" },
                    { 17, 6, 9m, (byte)2, "Zona intermedia" },
                    { 18, 6, 15m, (byte)3, "Zona lejana" },
                    { 19, 7, 3m, (byte)1, "Junto a la línea de pare" },
                    { 20, 7, 9m, (byte)2, "Zona intermedia" },
                    { 21, 7, 15m, (byte)3, "Zona lejana" },
                    { 22, 8, 3m, (byte)1, "Junto a la línea de pare" },
                    { 23, 8, 9m, (byte)2, "Zona intermedia" },
                    { 24, 8, 15m, (byte)3, "Zona lejana" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Accesos_InterseccionId_Orientacion",
                table: "Accesos",
                columns: new[] { "InterseccionId", "Orientacion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccionesManuales_AccesoId",
                table: "AccionesManuales",
                column: "AccesoId");

            migrationBuilder.CreateIndex(
                name: "IX_AccionesManuales_FechaUtc",
                table: "AccionesManuales",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AccionesManuales_UsuarioId",
                table: "AccionesManuales",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_CambiosConfiguracion_FechaUtc",
                table: "CambiosConfiguracion",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_CambiosConfiguracion_UsuarioId",
                table: "CambiosConfiguracion",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_CambiosSemaforo_AccesoId",
                table: "CambiosSemaforo",
                column: "AccesoId");

            migrationBuilder.CreateIndex(
                name: "IX_CambiosSemaforo_FechaUtc",
                table: "CambiosSemaforo",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_EventosCoordinacion_AccesoId",
                table: "EventosCoordinacion",
                column: "AccesoId");

            migrationBuilder.CreateIndex(
                name: "IX_EventosCoordinacion_FechaUtc",
                table: "EventosCoordinacion",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_EventosFase_AccesoActivoId",
                table: "EventosFase",
                column: "AccesoActivoId");

            migrationBuilder.CreateIndex(
                name: "IX_EventosFase_FechaUtc",
                table: "EventosFase",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_EventosFase_InterseccionId",
                table: "EventosFase",
                column: "InterseccionId");

            migrationBuilder.CreateIndex(
                name: "IX_EventosSensor_FechaUtc",
                table: "EventosSensor",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_EventosSensor_SensorId",
                table: "EventosSensor",
                column: "SensorId");

            migrationBuilder.CreateIndex(
                name: "IX_EventosSesion_FechaUtc",
                table: "EventosSesion",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_EventosSesion_UsuarioId",
                table: "EventosSesion",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Intersecciones_Codigo",
                table: "Intersecciones",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Parametros_ModificadoPorId",
                table: "Parametros",
                column: "ModificadoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_Sensores_AccesoId_Posicion",
                table: "Sensores",
                columns: new[] { "AccesoId", "Posicion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesEmergencia_AccesoId",
                table: "SolicitudesEmergencia",
                column: "AccesoId");

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesEmergencia_CerradaPorId",
                table: "SolicitudesEmergencia",
                column: "CerradaPorId");

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesEmergencia_FechaRecepcionUtc",
                table: "SolicitudesEmergencia",
                column: "FechaRecepcionUtc");

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesEmergencia_SolicitanteId",
                table: "SolicitudesEmergencia",
                column: "SolicitanteId");

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_NombreUsuario",
                table: "Usuarios",
                column: "NombreUsuario",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccionesManuales");

            migrationBuilder.DropTable(
                name: "CambiosConfiguracion");

            migrationBuilder.DropTable(
                name: "CambiosSemaforo");

            migrationBuilder.DropTable(
                name: "EventosCoordinacion");

            migrationBuilder.DropTable(
                name: "EventosFase");

            migrationBuilder.DropTable(
                name: "EventosSensor");

            migrationBuilder.DropTable(
                name: "EventosSesion");

            migrationBuilder.DropTable(
                name: "Parametros");

            migrationBuilder.DropTable(
                name: "SolicitudesEmergencia");

            migrationBuilder.DropTable(
                name: "Sensores");

            migrationBuilder.DropTable(
                name: "Usuarios");

            migrationBuilder.DropTable(
                name: "Accesos");

            migrationBuilder.DropTable(
                name: "Intersecciones");
        }
    }
}
