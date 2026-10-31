<#
.SYNOPSIS
    Provisiona un nuevo cliente NEXO ERP.
    Crea la BD, aplica el schema, crea usuario admin, registra en admin_services.
.PARAMETER SubdomainName
    Subdominio y nombre de BD (ej: cucharita). Solo minúsculas y guiones.
.PARAMETER EmpresaNombre
    Nombre comercial (ej: "La Cucharita").
.PARAMETER AdminEmail
    Email del primer usuario administrador.
.PARAMETER AdminUsername
    Username del primer usuario. Default: admin
.EXAMPLE
    .\provision-cliente.ps1 -SubdomainName cucharita -EmpresaNombre "La Cucharita" -AdminEmail "admin@lacucharita.com"
#>
param(
    [Parameter(Mandatory)][string]$SubdomainName,
    [Parameter(Mandatory)][string]$EmpresaNombre,
    [Parameter(Mandatory)][string]$AdminEmail,
    [string]$AdminUsername = "admin"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# ── Constantes ────────────────────────────────────────────────────────────────
$ClaveMaestra  = "S0LUC10N3S-900519299-515"
$NexoServiceId = 13
$AdminServer   = "45.171.180.181"
$AdminDB       = "admin_services"
$AdminSqlUser  = "sas"
$SchemaScript  = "C:\Produccion\SQL\nexosql_compat2016.sql"
$SeedScript    = "C:\Produccion\SQL\seed_usuario_admin.sql"
$dbName        = $SubdomainName.ToLower()

# ── Pedir password de admin_services una sola vez ─────────────────────────────
$secureAdminPass = Read-Host "Password para sas@$AdminServer (admin_services)" -AsSecureString
$AdminPass = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
    [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureAdminPass))

# ── Función: descifrar services.home ─────────────────────────────────────────
function Decrypt-Home([string]$base64) {
    $sha      = [System.Security.Cryptography.SHA256]::Create()
    $keyBytes = $sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($ClaveMaestra))
    $aes      = [System.Security.Cryptography.Aes]::Create()
    $aes.Key     = $keyBytes
    $aes.IV      = New-Object byte[] 16   # zeros
    $aes.Mode    = [System.Security.Cryptography.CipherMode]::CBC
    $aes.Padding = [System.Security.Cryptography.PaddingMode]::PKCS7

    $encrypted = [Convert]::FromBase64String($base64)
    $ms  = New-Object System.IO.MemoryStream($encrypted, $false)
    $cs  = New-Object System.Security.Cryptography.CryptoStream(
               $ms, $aes.CreateDecryptor(), [System.Security.Cryptography.CryptoStreamMode]::Read)
    $sr  = New-Object System.IO.StreamReader($cs)
    $plain = $sr.ReadToEnd()
    $sr.Close(); $cs.Close(); $ms.Close()
    return $plain.Split('|')
}

# ── Función: ejecutar SQL inline (devuelve scalar) ───────────────────────────
function Invoke-Sql([string]$server, [string]$db, [string]$user, [string]$pass, [string]$sql) {
    $conn = New-Object System.Data.SqlClient.SqlConnection(
        "Server=$server;Database=$db;User Id=$user;Password=$pass;TrustServerCertificate=True;Connection Timeout=30")
    $conn.Open()
    $cmd = $conn.CreateCommand()
    $cmd.CommandText    = $sql
    $cmd.CommandTimeout = 300
    $result = $cmd.ExecuteScalar()
    $conn.Close()
    return $result
}

# ── Función: ejecutar archivo SQL con batches GO ─────────────────────────────
function Invoke-SqlFile([string]$server, [string]$db, [string]$user, [string]$pass, [string]$filePath) {
    $content = Get-Content $filePath -Raw -Encoding UTF8

    # Saltar header CREATE DATABASE / ALTER DATABASE — buscar primer USE [NEXO_ERP]
    $firstUseIdx = $content.IndexOf("USE [NEXO_ERP]")
    if ($firstUseIdx -gt 0) {
        $content = $content.Substring($firstUseIdx)
    }

    # Reemplazar todas las referencias a NEXO_ERP con el nombre de BD destino
    $content = $content -replace '\[NEXO_ERP\]', "[$db]"
    $content = $content -replace "USE \[.*?\]", "USE [$db]"

    $batches = $content -split '(?m)^\s*GO\s*$'

    $conn = New-Object System.Data.SqlClient.SqlConnection(
        "Server=$server;Database=$db;User Id=$user;Password=$pass;TrustServerCertificate=True;Connection Timeout=60")
    $conn.Open()

    $i = 0
    foreach ($batch in $batches) {
        $b = $batch.Trim()
        if ([string]::IsNullOrWhiteSpace($b)) { continue }
        $i++
        $cmd = $conn.CreateCommand()
        $cmd.CommandText    = $b
        $cmd.CommandTimeout = 600
        try { $cmd.ExecuteNonQuery() | Out-Null }
        catch {
            $conn.Close()
            $preview = $b.Substring(0, [Math]::Min(300, $b.Length))
            throw "Error en lote #$i`:$($_.Exception.Message)`n---`n$preview"
        }
    }
    $conn.Close()
    Write-Host "    $i lotes ejecutados." -ForegroundColor Gray
}

