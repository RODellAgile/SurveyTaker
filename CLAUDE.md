# SurveyTaker â€“ Speak Up survey taker (.NET 10)

Phase 1 of migrating Speak Up off ASP.NET Web Forms. Replaces the respondent-facing survey pages; served at `Speakup.Tomorrow.Org`. Full background: [docs/handoff-2026-10-08.md](docs/handoff-2026-10-08.md). Corrections to the handoff from reading the actual DB: [db/README.md](db/README.md) â€” those win where they disagree.

Legacy Web Forms app (live fallback, do not modify unless Bob asks): `C:\Users\rodel\source\repos\RODellAgile\speakup2026`. SurveyBank admin app: `..\SpeakupSurveyBank2024`.

## Layout

- `src/SurveyTaker.Web` â€“ Blazor Web App, **static server rendering only** (`--interactivity None`). Matches the Agile-Ed team's Blazor choice; no SignalR circuit, so it stays stateless.
- `src/SurveyTaker.Data` â€“ one thin Dapper wrapper per stored procedure (`Microsoft.Data.SqlClient`).
- `tests/SurveyTaker.Tests` â€“ xUnit.
- `db/` â€“ reference copies of the procs (not deployed). `docs/` â€“ handoff and notes.
- `nuget.config` clears machine-wide feeds (Bob's machine has a dead Telerik v2 feed that breaks restore).

Don't rewrite source files with Windows PowerShell 5.1 `Get-Content`/`Set-Content`: it reads UTF-8 without BOM as ANSI and garbles accented text (broke the Spanish strings once). Use the Edit tool.

Build/test: `dotnet build SurveyTaker.slnx`, `dotnet test SurveyTaker.slnx`. Run: `dotnet run --project src/SurveyTaker.Web`.

## Scope (Bob, 2026-10-08)

**speakup.tomorrow.org = SurveyTaker = everything about taking a survey**: the /S/, /D/ and /Q/ short links, start pages, intro, questions, completion. **speakup2026.tomorrow.org becomes the report/admin portal**, and survey taking moves out of it. That's temporary: the admin portal moves on to **speakupadmin.tomorrow.org** once SurveyTaker is fully up. So SurveyTaker must NOT hand survey traffic back to speakup2026. The current hand-offs (/S/ without a survey id, all /D/ links) are temporary and must be replaced before go-live by: survey-type/survey pickers (/S/ without a survey id), the school picker (/D/), and /Q/ quick start (survey 195 in 2025-26). Open: whether SIDstart, LookupBuilding and Register come over too.

## Rules

- **Stateless**: no session; every request rebuilds from the DB via taken-survey ID (TSI). One form POST per page. Azure-ready: config/env settings, no local disk writes, no Windows-only APIs.
- **Same stored procedures, same parameters**; no schema changes, no EF Core. Rows written must be indistinguishable from the legacy app's.
- **No secrets in git.** Local dev uses Windows auth (no password). Production connection strings come from environment/user-secrets, never appsettings.json.
- **Never point at production** SQL (`DBEINFOPT\SQL2019` / 10.0.8.23). Local DBs: `Speakup2026_2027`, `Speakup2025_2026` (last season, full data â€” good for comparisons), `SurveyBank`, `Institution` (pending restore).
- Season values live in config (`Season:SurveyYear`, `Season:TextYear`).
- One top-level question per page (a grid counts as one); honor stored `quesperpage` on restart for surveys started by the old app.
- Fix "Other" detection (starts-with, not exact match). Group surveys: `surveys.GroupSurvey = 1` â†’ ask respondent count first (`UpdateK2GrpCnt`), each integer answer â‰¤ `k2grpcnt` server-side; the old 6/55/110/471 exact-sum check is deprecated (see db/README.md). English + Spanish via resource files. WCAG 2.2 AA, mobile-first, branding tokens per handoff Â§3.
- UI â€“ **[DECIDED 2026-10-08]**: Agile-Ed team uses Blazor Server + Telerik UI for Blazor + Bootstrap. SurveyTaker uses **Bootstrap + plain HTML form controls**, Project Tomorrow tokens layered on Bootstrap variables, **no Telerik** (survey inputs don't need it; most Telerik Blazor components require interactivity). Stays **static SSR**, not Server mode (phones on flaky networks; stateless rule). Server mode + Telerik are fine for the later admin site.

## 2026-11-19: picker offers every active survey (Sam's answers to the staff questions)

- **Survey picker (/S/ and /D/ general links) now offers every active survey** (`archive = 0`) within the survey's state/district targeting, instead of the SUACTIVE deck. Details in db/README.md. Same query as SpeakupAdmin's new survey links page, so staff links and the picker agree. `Survey:DefaultDeck` setting removed.
- **District custom lists are off** (Bob, 2026-11-19: production `MarkedSurveys` truncated, `Organizations.SurveyDeckCode` cleared; local copy mirrored). A future per-district approach would be designed fresh.
- **Package `publish/update-2026-11-19` built, NOT deployed. Deploy only after Sam has marked last season's surveys inactive**: the local copy has 78 active surveys (incl. California, Maine, Virginia, Cumberland Valley...), and every one would show in every district's picker. Check production first: `SELECT survey_type, survey_id, name FROM SurveyBank.dbo.surveys WHERE archive = 0 ORDER BY survey_type, name`.
- Tests: 39 pass (picker test replaced: every active survey, KY-only surveys only in KY). Browser-checked locally: /D/ (Lawrence County, Hatton High) and /S/F4XD at desktop and phone width.
- **2026-12-04: intro question count fix** (Sam: intro said 57, pages said "Question 1 of 21"). The intro showed `surveys.total_questions`, which SpeakupAdmin sets to the number of SurveyQuestions rows (every grid row counts). Intro now shows the page count, same as "Question 1 of N". On main, and on branch `hotfix/intro-count` (= the deployed 11-13 build + this fix, **without** the survey picker). **Package `publish/update-2026-12-04`** is built from that branch; **deployed by Bob 2026-12-04** (Sam checking). If the picker package is deployed later, it already has this fix (it's on main): rebuild `update-2026-11-19` from main first.
- **2026-12-07: forked questions** (Sam's storyboard; design and Bob's decisions in SpeakupAdminPortal `docs/survey-building-plan.md`). A position can show a different version of its question depending on an earlier choice answer: `SurveyBankDb.GetSurveyWithForksAsync` (GetSurveyToTake + SurveyBank proc `GetSurveyForks`, from SpeakupAdminPortal `db/surveybank-forks.sql`; missing proc = no forks), `SurveyRules.PickVersion` (first matching rule line, else the default; blank = default), `SurveyContext.ItemsOnPage(page, answers)`. After saving a page with a deciding question, answers to versions no longer shown are cleared (`DeleteQuestion`). Answers are saved under the version's own Question_Id. Page/intro/completion counts unchanged. 53 tests pass; browser-checked on local Development survey 337. On main, and on branch `hotfix/forks` (= hotfix/intro-count + forks, **without** the picker). **Package `publish/update-2026-12-07`** from that branch; deploy after the SQL script and the admin package. Sam is holding live audiences until she has checked this.
- Local test data: Dallas County's survey-171 takes (org 34220) kept counting locally (UseSurvey 1) so SpeakupAdmin's report tests have data.

## 2026-11-18: test takes marked "do not use"; statuses reset

- **Production (Bob, 2026-11-18):** every taken survey marked `UseSurvey = 0` ("do not use": Project Tomorrow's preferred treatment, never delete), and district and school status 'A' reset for the new season (it had carried over from last season, which made the registration reports wrong). The test-row cleanup open item is closed.
- `db/pre-golive-cleanup.sql` (deleted rows) is retired and removed; `db/mark-test-takes-do-not-use.sql` replaces it (preview, then mark, rolls back until changed to COMMIT).
- **Local copy** mirrored: status A â†’ U for Organizations and Registrations; takes marked UseSurvey 0 except West Northfield SD 31 (org 36116, 80 takes), kept counting so reports and tests have data. On production West Northfield's takes were marked too, then **reinstated 2026-11-19 at Sam's request** (`UseSurvey = 1` for org 36116), so production and the local copy now match.

## 2026-11-13 (Friday night): deploy and secrets changed

- **Package `publish/update-2026-11-13` deployed by Bob** (adds Development surveys; off in production because `Survey__DevelopmentSurveys` is not set on the server). 39 tests pass.
- **`Survey__LinkKey` changed** (surveys not open yet, so only test takes lost their resume links). Changing it again mid-season breaks every in-progress respondent's resume link: do it only between seasons or before surveys open.
- **`speakup_surveytaker` SQL password changed** (`ALTER LOGIN` on DBEINFOPT\SQL2019, both connection strings in the server's web.config updated). Only SurveyTaker uses that login; SpeakupAdmin uses `speakup_admin`, Speakup Results `speakup_results`, legacy speakup2026 `speakup`.
- Bob tested after the restart: working.
- **Survey titles "Speakup 2025" stay as they are (Bob, 2026-11-13):** historically correct, so no longer a follow-up (51 of 78 active surveys in the local SurveyBank copy).
- Server web.config is `F:\inetpub\Speakup\web.config`; settings are environment variables with `__` for `:` (e.g. `Survey__LinkKey`, `ConnectionStrings__Speakup`, `ConnectionStrings__SurveyBank`).

## 2026-11-15: Decisions for the next phase (question settings, scope)

_From the Cowork planning chat. Tags: **[DECIDED]** Bob or the Speak Up staff said so. **[PROPOSED]** suggestion, not yet confirmed. **[OPEN]** unresolved. Nothing here changes existing survey-taker behavior; it is context for the next phase._

### Shared contract: optional question settings (SurveyTaker reads them, SpeakupAdmin writes them)

The survey bank (question and survey builder) now lives in **SpeakupAdmin**, so the builder and the survey taker must agree on one data contract. Keep this section identical in both repos' notes (or point both at one copy in the Claude Project).

**Background.** The staff asked for new question capabilities (source: `source-docs/new-su-question-types-2026-11.md` in the Claude Project). Bob's view [DECIDED]: only ranking is a genuinely new question type; the other two are options on existing types. No survey can contain these yet because the builder cannot create them. Branching/skip logic is on hold [DECIDED].

| Capability | Model | Data written by the survey taker |
|---|---|---|
| Required answer | Option on any type: `required` | no change |
| Checkbox / checkboxother with a limit ("Select up to three") | Option on existing type: `max_selections` | no change (one SaveAnswer row per checked option) |
| Checkbox grid with a limit per column ("up to three in each column") | Option on existing `likertgrid` (CHECK): per-column max | no change |
| Ranking ("Rank your top three, 1 = highest") | New type, plus `rank_count` (3 in the example) | one SaveAnswer row per ranked option, **OptionValue = the rank (1, 2, 3)**; unranked options get **no row** (never a 0) |

**[PROPOSED] How settings reach the survey taker.** Through the existing `GetSurveyToTake` result set (SurveyBank), read **by column name**; an absent column or NULL means the default (not required, no limit). Adding the column and updating the proc then switches the feature on with no survey-taker code change. **[OPEN]** Where the setting lives: `SurveyQuestions` vs `QuestionBank` (Bob thinks `SurveyQuestions`, uncertain), and the exact column names.

**[PROPOSED] Survey taker design.** Question types resolve through one lookup (type â†’ renderer + saver), so ranking is one added entry. Limits are enforced in the browser **and** on the server. An unsupported type must fail safely (clear log entry and a plain message), never a blank page or crash. `verticalgrid` is still unimplemented (no active questions; the old app would crash).

**[PROPOSED] Release order.** The survey taker supports a setting **before** the builder lets staff enable it. Order of delivery after launch: `required`, then `max_selections`, then the per-column grid limit, then ranking.

**Open questions for the staff** (unanswered as of 2026-11-15):
1. Which survey needs these, and when does it open?
2. Does "Other (please specify)" count toward "up to three"?
3. Are "I do not think it is important" and "I do not need help" exclusive (selecting one clears the others)?
4. In the grid, does "Other (please specify)" get one text box for both columns or one per column, and must text be typed if it is checked?
5. For ranking, must all ranks be filled, or may people rank fewer or skip?
6. How should ranking results appear in reports?

**Ranking results (reporting comes later; capture the data first) [DECIDED].** Bob expects a **weighted average ranking**, with frequency of response counting toward the weight. [PROPOSED] scoring from the stored rows: points = (rank_count âˆ’ rank + 1) for each ranked option, 0 if unranked; report the total points, points divided by all respondents, the number of respondents who ranked the option first / second / third, and the share who put it in their top N. Ranking UI should be tap-to-rank or dropdown based (not drag-and-drop only) so it works on phones and with keyboards.

### SurveyTaker decisions

- **Staff decisions (via Bob, 2026-11-14/15) [DECIDED]:** survey link creation stays in the admin site for now (staff build the links and email them to districts); districts no longer retrieve/create links themselves; district sign-in and profile editing (profile and list of schools) belong to the results site, not the survey taker; branching is on hold.
- **The shared question-settings contract above applies.** Do not build ranking, `max_selections`, or the per-column grid limit before launch; do keep the type lookup and the by-name optional settings so they can be added without rework. Do not guess column names; wait for the builder's schema.
- **Ranking storage format is fixed [DECIDED direction]:** one row per ranked option, OptionValue = rank, no row for unranked options.
- **Open items from the 2026-11-13 status report** still apply (link key and `speakup_surveytaker` password done 2026-11-13): set `stdoutLogEnabled="false"` on the server; decide whether SIDstart, LookupBuilding and Register move over (last season's log: about 250, 500 and 210 entries); decide whether resuming only via the signed link is acceptable; test a Spanish survey before one is opened.

## 2026-11-11: Development surveys (for SpeakupAdmin Survey Building; off until the cutover)

- **Setting `Survey:DevelopmentSurveys`** (false in production until the SurveyBank cutover; true in appsettings.Development.json) and `Survey:TestOrganizationId` (25669).
- **When on:** the test organization sees a "Development surveys (testing)" list in its survey picker and can start Development surveys (SurveyBank `surveys.Status = 'D'`), including SpeakupAdmin's "Try it as the test organization" link (`/D/9M3Q/{survey}`). Everyone else, and every other link, still gets Active surveys only (ChkSurveyId); QuickStart stays Active-only. Rule in `Services/SurveyAccess.cs`. Confirm page shows a "test only" note.
- **Test takes don't count:** right after StartNewSurvey, a Development take is marked `UseSurvey = 0` by the new proc **`MarkTestSurveyTake`** (`db/Speakup/procs/`; only rows of the given organization). Development surveys are archived (archive = 1), so the nightly summary skips them anyway; the mark keeps test takes out after the survey goes Active.
- **At cutover (production):** run `db/Speakup/procs/MarkTestSurveyTake.sql` in the season DB, re-run `db/create-surveytaker-login.sql` (it grants EXECUTE only if the proc exists), set `Survey__DevelopmentSurveys=true` in the server's web.config environment variables, redeploy. Needs SpeakupAdmin's `surveybank-status-and-audit.sql` first (the Status column).
- Tests: 3 new (`DevelopmentSurveyTests`), 39 pass. Browser-checked locally: test org picker + start (take marked UseSurvey 0), another district refused, other districts' pickers unchanged.

## 2026-10-18

- **Go-live: Bob proposed Thursday 2026-10-29** (email to the team 10-18). The team asked for 10-27; Bob declined (he is in Denver Oct 25â€“28). Waiting on their confirmation.
- **2026-10-19: team review fix.** The team found question text half above the white question box. Cause: our CSS set `float: none` on the question legend, which undid Bootstrap's fix, so browsers drew the legend across the fieldset border. Fixed in app.css (legend floats, full width; next element clears). Checked at desktop and phone width, incl. a 3-line question and a grid. **Package `publish/update-2026-10-19`** deployed by Bob 2026-10-19. Same day: the "Speakup" app pool identity changed from AgileAccess (an Agile-Ed account) to ApplicationPoolIdentity, with Read & execute for `IIS AppPool\Speakup` on `F:\inetpub\Speakup` (isolation from Agile-Ed; SurveyTaker needs no account rights: SQL login in web.config, no file writes). Legacy Speakup4Schools still runs as AgileAccess (left alone). The unused "SpeakupAdmin" pool (0 apps) can be deleted.
- **2026-10-19: "Other" rule (Speak Up team).** The Other text box shows only while Other is marked (CSS `:has`, no JavaScript); the server keeps Other text only when Other is marked (checkbox: alongside other ticks; radio: only when Other is the chosen answer, any other choice drops the text). Replaces the earlier "typed text counts as Other" rule. db/README.md updated; tests updated (36 pass); checked in the browser and in answersDaily. **Package `publish/update-2026-10-19-other`** deployed by Bob 2026-10-19.
  - **By Sat 10-24 (before Denver):** rotate the LinkKey and the SQL password; `stdoutLogEnabled="false"`.
  - **Morning of 10-29, before announcing:** test-row cleanup, keeping the real districts. (Never ran; done 2026-11-18 by marking instead, see below.)
- **Team text:** none received. The approved release can go live without it; text can follow as an update.
- **Day before go-live (prepare beforehand):**
  - Script to preview, then delete, test `users_surveys` rows (keep the out-of-season district's).
  - Rotate `Survey:LinkKey` (it appeared in a session log).
  - Rotate the `speakup_surveytaker` SQL password.
  - `stdoutLogEnabled="false"`.
- `update-2026-10-15` (Pkcs pin) **deployed and tested by Bob 2026-10-18** (test takes under org 25669, links /D/9M3Q, /S/DF36). Go-live email sent to the team the same day.

## 2026-10-15

- Pinned `System.Security.Cryptography.Pkcs` 10.0.13: Microsoft.Data.SqlClient 7.1.1 pulled 9.0.18, which has a high-severity advisory. That code reads signed CMS data, which SurveyTaker never does, so low real risk. **Package `publish/update-2026-10-15`** (no web.config/appsettings.Development.json) is built and NOT deployed; it's the deployed 10-14 build plus this fix. Deploy when convenient (stop the Speakup pool, copy, start).

## 2026-10-14

- Sponsor logos added to the full footer (intro, start, completion pages; not question pages, per the team's spec): AgileED, ClassDojo, Edmentum, edWeb.net, PowerSchool. Files in `wwwroot/img/sponsors` (PowerSchool SVG cropped to its drawing, checked for scripts); list and order in `Survey:Sponsors` settings. Each logo sits on a white tile for dark mode.
- **Update package `publish/update-2026-10-14`** (no web.config, no appsettings.Development.json) replaces update-2026-10-09: it contains the 10-09 changes (logo, completion page, theme) plus the sponsors. **Deployed by Bob 2026-10-15** (team had approved the 10-09 release; the logos were their main issue). Sam checking.
- Local preview: launch.json "surveytaker" now uses the publish folder as content root (the source folder as content root served empty static files).

## 2026-10-09

- Team feedback: pleased overall. Built and committed: the logo on every page (header at half size), a completion page matching their mockup, and a Light/Dark/Auto theme (dark palette is ours, WCAG-checked; swap in spec section 12 values when Bob sends them). Update package `publish/update-2026-10-09` (no web.config) is **built but NOT deployed**: waiting on the team's review.
- More text from the team expected next week. After that: SpeakupAdmin.

## Deployed (2026-10-08, night)

- **Live on speakup.tomorrow.org** (IIS site/pool "Speakup", No Managed Code, F:\inetpub\Speakup). Bob ran the smoke tests; Michelle and Sam test on 2026-10-09.
- Production DB: GetOrganizationForSurvey + GetSchoolsForSurvey created; login speakup_surveytaker created. Settings live in the server's web.config environment variables (not in git; built from `publish/`, which is gitignored).
- Follow-ups: change the speakup_surveytaker password if not done (it appeared in the session log); set stdoutLogEnabled="false"; clean up test rows (UseSurvey=0 or purge); SurveyBank titles still say "Speakup 2025"; Lawrence County (org 34245) admin password exposed in a session log, so reset it.
- To redeploy: `dotnet publish src/SurveyTaker.Web -c Release -o publish/update-YYYY-MM-DD`, delete that folder's web.config and appsettings.Development.json, then copy the folder: never a web.config (the server's has the secrets) or appsettings.Development.json. The first-install template is `publish/SurveyTaker/web.config.original` (renamed 2026-11-15 after SpeakupAdmin's server web.config was overwritten by copying a whole first-install folder). **Stop the "Speakup" app pool first** (only that pool), copy, then start it: app_offline.htm alone left a file locked (Bob, 2026-10-15).

## Status (2026-10-08, evening)

- Working: /S/{school}/{survey} and /S/{school} (type and survey pickers), /D/{district}[/{survey}] (school picker, then pickers, then confirm) â†’ intro â†’ group count â†’ one question per page (7 active types, Other fix, Back/resume, real progress) â†’ completion. 32 tests pass. Click-throughs passed: survey 578 (/S/), group survey 174 (583), and /D/ under the restricted login (586).
- Spanish: no active STUSPAN/FAMSPAN surveys in 2026-27 (all archived). Ask Michelle whether one is planned.
- Data: SurveyBank survey titles still say "Speakup 2025" (shown as the page heading). Staff to update.
- /Q/{survey} quick start built (placeholder org 73021 / school 252487, one question per page, maintenance check only, as in legacy). **Change from legacy:** a Start button creates the survey instead of the page load (2025-26 had 17,490 quick starts but 590 completions, which looks like link previews and bots creating rows). Bob to confirm. Also logs EntryPoint 'QUICKSTART'.
- Next: decide on SIDstart / LookupBuilding / Register; accessibility and mobile pass; old-vs-new row comparison; production DB setup (2 new procs + create-surveytaker-login.sql); IIS deploy to speakup.tomorrow.org.
- Security work on the legacy site lives in the speakup2026 repo, not here.

## Working with Bob

CTO, returning to hands-on .NET after a few years; explain new .NET Core concepts when they come up. Prefers plain-text questions over multiple-choice, light backgrounds, click-by-click UI steps where practical, minimal wasted effort (hard October date). Don't ask him for passwords in chat.
