-- [NEXO: BD del cliente]
-- Patch: Tabla Crm.NotasCliente
-- Ejecutar en cada BD de cliente (una vez por tenant)
-- Fecha: 2026-10-30

/****** Tabla [Crm].[NotasCliente] ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='Crm' AND t.name='NotasCliente')
CREATE TABLE [Crm].[NotasCliente](
    [NotaID]    [int] IDENTITY(1,1) NOT NULL,
    [ClienteID] [int] NOT NULL,
    [Texto]     [nvarchar](2000) NOT NULL,
    [Tipo]      [nvarchar](30) NOT NULL CONSTRAINT [DF_NotasCliente_Tipo] DEFAULT ('MANUAL'),
    [UsuarioID] [int] NULL,
    [Fecha]     [datetime2](7) NOT NULL CONSTRAINT [DF_NotasCliente_Fecha] DEFAULT (GETDATE()),
    CONSTRAINT [PK_NotasCliente] PRIMARY KEY CLUSTERED ([NotaID] ASC)
) ON [PRIMARY]
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_NotasCliente_Clientes')
ALTER TABLE [Crm].[NotasCliente] ADD CONSTRAINT [FK_NotasCliente_Clientes]
    FOREIGN KEY([ClienteID]) REFERENCES [Crm].[Clientes] ([ClienteID])
GO

-- Verificar
SELECT 'Crm.NotasCliente creada OK' AS Resultado
FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id
WHERE s.name='Crm' AND t.name='NotasCliente'
GO
