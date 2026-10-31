-- seed_usuario_admin.sql
-- Crea un usuario administrador inicial en cualquier BD de cliente.
-- Ejecutar DESPUÉS de nexosql_compat2016.sql.
-- Ajustar Nombres, Apellidos, Email, Username y Password antes de ejecutar.
-- El hash se genera automáticamente via PBKDF2-SHA256 (100,000 iter, 16B salt, 32B hash).
-- Como SQL Server no tiene PBKDF2 nativo, este script usa un hash estático
-- pre-generado para la contraseña "Admin1234!". Cambiar en primer ingreso.
--
-- Para generar hash de otra contraseña, ejecutar en PowerShell:
--
--   $pw = "TuPassword"
--   $rng = [System.Security.Cryptography.RNGCryptoServiceProvider]::new()
--   $salt = New-Object byte[] 16; $rng.GetBytes($salt)
--   $pbkdf2 = New-Object System.Security.Cryptography.Rfc2898DeriveBytes($pw,$salt,100000,[System.Security.Cryptography.HashAlgorithmName]::SHA256)
--   $hash = $pbkdf2.GetBytes(32)
--   "Salt: 0x" + (($salt | %{$_.ToString("X2")}) -join "")
--   "Hash: 0x" + (($hash | %{$_.ToString("X2")}) -join "")

USE [NEXO_ERP];  -- <-- cambiar al nombre de la BD del cliente
GO

DECLARE
    @Nombres      NVARCHAR(100) = N'Administrador',
    @Apellidos    NVARCHAR(100) = N'Sistema',
    @Email        NVARCHAR(200) = N'admin@nexo.internal',
    @Username     NVARCHAR(100) = N'admin',
    -- Hash de "Admin1234!" (PBKDF2-SHA256, 100000 iter)
    @Hash         VARBINARY(256) = 0xFBC0BD850A403E9EB4B88CD9B021844873F59AE99F57097B16D4B964106D9879,
    @Salt         VARBINARY(256) = 0x8B0E6F418D290D50046C731E8F94C85C,
    @RolID        INT            = 1;  -- 1 = Administracion

IF EXISTS (SELECT 1 FROM [Seguridad].[Usuarios] WHERE [Username] = @Username)
BEGIN
    PRINT 'Usuario ' + @Username + ' ya existe. No se insertó.';
END
ELSE
BEGIN
    INSERT INTO [Seguridad].[Usuarios]
        ([Nombres],[Apellidos],[Email],[Username],[PasswordHash],[Salt],[RolID],[CentroCostoID],[Estado],[FechaCreacion])
    VALUES
        (@Nombres, @Apellidos, @Email, @Username, @Hash, @Salt, @RolID, NULL, 1, GETUTCDATE());
    PRINT 'Usuario ' + @Username + ' creado. Password inicial: Admin1234!';
END
GO
