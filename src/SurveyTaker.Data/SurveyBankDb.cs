using System.Data;
using Dapper;

namespace SurveyTaker.Data;

/// <summary>Read-only calls to stored procedures in the SurveyBank database.</summary>
public sealed class SurveyBankDb(SqlConnections connections)
{
    /// <summary>ChkSurveyId: returns the survey if it exists and is not archived, else null.</summary>
    public async Task<ActiveSurvey?> ChkSurveyIdAsync(int surveyId, CancellationToken ct = default)
    {
        await using var cn = await connections.OpenSurveyBankAsync(ct);
        return await cn.QuerySingleOrDefaultAsync<ActiveSurvey>(Proc("ChkSurveyId", new { surveyid = surveyId }, ct));
    }

    /// <summary>
    /// The survey picker's list (Sam, 2026-11-19): every active survey (archive = 0, the rule ChkSurveyId applies to a
    /// direct link) within the survey's own state/district targeting (include/Exclude, the same LIKE matching as the
    /// legacy GetSurveyListByTypeDist fallback). Replaces the default-deck procs; district custom lists are no longer
    /// used. Keep identical to SpeakupAdmin's SurveyLinkStore.ActiveSurveysSql, so staff links match the picker.
    /// </summary>
    public const string ActiveSurveysSql = """
        SELECT s.survey_id AS SurveyId, s.name AS Name, s.survey_type AS SurveyType, ISNULL(t.SurveyTypeName, s.survey_type) AS SurveyTypeName,
               CAST(ISNULL(s.GroupSurvey, 0) AS bit) AS GroupSurvey
        FROM surveys s
        LEFT JOIN SurveyType t ON t.SurveyTypeCode = s.survey_type
        WHERE s.archive = 0
          AND (   (s.include = 'ALL' AND (s.Exclude IS NULL OR (s.Exclude NOT LIKE '%' + @state + '%' AND s.Exclude NOT LIKE '%' + @org + '%')))
               OR (s.include <> 'ALL' AND (s.include LIKE '%' + @state + '%' OR s.include LIKE '%' + @org + '%')))
        ORDER BY ISNULL(t.SortOrder, 99), ISNULL(t.SurveyTypeName, s.survey_type), s.sort_order, s.name
        """;

    /// <summary>Active surveys offered to a district in a state, in type then survey order.</summary>
    public async Task<IReadOnlyList<SurveyListItem>> GetActiveSurveysAsync(int organizationId, string? state, CancellationToken ct = default)
    {
        await using var cn = await connections.OpenSurveyBankAsync(ct);
        return (await cn.QueryAsync<SurveyListItem>(new CommandDefinition(ActiveSurveysSql,
            new { state = string.IsNullOrWhiteSpace(state) ? "~" : state.Trim(), org = organizationId.ToString() }, cancellationToken: ct))).AsList();
    }

    // ---- Development surveys (SpeakupAdmin's Survey Building; only after the cutover adds surveys.Status) ----
    // Plain SELECTs on surveys (SurveyTaker's login already reads it for the pickers). Callers check the
    // Survey:DevelopmentSurveys setting first: before the cutover the Status column doesn't exist.

    /// <summary>The survey if it's in Development (Status 'D'), else null.</summary>
    public async Task<ActiveSurvey?> GetDevelopmentSurveyAsync(int surveyId, CancellationToken ct = default)
    {
        await using var cn = await connections.OpenSurveyBankAsync(ct);
        var row = await cn.QuerySingleOrDefaultAsync<(string? Name, string? SurveyType)?>(new CommandDefinition(
            "SELECT name, survey_type FROM surveys WHERE survey_id = @surveyId AND Status = 'D'", new { surveyId }, cancellationToken: ct));
        return row is { } r ? new ActiveSurvey(r.Name, r.SurveyType) { IsDevelopment = true } : null;
    }

