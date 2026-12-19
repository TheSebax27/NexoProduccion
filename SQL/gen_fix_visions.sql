-- Ejecutar en: DESKTOP-V83PQ7M\JONATHAN > restaurado
-- Resultado: copiar/guardar como fix_visions_desde_restaurado.sql
-- Luego ejecutar ese archivo en: 45.171.180.180\VISIONS > visionsdbl1

-- NIT '900040346' excluido: tiene EMAIL diferente intencional (HOSTDIME.COM.CO)

SELECT
    'UPDATE dbo.USUARIOS SET ' +
    STUFF(
        CASE WHEN ISNULL(EMAIL,'') NOT IN ('','default@gmail.com')
             THEN ', EMAIL=''' + REPLACE(ISNULL(EMAIL,''), '''', '''''') + ''''
             ELSE '' END +
        CASE WHEN ISNULL(CIUDAD,'') NOT IN ('','SIN DATOS')
             THEN ', CIUDAD=''' + REPLACE(ISNULL(CIUDAD,''), '''', '''''') + ''''
             ELSE '' END +
        CASE WHEN ISNULL(DEPARTAMENTO,'') NOT IN ('','SIN DATOS')
             THEN ', DEPARTAMENTO=''' + REPLACE(ISNULL(DEPARTAMENTO,''), '''', '''''') + ''''
             ELSE '' END
    , 1, 2, '') +
    ' WHERE NIT=''' + ISNULL(NIT,'') + ''';'
FROM dbo.USUARIOS
WHERE
    NIT IS NOT NULL AND NIT <> ''
    AND NIT <> '900040346'
    AND (
        ISNULL(EMAIL,'') NOT IN ('','default@gmail.com')
        OR ISNULL(CIUDAD,'') NOT IN ('','SIN DATOS')
        OR ISNULL(DEPARTAMENTO,'') NOT IN ('','SIN DATOS')
    )
ORDER BY NIT;
