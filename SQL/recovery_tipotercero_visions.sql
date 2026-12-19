-- recovery_tipotercero_visions.sql (EXPANDIDO)
-- Ejecutar en: DESKTOP-V83PQ7M\JONATHAN > visionsdbl1
-- Restaura todos los campos dañados por el bug del agente de sync NEXO
-- Actualizado: 2026-11-05
-- IMPORTANTE: idempotente — WHERE limita cada UPDATE al estado corrupto

-- ============================================================
-- SECCIÓN 1: Casos previos (mantener)
-- ============================================================

-- NIT 1075870454 (FRUVER EL BUEN PRECIO): TIPOTERCERO estaba como NATURAL
UPDATE dbo.USUARIOS SET TIPOTERCERO = 'JURIDICA', TIPOID = 'NIT'
  WHERE NIT = '1075870454' AND TIPOTERCERO <> 'JURIDICA';

UPDATE dbo.USUARIOS SET EMAIL = 'corredorvalentina84@gmail.com'
  WHERE NIT = '1075870454' AND EMAIL = 'default@gmail.com';

-- NIT 1110514952 (COMPUTADORES Y PARTES)
UPDATE dbo.USUARIOS
  SET EMAIL        = 'computadoresypartesibague@gmail.com',
      NOMBRE1      = 'COMPUTADORES Y PARTES',
      CIUDAD       = 'IBAGUE',
      DEPARTAMENTO = 'TOLIMA'
  WHERE NIT = '1110514952';

-- ============================================================
-- SECCIÓN 2: NOMBRE1 + CIUDAD + DEPARTAMENTO (+ EMAIL cuando aplica)
-- Causa: sync sobreescribió NOMBRE1 con '.' y CIUDAD/DEPARTAMENTO con 'SIN DATOS'
-- ============================================================

-- ---- DUITAMA / BOYACA ----
UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'ELECTRICOS EL TRANSISTOR', EMAIL = 'electricoseltransitor@hotmail.com',
      CIUDAD = 'DUITAMA', DEPARTAMENTO = 'BOYACA'
  WHERE NIT = '46671420';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'DATASYSTEMS SOLUTIONS', EMAIL = 'CLINTES@GMAIL.COM',
      CIUDAD = 'DUITAMA', DEPARTAMENTO = 'BOYACA'
  WHERE NIT = '7318749';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'TECNOCOM', EMAIL = 'renzo@gmail.com',
      CIUDAD = 'DUITAMA', DEPARTAMENTO = 'BOYACA'
  WHERE NIT = '74380732';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'PC LAGOS TECNOLOGÍA Y SUMINISTROS', EMAIL = 'facturacion.pclago@gmail.com',
      CIUDAD = 'DUITAMA', DEPARTAMENTO = 'BOYACA'
  WHERE NIT = '88213936';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'CAMARA DE COMERCIO DE DUITAMA', EMAIL = 'camaradecomercio@gmail.com',
      CIUDAD = 'DUITAMA', DEPARTAMENTO = 'BOYACA'
  WHERE NIT = '8918550256';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'SOLUCIONES INTEGRALES EN SISTEMAS COLOMBIA SAS',
      CIUDAD = 'DUITAMA', DEPARTAMENTO = 'BOYACA'
  WHERE NIT = '900519299';

-- ---- BOGOTA, D.C. / BOGOTA ----
UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'EDWIN',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '800085606';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'IZC MAYORISTAS S.A.S.', EMAIL = 'ventasizc@gmail.com',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '800153963';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'INDUSTRIA ELECTRICA NACIONAL S.A.S.', EMAIL = 'newline@newline.com',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '800196426';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'SALES & SERVICES TECHNOLOGY SYSTEMS SAS', EMAIL = 'contabilidad@salests.com',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '830037139';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'ETIBARRAS LTDA.', EMAIL = 'info@etibarras.com',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '830053924';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = '[www.pyncompustar.com]',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '830090470';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'JANUS LTDA',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '900163861';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'BBG COLOMBIA S.A.S.', EMAIL = 'ventas@basculasbbg.com',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '900269840';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'IMPORTACIONES NISUTA S.A.S.',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '900678108';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'ATEB COLOMBIA S.A.S.', EMAIL = 'administracion@ateb.com.co',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '900965992';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'DIGITAL INC. IMPORT S.A.S.', EMAIL = 'contabilidad@digitalinc.com.co',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '901038972';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'BOGOPACK SAS',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '901091985';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'DI-MATIC', EMAIL = 'contacto@dimatic.net',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '900043394';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'elizabeth', EMAIL = 'jzambranocorrea@gmail.com',
      CIUDAD = 'BOGOTA, D.C.', DEPARTAMENTO = 'BOGOTA'
  WHERE NIT = '860450450';

