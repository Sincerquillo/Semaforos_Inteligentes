# =====================================================================
# Genera de nuevo los scripts SQL de database\scripts a partir de las
# migraciones de Entity Framework Core. NO se conecta a ninguna base de datos.
#
# Uso, desde la carpeta raíz del proyecto:
#   powershell -ExecutionPolicy Bypass -File database\generar-scripts.ps1
#
# Cada migración produce un script idempotente "NN_Nombre.sql" que va desde la
# migración anterior hasta ella. El script 00_crear_base_de_datos.sql se
# escribe a mano y este archivo no lo toca.
# =====================================================================
$ErrorActionPreference = 'Stop'

$raiz = Split-Path -Parent $PSScriptRoot
$proyecto = Join-Path $raiz 'src\Semaforos_Inteligentes.Web'
$carpetaMigraciones = Join-Path $proyecto 'Data\Migraciones'
$carpetaScripts = Join-Path $PSScriptRoot 'scripts'
# UTF-8 con BOM: así SQL Server Management Studio lee bien las tildes.
$utf8ConBom = New-Object System.Text.UTF8Encoding $true

$encabezado = @'
-- =====================================================================
-- Semáforos Inteligentes (S.I.N.C.E.R.)
-- Script {{NUMERO}}: migración "{{NOMBRE}}" de Entity Framework Core.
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
'@

$pie = @'
-- ===== Fin del script generado por Entity Framework Core =====
GO

SET NOEXEC OFF;
GO
'@

Push-Location $raiz
try {
    dotnet tool restore | Out-Null
    dotnet build $proyecto -nologo -v q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'El proyecto web no compila.' }

    # Migraciones en orden: archivos "AAAAMMDDhhmmss_Nombre.cs" (sin los .Designer.cs).
    $migraciones = @(Get-ChildItem $carpetaMigraciones -Filter '*.cs' |
        Where-Object { $_.Name -match '^\d{14}_[^.]+\.cs$' } |
        Sort-Object Name |
        ForEach-Object { $_.BaseName })

    New-Item -ItemType Directory -Force $carpetaScripts | Out-Null
    $anterior = '0'
    for ($i = 0; $i -lt $migraciones.Count; $i++) {
        $id = $migraciones[$i]
        $nombre = $id.Substring($id.IndexOf('_') + 1)
        $numero = '{0:00}' -f ($i + 1)
        $archivo = Join-Path $carpetaScripts "$($numero)_$nombre.sql"

        $temporal = [IO.Path]::GetTempFileName()
        dotnet ef migrations script $anterior $id --idempotent --no-build --project $proyecto --output $temporal | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "No se pudo generar el script de la migración $id." }
        $generado = [IO.File]::ReadAllText($temporal).TrimEnd()
        Remove-Item $temporal

        $contenido = $encabezado.Replace('{{NUMERO}}', $numero).Replace('{{NOMBRE}}', $nombre) +
            "`r`n" + $generado + "`r`n" + $pie
        [IO.File]::WriteAllText($archivo, $contenido, $utf8ConBom)
        "Generado: database\scripts\$($numero)_$nombre.sql"
        $anterior = $id
    }
}
finally {
    Pop-Location
}
