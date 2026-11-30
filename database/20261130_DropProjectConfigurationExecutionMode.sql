/* =============================================================================
   Cleanup (optional): 20261130_DropProjectConfigurationExecutionMode
   Spec     : specs/012-remote-execution-agent

   An earlier draft of the Execution Agent added ProjectConfiguration.ExecutionMode (Server / Agent). It was
   dropped before release: every run can now be executed by the server (web Start) OR by an agent, so the
   column is unused. Run this ONLY on a database where that draft migration
   (20261130_AddRemoteExecutionAgent.sql) was applied; elsewhere it does nothing.

   Idempotent (safe to rerun).
   ============================================================================= */

USE RegressionDB;
GO

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_ProjectConfiguration_ExecutionMode')
    ALTER TABLE dbo.ProjectConfiguration DROP CONSTRAINT CK_ProjectConfiguration_ExecutionMode;
GO

IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_ProjectConfiguration_ExecutionMode')
    ALTER TABLE dbo.ProjectConfiguration DROP CONSTRAINT DF_ProjectConfiguration_ExecutionMode;
GO

IF COL_LENGTH('dbo.ProjectConfiguration', 'ExecutionMode') IS NOT NULL
    ALTER TABLE dbo.ProjectConfiguration DROP COLUMN ExecutionMode;
GO
