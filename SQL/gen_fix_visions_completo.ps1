# Genera UPDATE completo de TODAS las columnas desde restaurado
# Ejecutar desde PowerShell como administrador
# Resultado: C:\Produccion\SQL\fix_visions_completo.sql
# Luego ejecutar ese .sql en 45.171.180.180\VISIONS > visionsdbl1

$server   = 'DESKTOP-V83PQ7M\JONATHAN'
$database = 'restaurado'
$outFile  = 'C:\Produccion\SQL\fix_visions_completo.sql'

$conn = New-Object System.Data.SqlClient.SqlConnection(
    "Server=$server;Database=$database;Integrated Security=True;Connect Timeout=30;"
)

try {
    $conn.Open()
    Write-Host "Conectado a $server > $database"

    $cmd = $conn.CreateCommand()
    $cmd.CommandText = @"
SELECT * FROM dbo.USUARIOS
WHERE NIT IS NOT NULL AND NIT <> ''
  AND NIT <> '900040346'
ORDER BY NIT
"@
    $cmd.CommandTimeout = 120

    $reader = $cmd.ExecuteReader()
    $lines  = [System.Collections.Generic.List[string]]::new()

    # Cabecera del archivo
    $lines.Add("-- Generado desde restaurado ($server) el $(Get-Date -Format 'yyyy-MM-dd HH:mm')")
    $lines.Add("-- Ejecutar en: 45.171.180.180\VISIONS > visionsdbl1")
    $lines.Add("-- NIT '900040346' excluido (EMAIL intencional HOSTDIME.COM.CO)")
    $lines.Add("USE visionsdbl1;")
    $lines.Add("GO")
    $lines.Add("")

    $count = 0
    while ($reader.Read()) {
        $setParts = [System.Collections.Generic.List[string]]::new()

        for ($i = 0; $i -lt $reader.FieldCount; $i++) {
            $col = $reader.GetName($i)
            if ($col -eq 'NIT') { continue }

            if ($reader.IsDBNull($i)) {
                $setParts.Add("$col=NULL")
            } else {
                $raw = $reader.GetValue($i)
                if ($raw -is [System.DateTime]) {
                    $val = $raw.ToString("yyyy-MM-dd HH:mm:ss")
                } else {
                    $val = $raw.ToString().Replace("'", "''")
                }
                $setParts.Add("$col='$val'")
            }
        }

        $nit = $reader['NIT'].ToString().Replace("'", "''")
        $set = $setParts -join ', '
        $lines.Add("UPDATE dbo.USUARIOS SET $set WHERE NIT='$nit';")
        $count++
    }

    $reader.Close()

    [System.IO.File]::WriteAllLines($outFile, $lines, [System.Text.UTF8Encoding]::new($false))
    Write-Host "OK: $count filas -> $outFile"
}
catch {
    Write-Error "Error: $_"
}
finally {
    $conn.Close()
}
