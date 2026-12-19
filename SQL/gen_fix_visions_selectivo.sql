-- Ejecutar en: DESKTOP-V83PQ7M\JONATHAN > restaurado
-- Genera UPDATE selectivo: solo actualiza columnas que tienen valor real en restaurado
-- NO sobrescribe con vacío si la columna no tiene dato útil
-- NIT '900040346' excluido (EMAIL intencional)

SELECT
    'UPDATE dbo.USUARIOS SET ' +
    STUFF(
        CASE WHEN ISNULL(EMAIL,'') NOT IN ('','default@gmail.com')
             THEN ', EMAIL=''' + REPLACE(EMAIL, '''', '''''') + ''''
             ELSE '' END +
        CASE WHEN ISNULL(CIUDAD,'') NOT IN ('','SIN DATOS')
             THEN ', CIUDAD=''' + REPLACE(CIUDAD, '''', '''''') + ''''
             ELSE '' END +
        CASE WHEN ISNULL(DEPARTAMENTO,'') NOT IN ('','SIN DATOS')
             THEN ', DEPARTAMENTO=''' + REPLACE(DEPARTAMENTO, '''', '''''') + ''''
             ELSE '' END
    , 1, 2, '') +
    ' WHERE NIT=''' + REPLACE(NIT, '''', '''''') + ''';'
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
