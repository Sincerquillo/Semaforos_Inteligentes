-- =====================================================================
-- Semáforos Inteligentes (S.I.N.C.E.R.)
-- Script 02: migración "Fase6" de Entity Framework Core.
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
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206015316_Fase6'
)
BEGIN
    ALTER TABLE [EventosFase] DROP CONSTRAINT [CK_EventosFase_Turno];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206015316_Fase6'
)
BEGIN
    ALTER TABLE [CambiosConfiguracion] DROP CONSTRAINT [CK_CambiosConfiguracion_Categoria];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206015316_Fase6'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Clave', N'Descripcion', N'FechaModificacionUtc', N'ModificadoPorId', N'Valor') AND [object_id] = OBJECT_ID(N'[Parametros]'))
        SET IDENTITY_INSERT [Parametros] ON;
    EXEC(N'INSERT INTO [Parametros] ([Clave], [Descripcion], [FechaModificacionUtc], [ModificadoPorId], [Valor])
    VALUES (N''CORACT'', N''Corredor: tiempo con los 6 sensores de un sentido llenos para activarlo, en milisegundos'', NULL, NULL, N''4000''),
    (N''CORMAX'', N''Corredor: duración máxima si esperan vehículos en Norte o Sur, en milisegundos (PC-02)'', NULL, NULL, N''35000''),
    (N''RETMAX'', N''Retención máxima de un acceso por vía receptora llena, en milisegundos (PC-05)'', NULL, NULL, N''20000''),
    (N''SATUR'', N''Tiempo con los 3 sensores activos para considerar llena una vía, en milisegundos (PC-05)'', NULL, NULL, N''3000'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Clave', N'Descripcion', N'FechaModificacionUtc', N'ModificadoPorId', N'Valor') AND [object_id] = OBJECT_ID(N'[Parametros]'))
        SET IDENTITY_INSERT [Parametros] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206015316_Fase6'
)
BEGIN
    EXEC(N'ALTER TABLE [EventosFase] ADD CONSTRAINT [CK_EventosFase_Turno] CHECK ([Turno] IN (''Normal'', ''Manual'', ''Emergencia'', ''Corredor''))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206015316_Fase6'
)
BEGIN
    EXEC(N'ALTER TABLE [CambiosConfiguracion] ADD CONSTRAINT [CK_CambiosConfiguracion_Categoria] CHECK ([Categoria] IN (''Parametro'', ''Usuario'', ''Simulacion''))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206015316_Fase6'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206015316_Fase6', N'10.0.15');
END;

COMMIT;
GO
-- ===== Fin del script generado por Entity Framework Core =====
GO

SET NOEXEC OFF;
GO