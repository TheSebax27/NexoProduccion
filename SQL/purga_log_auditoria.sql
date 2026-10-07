-- Purga manual de Auditoria.LogAuditoria
-- Ejecutar en la BD afectada (nexoVisions) para liberar espacio inmediatamente.
-- El sistema hace esto automáticamente cada 24 h (retención 7 días) a partir de ahora.

-- Ver cuánto hay antes
SELECT COUNT(*) AS Total,
       MIN(Fecha) AS MasAntiguo,
       MAX(Fecha) AS MasReciente
FROM Auditoria.LogAuditoria;

-- Borrar en lotes de 10 000 para no bloquear el log de transacciones
DECLARE @Eliminados INT = 1;
WHILE @Eliminados > 0
BEGIN
    DELETE TOP (10000) FROM Auditoria.LogAuditoria
    WHERE Fecha < DATEADD(DAY, -7, GETUTCDATE());
    SET @Eliminados = @@ROWCOUNT;
    PRINT CONCAT('Lote eliminado: ', @Eliminados);
END

-- Después de borrar, encoger el MDF (solo si el archivo está cerca del límite)
-- Ajustar el nombre de BD si no es nexoVisions
USE nexoVisions;
DBCC SHRINKFILE (nexoVisions, TRUNCATEONLY);
-- Si TRUNCATEONLY no libera suficiente, usar: DBCC SHRINKFILE (nexoVisions, 1024);
-- (1024 = tamaño objetivo en MB; úsalo con cuidado en producción)

PRINT 'Purga completada. Re-ejecutar perf_patch.sql para crear los índices.';