# ─────────────────────────────────────────────────────────────────────────────
# PASO 1: leer y descifrar services.home
# ─────────────────────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "==> PASO 1: Leyendo credenciales de production server..." -ForegroundColor Cyan

$homeEncriptado = Invoke-Sql `
    -server $AdminServer -db $AdminDB -user $AdminSqlUser -pass $AdminPass `
    -sql "SELECT home FROM services WHERE id_Service = $NexoServiceId"

if ([string]::IsNullOrEmpty($homeEncriptado)) {
    throw "No se encontró services.home para id_Service=$NexoServiceId"
}

$partes     = Decrypt-Home $homeEncriptado
$ProdServer = $partes[0]   # 45.171.180.182\VISIONS
$ProdUser   = $partes[1]   # sas
$ProdPass   = $partes[2]

Write-Host "    Servidor destino : $ProdServer" -ForegroundColor Gray
Write-Host "    Usuario SQL      : $ProdUser" -ForegroundColor Gray

# ─────────────────────────────────────────────────────────────────────────────
# PASO 2: crear la base de datos
# ─────────────────────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "==> PASO 2: Creando base de datos [$dbName] en $ProdServer..." -ForegroundColor Cyan

Invoke-Sql -server $ProdServer -db "master" -user $ProdUser -pass $ProdPass -sql @"
IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = N'$dbName')
    CREATE DATABASE [$dbName] COLLATE Modern_Spanish_CI_AS;
"@ | Out-Null
Write-Host "    BD lista." -ForegroundColor Green

# ─────────────────────────────────────────────────────────────────────────────
# PASO 3: aplicar schema completo
# ─────────────────────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "==> PASO 3: Aplicando schema (nexosql_compat2016.sql)..." -ForegroundColor Cyan
Write-Host "    Puede tardar varios minutos..." -ForegroundColor Gray
Invoke-SqlFile -server $ProdServer -db $dbName -user $ProdUser -pass $ProdPass -filePath $SchemaScript
Write-Host "    Schema aplicado." -ForegroundColor Green

# ─────────────────────────────────────────────────────────────────────────────
# PASO 4: crear usuario administrador inicial
# ─────────────────────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "==> PASO 4: Creando usuario administrador..." -ForegroundColor Cyan
Invoke-SqlFile -server $ProdServer -db $dbName -user $ProdUser -pass $ProdPass -filePath $SeedScript

# Actualizar email y username si difieren de los defaults del seed
Invoke-Sql -server $ProdServer -db $dbName -user $ProdUser -pass $ProdPass -sql @"
UPDATE Seguridad.Usuarios
SET Email    = N'$AdminEmail',
    Username = N'$AdminUsername'
WHERE Username = N'admin';
"@ | Out-Null

Write-Host "    Usuario '$AdminUsername' listo." -ForegroundColor Green

# ─────────────────────────────────────────────────────────────────────────────
# PASO 5: registrar en admin_services
# ─────────────────────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "==> PASO 5: Registrando en admin_services..." -ForegroundColor Cyan

# Obtener próximo id disponible para co_companies
$maxId = Invoke-Sql `
    -server $AdminServer -db $AdminDB -user $AdminSqlUser -pass $AdminPass `
    -sql "SELECT ISNULL(MAX(id), 0) FROM co_companies"
$newCompanyId = [int]$maxId + 1

# Insertar en co_companies (columnas NOT NULL obligatorias)
Invoke-Sql -server $AdminServer -db $AdminDB -user $AdminSqlUser -pass $AdminPass -sql @"
IF NOT EXISTS (SELECT 1 FROM co_companies WHERE id = $newCompanyId)
    INSERT INTO co_companies
        (id, limit_documents, limit_users, locked, locked_emission, locked_tenant, locked_users, id_User_Service)
    VALUES
        ($newCompanyId, 999999, 50, 0, 0, 0, 0, 1);
"@ | Out-Null

Write-Host "    co_companies.id = $newCompanyId" -ForegroundColor Gray

# Insertar en Companie_Services
Invoke-Sql -server $AdminServer -db $AdminDB -user $AdminSqlUser -pass $AdminPass -sql @"
IF NOT EXISTS (
    SELECT 1 FROM Companie_Services
    WHERE companie_id = $newCompanyId AND service_id = $NexoServiceId
)
    INSERT INTO Companie_Services
        (companie_id, service_id, active_service, subdomain_name, token_service)
    VALUES
        ($newCompanyId, $NexoServiceId, 1, N'$dbName', NULL);
"@ | Out-Null

Write-Host "    Companie_Services registrado." -ForegroundColor Green

# ─────────────────────────────────────────────────────────────────────────────
# RESUMEN
# ─────────────────────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "============================================================" -ForegroundColor Green
Write-Host "  CLIENTE PROVISIONADO EXITOSAMENTE" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
Write-Host "  Empresa    : $EmpresaNombre" -ForegroundColor White
Write-Host "  Subdominio : $dbName" -ForegroundColor White
Write-Host "  Base datos : $dbName en $ProdServer" -ForegroundColor White
Write-Host "  URL        : https://$dbName.nexo.colombiasis.com" -ForegroundColor Cyan
Write-Host "  Usuario    : $AdminUsername  /  $AdminEmail" -ForegroundColor White
Write-Host "  Password   : Admin1234!  (cambiar en primer ingreso)" -ForegroundColor Yellow
Write-Host "============================================================" -ForegroundColor Green
