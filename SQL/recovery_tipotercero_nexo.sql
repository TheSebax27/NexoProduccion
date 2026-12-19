-- recovery_tipotercero_nexo.sql
-- Ejecutar en: 45.171.180.182\VISIONS > nexovisions
-- Restaura TipoPersona en catalogo.Clientes
-- 2026-11-05

UPDATE catalogo.Clientes SET TipoPersona = 'Juridica' WHERE NIT = '1075870454';

-- NIT 1110514952 (COMPUTADORES Y PARTES): restaurar email y ubicacion
UPDATE catalogo.Clientes
SET Email       = 'computadoresypartesibague@gmail.com',
    Ciudad      = 'IBAGUE',
    Departamento = 'TOLIMA'
WHERE NIT = '1110514952';
