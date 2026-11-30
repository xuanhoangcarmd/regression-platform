/* =============================================================================
   Migration: 20261130_AddRemoteExecutionAgent
   Spec     : specs/012-remote-execution-agent
   Purpose  : Some environments (STG / PROD) block the platform server's IP. An environment can now be
              executed by an Execution Agent (desktop app on an allowed company machine) instead of
              the server worker.

     - ProjectConfiguration.ExecutionMode   'Server' (default, today's behavior) | 'Agent'.
       Runs of an 'Agent' environment wait in Queued ("Waiting for agent") until an agent claims
       them; the server worker never executes them. The owning agent is recorded in
       Run.ExecutorInstance ("agent:<name>@<machine>|<id>") and heart-beats like the server executor.

   Forward-only and idempotent (safe to rerun). Additive — existing configurations become 'Server'.
   ============================================================================= */

USE RegressionDB;
GO

IF COL_LENGTH('dbo.ProjectConfiguration', 'ExecutionMode') IS NULL
    ALTER TABLE dbo.ProjectConfiguration
        ADD ExecutionMode VARCHAR(10) NOT NULL
            CONSTRAINT DF_ProjectConfiguration_ExecutionMode DEFAULT ('Server');
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_ProjectConfiguration_ExecutionMode')
    ALTER TABLE dbo.ProjectConfiguration
        ADD CONSTRAINT CK_ProjectConfiguration_ExecutionMode CHECK (ExecutionMode IN ('Server', 'Agent'));
GO
