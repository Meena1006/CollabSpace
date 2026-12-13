# ============================================================================
# CollabSpace - SQL Server Database Setup Script
# Usage: .\RunAllSqlScripts.ps1 -ServerInstance "localhost" (or "localhost\SQLEXPRESS")
# ============================================================================

param(
    [string]$ServerInstance = "localhost"
)

Write-Host "=================================================================" -ForegroundColor Cyan
Write-Host " Deploying CollabSpace Database on Server: $ServerInstance" -ForegroundColor Cyan
Write-Host "=================================================================" -ForegroundColor Cyan

$scripts = @(
    "01_CreateDatabaseAndTables.sql",
    "02_SeedData.sql",
    "03_ConstraintsAndVerification.sql",
    "04_CollaborativeDocumentsMigration.sql"
)

foreach ($script in $scripts) {
    $scriptPath = Join-Path $PSScriptRoot $script
    if (Test-Path $scriptPath) {
        Write-Host "`nExecuting: $script..." -ForegroundColor Yellow
        sqlcmd -S $ServerInstance -E -C -I -i "$scriptPath" -b
        if ($LASTEXITCODE -ne 0) {
            Write-Host "Error executing $script. Terminating pipeline." -ForegroundColor Red
            exit $LASTEXITCODE
        }
        Write-Host "Completed: $script" -ForegroundColor Green
    } else {
        Write-Host "Script file not found: $scriptPath" -ForegroundColor Red
        exit 1
    }
}

Write-Host "`n=================================================================" -ForegroundColor Cyan
Write-Host " Database collab_space_db successfully initialized and verified!" -ForegroundColor Green
Write-Host "=================================================================" -ForegroundColor Cyan
