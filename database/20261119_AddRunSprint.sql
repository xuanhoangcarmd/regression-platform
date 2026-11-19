/* =============================================================================
   Migration: 20261119_AddRunSprint
   Purpose  : Run.Sprint — the sprint a run belongs to (free text, e.g. "SP-03", "Sprint 15").
              Required when a run is created / edited / re-run with new settings (enforced by the
              API), so runs can be traced and filtered by sprint, and AI tools (MCP) can create runs
              for a sprint and answer questions about it.

     - Run.Sprint                 NVARCHAR(100) NULL — NULL only for runs created before this column.
     - IX_Run_Project_Sprint      (ProjectId, Sprint) for "runs of sprint X" lookups.

   Forward-only and idempotent (safe to rerun). Additive — existing rows keep NULL. To fill old runs
   whose title starts with "[SP-xx]", run 20261119_BackfillRunSprint.sql afterwards (optional).
   ============================================================================= */

USE RegressionDB;
GO

IF COL_LENGTH('dbo.Run', 'Sprint') IS NULL
    ALTER TABLE dbo.Run ADD Sprint NVARCHAR(100) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Run_Project_Sprint' AND object_id = OBJECT_ID('dbo.Run'))
    CREATE NONCLUSTERED INDEX IX_Run_Project_Sprint ON dbo.Run (ProjectId, Sprint);
GO
