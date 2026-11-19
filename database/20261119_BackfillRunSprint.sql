/* =============================================================================
   Data backfill (optional): 20261119_BackfillRunSprint
   Requires : 20261119_AddRunSprint.sql
   Purpose  : Fill Run.Sprint for existing runs whose title starts with a sprint tag in brackets,
              e.g. "[SP-03] TSB Count-en- dev" or "[Sp-03] - SM - es -dev"  ->  Sprint = 'SP-03'.
              Only rows with Sprint IS NULL are touched; other titles are left NULL (edit them in
              the UI or set them manually). Idempotent. Review the PREVIEW before it commits.
   ============================================================================= */

USE RegressionDB;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

-- PREVIEW: what will be set.
SELECT Id, Title, UPPER(LTRIM(RTRIM(SUBSTRING(Title, 2, CHARINDEX(']', Title) - 2)))) AS NewSprint
FROM dbo.Run
WHERE Sprint IS NULL
  AND Title LIKE '[[]SP-%]%'
  AND CHARINDEX(']', Title) BETWEEN 4 AND 40
ORDER BY Id;

BEGIN TRANSACTION;

UPDATE dbo.Run
SET Sprint = UPPER(LTRIM(RTRIM(SUBSTRING(Title, 2, CHARINDEX(']', Title) - 2))))
WHERE Sprint IS NULL
  AND Title LIKE '[[]SP-%]%'
  AND CHARINDEX(']', Title) BETWEEN 4 AND 40;

PRINT CONCAT('Runs backfilled: ', @@ROWCOUNT);

COMMIT TRANSACTION;

-- RESULT: runs still without a sprint.
SELECT Id, Title FROM dbo.Run WHERE Sprint IS NULL ORDER BY Id DESC;
