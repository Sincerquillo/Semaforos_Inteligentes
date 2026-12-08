-- =====================================================================
-- Semáforos Inteligentes (S.I.N.C.E.R.)
-- Script 03: migración "Fase7" de Entity Framework Core.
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
    WHERE [MigrationId] = N'20261206132332_Fase7'
)
BEGIN
    ALTER TABLE [EventosFase] ADD [MotivoFin] nvarchar(30) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206132332_Fase7'
)
BEGIN
    EXEC(N'ALTER TABLE [EventosFase] ADD CONSTRAINT [CK_EventosFase_MotivoFin] CHECK ([MotivoFin] IN (''SinDemanda'', ''Maximo'', ''Manual'', ''Emergencia'', ''Coordinacion''))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206132332_Fase7'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206132332_Fase7', N'10.0.15');
END;

COMMIT;
GO
-- ===== Fin del script generado por Entity Framework Core =====
GO

SET NOEXEC OFF;
GO