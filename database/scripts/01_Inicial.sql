-- =====================================================================
-- Semáforos Inteligentes (S.I.N.C.E.R.)
-- Script 01: migración "Inicial" de Entity Framework Core.
--
-- Ejecútenlo en la base de datos del proyecto (por ejemplo,
-- SemaforosInteligentes), NUNCA en "master". Instrucciones: database/README.md
-- Es idempotente: si ya se ejecutó, no vuelve a hacer cambios.
-- Lo genera database/generar-scripts.ps1: no lo editen a mano.
-- =====================================================================

-- Protección: si están en una base de sistema (master, tempdb, model o msdb),
-- el script se detiene sin cambiar nada.
DECLARE @base sysname = DB_NAME();
IF DB_ID() <= 4
BEGIN
    RAISERROR(N'Están en la base de sistema "%s". Elijan la base del proyecto y vuelvan a ejecutar el script.', 16, 1, @base);
    SET NOEXEC ON;
END
GO

-- ===== Inicio del script generado por Entity Framework Core =====
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [Intersecciones] (
        [Id] int NOT NULL,
        [Codigo] nvarchar(1) NOT NULL,
        [Nombre] nvarchar(100) NOT NULL,
        [Tipo] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_Intersecciones] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Intersecciones_Tipo] CHECK ([Tipo] IN ('Fisica', 'Virtual'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [Usuarios] (
        [Id] int NOT NULL IDENTITY,
        [NombreUsuario] nvarchar(50) NOT NULL,
        [HashContrasena] nvarchar(200) NOT NULL,
        [Perfil] nvarchar(30) NOT NULL,
        [Habilitado] bit NOT NULL,
        CONSTRAINT [PK_Usuarios] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Usuarios_NombreUsuario] CHECK (LEN(LTRIM([NombreUsuario])) > 0),
        CONSTRAINT [CK_Usuarios_Perfil] CHECK ([Perfil] IN ('Administrador', 'Operador', 'Visualizador', 'SolicitanteEmergencia'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [Accesos] (
        [Id] int NOT NULL,
        [InterseccionId] int NOT NULL,
        [Orientacion] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_Accesos] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Accesos_Orientacion] CHECK ([Orientacion] IN ('Norte', 'Sur', 'Este', 'Oeste')),
        CONSTRAINT [FK_Accesos_Intersecciones_InterseccionId] FOREIGN KEY ([InterseccionId]) REFERENCES [Intersecciones] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [CambiosConfiguracion] (
        [Id] bigint NOT NULL IDENTITY,
        [Categoria] nvarchar(30) NOT NULL,
        [Elemento] nvarchar(100) NOT NULL,
        [ValorAnterior] nvarchar(200) NULL,
        [ValorNuevo] nvarchar(200) NULL,
        [Detalle] nvarchar(300) NULL,
        [UsuarioId] int NOT NULL,
        [FechaUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_CambiosConfiguracion] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CambiosConfiguracion_Categoria] CHECK ([Categoria] IN ('Parametro', 'Usuario')),
        CONSTRAINT [CK_CambiosConfiguracion_Elemento] CHECK (LEN(LTRIM([Elemento])) > 0),
        CONSTRAINT [FK_CambiosConfiguracion_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [EventosSesion] (
        [Id] bigint NOT NULL IDENTITY,
        [UsuarioId] int NOT NULL,
        [Tipo] nvarchar(30) NOT NULL,
        [FechaUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_EventosSesion] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_EventosSesion_Tipo] CHECK ([Tipo] IN ('Inicio', 'Cierre')),
        CONSTRAINT [FK_EventosSesion_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [Parametros] (
        [Clave] nvarchar(20) NOT NULL,
        [Valor] nvarchar(50) NOT NULL,
        [Descripcion] nvarchar(200) NOT NULL,
        [FechaModificacionUtc] datetime2(3) NULL,
        [ModificadoPorId] int NULL,
        CONSTRAINT [PK_Parametros] PRIMARY KEY ([Clave]),
        CONSTRAINT [CK_Parametros_Valor] CHECK (LEN(LTRIM([Valor])) > 0),
        CONSTRAINT [FK_Parametros_Usuarios_ModificadoPorId] FOREIGN KEY ([ModificadoPorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [AccionesManuales] (
        [Id] int NOT NULL IDENTITY,
        [UsuarioId] int NOT NULL,
        [AccesoId] int NOT NULL,
        [Motivo] nvarchar(200) NOT NULL,
        [EstadoPrevio] nvarchar(500) NOT NULL,
        [Resultado] nvarchar(30) NOT NULL,
        [DetalleResultado] nvarchar(200) NULL,
        [FechaUtc] datetime2(3) NOT NULL,
        [Origen] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_AccionesManuales] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AccionesManuales_Motivo] CHECK (LEN(LTRIM([Motivo])) > 0),
        CONSTRAINT [CK_AccionesManuales_Origen] CHECK ([Origen] IN ('Real', 'Emulado', 'Simulado')),
        CONSTRAINT [CK_AccionesManuales_Resultado] CHECK ([Resultado] IN ('Aceptada', 'Rechazada', 'SinRespuesta')),
        CONSTRAINT [FK_AccionesManuales_Accesos_AccesoId] FOREIGN KEY ([AccesoId]) REFERENCES [Accesos] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AccionesManuales_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [CambiosSemaforo] (
        [Id] bigint NOT NULL IDENTITY,
        [AccesoId] int NOT NULL,
        [ColorAnterior] nvarchar(30) NOT NULL,
        [ColorNuevo] nvarchar(30) NOT NULL,
        [FechaUtc] datetime2(3) NOT NULL,
        [Origen] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_CambiosSemaforo] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CambiosSemaforo_ColorAnterior] CHECK ([ColorAnterior] IN ('Rojo', 'Amarillo', 'Verde')),
        CONSTRAINT [CK_CambiosSemaforo_ColorDistinto] CHECK ([ColorAnterior] <> [ColorNuevo]),
        CONSTRAINT [CK_CambiosSemaforo_ColorNuevo] CHECK ([ColorNuevo] IN ('Rojo', 'Amarillo', 'Verde')),
        CONSTRAINT [CK_CambiosSemaforo_Origen] CHECK ([Origen] IN ('Real', 'Emulado', 'Simulado')),
        CONSTRAINT [FK_CambiosSemaforo_Accesos_AccesoId] FOREIGN KEY ([AccesoId]) REFERENCES [Accesos] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [EventosCoordinacion] (
        [Id] bigint NOT NULL IDENTITY,
        [Tipo] nvarchar(30) NOT NULL,
        [AccesoId] int NULL,
        [Motivo] nvarchar(300) NOT NULL,
        [FechaUtc] datetime2(3) NOT NULL,
        [Origen] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_EventosCoordinacion] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_EventosCoordinacion_Motivo] CHECK (LEN(LTRIM([Motivo])) > 0),
        CONSTRAINT [CK_EventosCoordinacion_Origen] CHECK ([Origen] IN ('Real', 'Emulado', 'Simulado')),
        CONSTRAINT [CK_EventosCoordinacion_Tipo] CHECK ([Tipo] IN ('CorredorActivado', 'CorredorDesactivado', 'RetencionIniciada', 'RetencionFinalizada')),
        CONSTRAINT [FK_EventosCoordinacion_Accesos_AccesoId] FOREIGN KEY ([AccesoId]) REFERENCES [Accesos] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [EventosFase] (
        [Id] bigint NOT NULL IDENTITY,
        [InterseccionId] int NOT NULL,
        [Fase] nvarchar(30) NOT NULL,
        [AccesoActivoId] int NULL,
        [Turno] nvarchar(30) NOT NULL,
        [FechaUtc] datetime2(3) NOT NULL,
        [Origen] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_EventosFase] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_EventosFase_Fase] CHECK ([Fase] IN ('Reposo', 'Verde', 'Amarillo', 'Despeje')),
        CONSTRAINT [CK_EventosFase_Origen] CHECK ([Origen] IN ('Real', 'Emulado', 'Simulado')),
        CONSTRAINT [CK_EventosFase_Turno] CHECK ([Turno] IN ('Normal', 'Manual', 'Emergencia')),
        CONSTRAINT [FK_EventosFase_Accesos_AccesoActivoId] FOREIGN KEY ([AccesoActivoId]) REFERENCES [Accesos] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EventosFase_Intersecciones_InterseccionId] FOREIGN KEY ([InterseccionId]) REFERENCES [Intersecciones] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [Sensores] (
        [Id] int NOT NULL,
        [AccesoId] int NOT NULL,
        [Posicion] tinyint NOT NULL,
        [DistanciaCm] decimal(4,1) NOT NULL,
        [Ubicacion] nvarchar(50) NOT NULL,
        CONSTRAINT [PK_Sensores] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Sensores_DistanciaCm] CHECK ([DistanciaCm] > 0),
        CONSTRAINT [CK_Sensores_Posicion] CHECK ([Posicion] BETWEEN 1 AND 3),
        CONSTRAINT [FK_Sensores_Accesos_AccesoId] FOREIGN KEY ([AccesoId]) REFERENCES [Accesos] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [SolicitudesEmergencia] (
        [Id] int NOT NULL IDENTITY,
        [SolicitanteId] int NOT NULL,
        [TipoVehiculo] nvarchar(30) NOT NULL,
        [Descripcion] nvarchar(300) NOT NULL,
        [AccesoId] int NOT NULL,
        [Estado] nvarchar(30) NOT NULL,
        [FechaRecepcionUtc] datetime2(3) NOT NULL,
        [FechaVerdeUtc] datetime2(3) NULL,
        [FechaCierreUtc] datetime2(3) NULL,
        [AccionEjecutada] nvarchar(200) NULL,
        [CerradaPorId] int NULL,
        [Origen] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_SolicitudesEmergencia] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SolicitudesEmergencia_Descripcion] CHECK (LEN(LTRIM([Descripcion])) > 0),
        CONSTRAINT [CK_SolicitudesEmergencia_Estado] CHECK ([Estado] IN ('Pendiente', 'Atendida', 'Rechazada', 'Cancelada')),
        CONSTRAINT [CK_SolicitudesEmergencia_FechaCierre] CHECK ([FechaCierreUtc] IS NULL OR [FechaCierreUtc] >= [FechaRecepcionUtc]),
        CONSTRAINT [CK_SolicitudesEmergencia_FechaVerde] CHECK ([FechaVerdeUtc] IS NULL OR [FechaVerdeUtc] >= [FechaRecepcionUtc]),
        CONSTRAINT [CK_SolicitudesEmergencia_Origen] CHECK ([Origen] IN ('Real', 'Emulado', 'Simulado')),
        CONSTRAINT [CK_SolicitudesEmergencia_TipoVehiculo] CHECK ([TipoVehiculo] IN ('Ambulancia', 'Bomberos', 'Policia')),
        CONSTRAINT [FK_SolicitudesEmergencia_Accesos_AccesoId] FOREIGN KEY ([AccesoId]) REFERENCES [Accesos] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SolicitudesEmergencia_Usuarios_CerradaPorId] FOREIGN KEY ([CerradaPorId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SolicitudesEmergencia_Usuarios_SolicitanteId] FOREIGN KEY ([SolicitanteId]) REFERENCES [Usuarios] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE TABLE [EventosSensor] (
        [Id] bigint NOT NULL IDENTITY,
        [SensorId] int NOT NULL,
        [Detecta] bit NOT NULL,
        [FechaUtc] datetime2(3) NOT NULL,
        [Origen] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_EventosSensor] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_EventosSensor_Origen] CHECK ([Origen] IN ('Real', 'Emulado', 'Simulado')),
        CONSTRAINT [FK_EventosSensor_Sensores_SensorId] FOREIGN KEY ([SensorId]) REFERENCES [Sensores] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Codigo', N'Nombre', N'Tipo') AND [object_id] = OBJECT_ID(N'[Intersecciones]'))
        SET IDENTITY_INSERT [Intersecciones] ON;
    EXEC(N'INSERT INTO [Intersecciones] ([Id], [Codigo], [Nombre], [Tipo])
    VALUES (1, N''A'', N''Intersección A (maqueta)'', N''Fisica''),
    (2, N''B'', N''Intersección B (virtual)'', N''Virtual'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Codigo', N'Nombre', N'Tipo') AND [object_id] = OBJECT_ID(N'[Intersecciones]'))
        SET IDENTITY_INSERT [Intersecciones] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Clave', N'Descripcion', N'FechaModificacionUtc', N'ModificadoPorId', N'Valor') AND [object_id] = OBJECT_ID(N'[Parametros]'))
        SET IDENTITY_INSERT [Parametros] ON;
    EXEC(N'INSERT INTO [Parametros] ([Clave], [Descripcion], [FechaModificacionUtc], [ModificadoPorId], [Valor])
    VALUES (N''AMA'', N''Amarillo, en milisegundos (nunca menos de 2000)'', NULL, NULL, N''3000''),
    (N''DES'', N''Despeje con todo en rojo, en milisegundos'', NULL, NULL, N''1000''),
    (N''DESEMPATE'', N''Orden de desempate de los accesos'', NULL, NULL, N''NSEO''),
    (N''EMG'', N''Duración del verde de emergencia, en milisegundos'', NULL, NULL, N''10000''),
    (N''EXT'', N''Fin del verde tras este tiempo sin detección, en milisegundos'', NULL, NULL, N''2000''),
    (N''MAN'', N''Duración del turno manual, en milisegundos'', NULL, NULL, N''8000''),
    (N''VMAX'', N''Verde máximo, en milisegundos'', NULL, NULL, N''20000''),
    (N''VMIN'', N''Verde mínimo, en milisegundos'', NULL, NULL, N''6000'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Clave', N'Descripcion', N'FechaModificacionUtc', N'ModificadoPorId', N'Valor') AND [object_id] = OBJECT_ID(N'[Parametros]'))
        SET IDENTITY_INSERT [Parametros] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'InterseccionId', N'Orientacion') AND [object_id] = OBJECT_ID(N'[Accesos]'))
        SET IDENTITY_INSERT [Accesos] ON;
    EXEC(N'INSERT INTO [Accesos] ([Id], [InterseccionId], [Orientacion])
    VALUES (1, 1, N''Norte''),
    (2, 1, N''Sur''),
    (3, 1, N''Este''),
    (4, 1, N''Oeste''),
    (5, 2, N''Norte''),
    (6, 2, N''Sur''),
    (7, 2, N''Este''),
    (8, 2, N''Oeste'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'InterseccionId', N'Orientacion') AND [object_id] = OBJECT_ID(N'[Accesos]'))
        SET IDENTITY_INSERT [Accesos] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AccesoId', N'DistanciaCm', N'Posicion', N'Ubicacion') AND [object_id] = OBJECT_ID(N'[Sensores]'))
        SET IDENTITY_INSERT [Sensores] ON;
    EXEC(N'INSERT INTO [Sensores] ([Id], [AccesoId], [DistanciaCm], [Posicion], [Ubicacion])
    VALUES (1, 1, 3.0, CAST(1 AS tinyint), N''Junto a la línea de pare''),
    (2, 1, 9.0, CAST(2 AS tinyint), N''Zona intermedia''),
    (3, 1, 15.0, CAST(3 AS tinyint), N''Zona lejana''),
    (4, 2, 3.0, CAST(1 AS tinyint), N''Junto a la línea de pare''),
    (5, 2, 9.0, CAST(2 AS tinyint), N''Zona intermedia''),
    (6, 2, 15.0, CAST(3 AS tinyint), N''Zona lejana''),
    (7, 3, 3.0, CAST(1 AS tinyint), N''Junto a la línea de pare''),
    (8, 3, 9.0, CAST(2 AS tinyint), N''Zona intermedia''),
    (9, 3, 15.0, CAST(3 AS tinyint), N''Zona lejana''),
    (10, 4, 3.0, CAST(1 AS tinyint), N''Junto a la línea de pare''),
    (11, 4, 9.0, CAST(2 AS tinyint), N''Zona intermedia''),
    (12, 4, 15.0, CAST(3 AS tinyint), N''Zona lejana''),
    (13, 5, 3.0, CAST(1 AS tinyint), N''Junto a la línea de pare''),
    (14, 5, 9.0, CAST(2 AS tinyint), N''Zona intermedia''),
    (15, 5, 15.0, CAST(3 AS tinyint), N''Zona lejana''),
    (16, 6, 3.0, CAST(1 AS tinyint), N''Junto a la línea de pare''),
    (17, 6, 9.0, CAST(2 AS tinyint), N''Zona intermedia''),
    (18, 6, 15.0, CAST(3 AS tinyint), N''Zona lejana''),
    (19, 7, 3.0, CAST(1 AS tinyint), N''Junto a la línea de pare''),
    (20, 7, 9.0, CAST(2 AS tinyint), N''Zona intermedia''),
    (21, 7, 15.0, CAST(3 AS tinyint), N''Zona lejana''),
    (22, 8, 3.0, CAST(1 AS tinyint), N''Junto a la línea de pare''),
    (23, 8, 9.0, CAST(2 AS tinyint), N''Zona intermedia''),
    (24, 8, 15.0, CAST(3 AS tinyint), N''Zona lejana'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AccesoId', N'DistanciaCm', N'Posicion', N'Ubicacion') AND [object_id] = OBJECT_ID(N'[Sensores]'))
        SET IDENTITY_INSERT [Sensores] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Accesos_InterseccionId_Orientacion] ON [Accesos] ([InterseccionId], [Orientacion]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_AccionesManuales_AccesoId] ON [AccionesManuales] ([AccesoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_AccionesManuales_FechaUtc] ON [AccionesManuales] ([FechaUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_AccionesManuales_UsuarioId] ON [AccionesManuales] ([UsuarioId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_CambiosConfiguracion_FechaUtc] ON [CambiosConfiguracion] ([FechaUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_CambiosConfiguracion_UsuarioId] ON [CambiosConfiguracion] ([UsuarioId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_CambiosSemaforo_AccesoId] ON [CambiosSemaforo] ([AccesoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_CambiosSemaforo_FechaUtc] ON [CambiosSemaforo] ([FechaUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_EventosCoordinacion_AccesoId] ON [EventosCoordinacion] ([AccesoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_EventosCoordinacion_FechaUtc] ON [EventosCoordinacion] ([FechaUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_EventosFase_AccesoActivoId] ON [EventosFase] ([AccesoActivoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_EventosFase_FechaUtc] ON [EventosFase] ([FechaUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_EventosFase_InterseccionId] ON [EventosFase] ([InterseccionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_EventosSensor_FechaUtc] ON [EventosSensor] ([FechaUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_EventosSensor_SensorId] ON [EventosSensor] ([SensorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_EventosSesion_FechaUtc] ON [EventosSesion] ([FechaUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_EventosSesion_UsuarioId] ON [EventosSesion] ([UsuarioId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Intersecciones_Codigo] ON [Intersecciones] ([Codigo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_Parametros_ModificadoPorId] ON [Parametros] ([ModificadoPorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Sensores_AccesoId_Posicion] ON [Sensores] ([AccesoId], [Posicion]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_SolicitudesEmergencia_AccesoId] ON [SolicitudesEmergencia] ([AccesoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_SolicitudesEmergencia_CerradaPorId] ON [SolicitudesEmergencia] ([CerradaPorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_SolicitudesEmergencia_FechaRecepcionUtc] ON [SolicitudesEmergencia] ([FechaRecepcionUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE INDEX [IX_SolicitudesEmergencia_SolicitanteId] ON [SolicitudesEmergencia] ([SolicitanteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Usuarios_NombreUsuario] ON [Usuarios] ([NombreUsuario]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129043222_Inicial'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129043222_Inicial', N'10.0.15');
END;

COMMIT;
GO
-- ===== Fin del script generado por Entity Framework Core =====
GO

SET NOEXEC OFF;
GO