    /// <summary>Every Development survey, by type and sort order.</summary>
    public async Task<IReadOnlyList<DevelopmentSurvey>> GetDevelopmentSurveysAsync(CancellationToken ct = default)
    {
        await using var cn = await connections.OpenSurveyBankAsync(ct);
        return (await cn.QueryAsync<DevelopmentSurvey>(new CommandDefinition(
            "SELECT survey_id AS SurveyId, name AS Name, survey_type AS SurveyType FROM surveys WHERE Status = 'D' ORDER BY survey_type, sort_order, name",
            cancellationToken: ct))).AsList();
    }

    /// <summary>GetSurveyDesc: survey header (name, type, intro, group flag), archived or not.</summary>
    public async Task<SurveyInfo?> GetSurveyDescAsync(int surveyId, CancellationToken ct = default)
    {
        await using var cn = await connections.OpenSurveyBankAsync(ct);
        return await cn.QuerySingleOrDefaultAsync<SurveyInfo>(Proc("GetSurveyDesc", new { surveyid = surveyId }, ct));
    }

    /// <summary>GetSurveyToTake: active questions (ordered by Question_Sort, sort_grid) and their active options.</summary>
    public async Task<SurveyDefinition> GetSurveyToTakeAsync(int surveyId, CancellationToken ct = default)
    {
        await using var cn = await connections.OpenSurveyBankAsync(ct);
        await using var grid = await cn.QueryMultipleAsync(Proc("GetSurveyToTake", new { survey = surveyId }, ct));
        var questions = (await grid.ReadAsync<SurveyQuestion>()).AsList();
        var options = (await grid.ReadAsync<SurveyOption>()).AsList();
        return new SurveyDefinition(questions, options);
    }

    /// <summary>
    /// GetSurveyToTake plus GetSurveyForks (forked questions): the survey's questions, its forks, and the alternative
    /// versions with their options. Before db/surveybank-forks.sql has run on a server the procedure doesn't exist,
    /// and the survey simply has no forks.
    /// </summary>
    public async Task<SurveyDefinition> GetSurveyWithForksAsync(int surveyId, CancellationToken ct = default)
    {
        var definition = await GetSurveyToTakeAsync(surveyId, ct);
        await using var cn = await connections.OpenSurveyBankAsync(ct);
        List<ForkRuleRow> rules;
        List<SurveyQuestion> alternatives;
        List<SurveyOption> altOptions;
        try
        {
            await using var grid = await cn.QueryMultipleAsync(Proc("GetSurveyForks", new { survey = surveyId }, ct));
            rules = (await grid.ReadAsync<ForkRuleRow>()).AsList();
            alternatives = (await grid.ReadAsync<SurveyQuestion>()).AsList();
            altOptions = (await grid.ReadAsync<SurveyOption>()).AsList();
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 2812)   // procedure not there yet
        {
            return definition;
        }
        if (rules.Count == 0) return definition;

        var inSurvey = definition.Questions.Select(q => q.QuestionId).ToHashSet();
        var forks = rules.GroupBy(r => (r.ForkId, r.DefaultQuestionId, r.WhenQuestionId))
            .Where(g => inSurvey.Contains(g.Key.DefaultQuestionId))
            .Select(g => new SurveyFork(g.Key.DefaultQuestionId, g.Key.WhenQuestionId,
                g.GroupBy(r => (r.RuleOrder, r.ShowQuestionId)).OrderBy(l => l.Key.RuleOrder)
                    .Select(l => new ForkLine(l.Key.ShowQuestionId, l.Select(r => r.OptionId).ToHashSet())).ToList()))
            .ToDictionary(f => f.DefaultQuestionId);
        return new SurveyDefinition(definition.Questions, [.. definition.Options, .. altOptions])
        {
            Forks = forks,
            Alternatives = alternatives.ToDictionary(q => q.QuestionId),
        };
    }

    private static CommandDefinition Proc(string name, object args, CancellationToken ct) =>
        new(name, args, commandType: CommandType.StoredProcedure, cancellationToken: ct);
}