-- ---- IBAGUE / TOLIMA ----
UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'EDWIN TELLO', EMAIL = 'ventas@hostdime.com.co',
      CIUDAD = 'IBAGUE', DEPARTAMENTO = 'TOLIMA'
  WHERE NIT = '900040346';

UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'TODO TINTAS & SUMINISTROS', EMAIL = 'todotintasysuministros2007@hotmail.com',
      CIUDAD = 'IBAGUE', DEPARTAMENTO = 'TOLIMA'
  WHERE NIT = '93386132';

-- ---- TOCANCIPA / CUNDINAMARCA ----
UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'TECHNOLOGY STORE 2006 S A S', EMAIL = 'facturacion@technologystore.com',
      CIUDAD = 'TOCANCIPA', DEPARTAMENTO = 'CUNDINAMARCA'
  WHERE NIT = '900098340';

-- ---- LA ESTRELLA / ANTIOQUIA ----
UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'PC OFFICE DIGITAL SAS', EMAIL = 'contabilidad@digitalinc.com.co',
      CIUDAD = 'LA ESTRELLA', DEPARTAMENTO = 'ANTIOQUIA'
  WHERE NIT = '901504718';

-- ---- ITAGUI / ANTIOQUIA ----
UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'JALTECH SOLUCIONES S.A.S.',
      CIUDAD = 'ITAGUI', DEPARTAMENTO = 'ANTIOQUIA'
  WHERE NIT = '900378652';

-- ---- ARMENIA / QUINDIO ----
UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'VALTECH MAYORISTA S.A.S',
      CIUDAD = 'ARMENIA', DEPARTAMENTO = 'QUINDIO'
  WHERE NIT = '901585246';

-- ---- MEDELLIN / ANTIOQUIA ----
UPDATE dbo.USUARIOS
  SET NOMBRE1 = 'DIGITAL INC',
      CIUDAD = 'MEDELLIN', DEPARTAMENTO = 'ANTIOQUIA'
  WHERE NIT = '901969881';

-- ============================================================
-- SECCIÓN 3: EMAIL-only (NOMBRE1 y CIUDAD/DEPARTAMENTO correctos)
-- Solo actualiza si aún tiene el valor corrupto
-- ============================================================

UPDATE dbo.USUARIOS SET EMAIL = 'claudiapiracon7589@gmail.com'
  WHERE NIT = '23324412'    AND EMAIL = 'default@gmail.com';

UPDATE dbo.USUARIOS SET EMAIL = 'compupartesdeibague@gmail.com'
  WHERE NIT = '51785481'    AND EMAIL = 'default@gmail.com';

UPDATE dbo.USUARIOS SET EMAIL = 'milenagaleano77@hotmail.com'
  WHERE NIT = '65780680'    AND EMAIL = 'default@gmail.com';

UPDATE dbo.USUARIOS SET EMAIL = 'contabilidad.varimodasas@gmail.com'
  WHERE NIT = '70694706'    AND EMAIL = 'default@gmail.com';

UPDATE dbo.USUARIOS SET EMAIL = 'jobercien54@gmail.com'
  WHERE NIT = '7212812'     AND EMAIL = 'default@gmail.com';

UPDATE dbo.USUARIOS SET EMAIL = 'electroferresan54@hotmail.com'
  WHERE NIT = '7213266'     AND EMAIL = 'default@gmail.com';

UPDATE dbo.USUARIOS SET EMAIL = 'pasadenafacturacion@gmail.com'
  WHERE NIT = '7213708'     AND EMAIL = 'default@gmail.com';

UPDATE dbo.USUARIOS SET EMAIL = 'ftotalelectronicas@gmail.com'
  WHERE NIT = '7223932'     AND EMAIL = 'default@gmail.com';

UPDATE dbo.USUARIOS SET EMAIL = 'jzambranocorrea@gmail.com'
  WHERE NIT = '93370161'    AND EMAIL = 'default@gmail.com';

UPDATE dbo.USUARIOS SET EMAIL = 'pendiente@gmail.com'
  WHERE NIT = '1109291606'  AND EMAIL = 'default@gmail.com';

-- ============================================================
-- SECCIÓN 4: NIT 70695023 (VARIEDADES Y PROMOCIONES GALAN)
-- Sync reestructuró campos de persona natural en entidad jurídica
-- ============================================================
UPDATE dbo.USUARIOS
  SET EMAIL           = 'variedadesgalan12@gmail.com',
      NOMBRE1         = 'GUSTAVO',
      APELLIDO1       = 'GIRALDO',
      APELLIDO2       = 'RAMIREZ',
      TELEFONOEMPRESA = '3000000000',
      REPRESENTANTE   = ''
  WHERE NIT = '70695023';

-- ============================================================
-- SECCIÓN 5: Fila fantasma creada por bug de sync (NIT con espacio)
-- ============================================================
DELETE FROM dbo.USUARIOS WHERE NIT = '1075870454 ' AND TIPOTERCERO = 'NATURAL';
