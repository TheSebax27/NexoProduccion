-- ============================================================
-- aplicar_schema_en_cliente.sql
-- Ejecutar conectado a 45.171.180.182\VISIONS como sas.
-- Aplica el schema NEXO a una BD ya existente.
-- 1. Abre nexosql_compat2016.sql en SSMS
-- 2. Ctrl+H → reemplazar [NEXO_ERP] por [cucharita]  (o el nombre que sea)
-- 3. Elimina todo antes del primer "USE [cucharita]"
-- 4. Ejecuta contra la BD correcta.
--
-- O ejecuta este script que hace lo mismo para cucharita:
-- ============================================================

USE [LaCucharita]
GO
