/* =============================================================================
   Migration: 20261119_AddRunLanguage
   Purpose  : Let a run override the API language without editing the environment configuration.

     - ProjectConfigurationHeader.IsLanguage  BIT NOT NULL DEFAULT 0 — marks the header that carries
       the API language (e.g. "languagestring"). At most one per configuration (enforced by the API
       and by the filtered unique index UX_ProjectConfigurationHeader_Language).
     - Run.Language                           NVARCHAR(50) NULL — when set, the run sends this value
       in the marked language header instead of the configured value; NULL = use the configuration.

   Forward-only and idempotent (safe to rerun). Additive — existing rows keep IsLanguage = 0 and
   Language = NULL, so behaviour is unchanged until a header is marked and a run sets a language.
   Rollback: drop UX_ProjectConfigurationHeader_Language, DF_ProjectConfigurationHeader_IsLanguage,
   the IsLanguage column and Run.Language.
   ============================================================================= */

USE RegressionDB;
GO

IF COL_LENGTH('dbo.ProjectConfigurationHeader', 'IsLanguage') IS NULL
    ALTER TABLE dbo.ProjectConfigurationHeader
        ADD IsLanguage BIT NOT NULL
            CONSTRAINT DF_ProjectConfigurationHeader_IsLanguage DEFAULT (0);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UX_ProjectConfigurationHeader_Language' AND object_id = OBJECT_ID('dbo.ProjectConfigurationHeader')
)
    CREATE UNIQUE NONCLUSTERED INDEX UX_ProjectConfigurationHeader_Language
        ON dbo.ProjectConfigurationHeader (ConfigurationId)
        WHERE IsLanguage = 1;
GO

IF COL_LENGTH('dbo.Run', 'Language') IS NULL
    ALTER TABLE dbo.Run ADD Language NVARCHAR(50) NULL;
GO
