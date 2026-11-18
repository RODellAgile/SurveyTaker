/*
  Marks test takes "do not use" (users_surveys.UseSurvey = 0) in the season database. Nothing is deleted: Project
  Tomorrow's preferred treatment (Bob, 2026-11-18), and every count report already skips UseSurvey = 0. Replaces the
  earlier pre-golive-cleanup.sql, which deleted rows. Bob ran the equivalent on production 2026-11-18.

  HOW TO USE (SSMS):
    1. Run PART 1 alone. It lists who has takes that still count. Decide which organizations are real.
    2. In PART 2, put the real organizations' ids in the NOT IN list.
    3. Run PART 2. It shows the numbers, then ROLLS BACK (nothing changes).
    4. If the numbers are right, change ROLLBACK to COMMIT and run PART 2 again.
  Test organization 25669's takes are always test takes.
*/
USE Speakup2026_2027;
GO

-- ===== PART 1: who has takes that still count ====================================================================
SELECT u.Organization_Id, ISNULL(o.OrgName, '(no organization record)') AS OrgName, o.MailState,
       COUNT(*) AS Takes, SUM(CASE WHEN u.QuesCompleted > 0 THEN 1 ELSE 0 END) AS WithAnswers,
       MIN(u.TimeEntered) AS FirstStarted, MAX(u.LastUpdate) AS LastActivity
FROM users_surveys u
LEFT JOIN Organizations o ON o.Organization_ID = u.Organization_Id
WHERE u.UseSurvey = 1
GROUP BY u.Organization_Id, o.OrgName, o.MailState
ORDER BY COUNT(*) DESC;
GO

-- ===== PART 2: mark everything except the real organizations (rolls back until you change the last line) ==========
BEGIN TRANSACTION;

UPDATE users_surveys SET UseSurvey = 0
WHERE UseSurvey = 1
  AND ISNULL(Organization_Id, 0) NOT IN (0);   -- <<< replace 0 with the real organization ids, e.g. (36116, 34220)

SELECT @@ROWCOUNT AS MarkedDoNotUse;
SELECT COUNT(*) AS StillCounting FROM users_surveys WHERE UseSurvey = 1 AND QuesCompleted > 0;

ROLLBACK;   -- change to COMMIT once the numbers are right
