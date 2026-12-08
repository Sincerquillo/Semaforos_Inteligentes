-- =====================================================================
-- Semáforos Inteligentes (S.I.N.C.E.R.)
-- Script 00: crea la base de datos vacía del proyecto, si todavía no existe.
--
-- Ejecútenlo conectados a "master". Si ya tienen la base creada, sáltenlo.
-- Si prefieren otro nombre, cámbienlo en todo este archivo y en la cadena
-- de conexión. Instrucciones: database/README.md
-- =====================================================================
IF DB_ID(N'SemaforosInteligentes') IS NULL
BEGIN
    CREATE DATABASE [SemaforosInteligentes];
    PRINT N'Base de datos SemaforosInteligentes creada.';
END
ELSE
BEGIN
    PRINT N'La base de datos SemaforosInteligentes ya existía: no se hizo nada.';
END
GO
