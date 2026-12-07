namespace SurveyTaker.Data;

// Shapes returned by the stored procedures. Property names match the column names
// (Dapper matches case-insensitively and with underscores removed). Procs that SELECT *
// map to classes with init properties, so added table columns don't break materialization.

/// <summary>Row from Speakup.dbo.Maintenance (GetMaintenanceDate).</summary>
public sealed class MaintenanceWindow
{
    public string? Site { get; init; }
    public DateTime? MaintenanceStart { get; init; }
    public DateTime? MaintenanceEnd { get; init; }
}

/// <summary>Row from Speakup.dbo.SurveyDates (GetSurveyDates).</summary>
public sealed class SurveyDates
{
    public string? Site { get; init; }
    public DateTime? RegistrationDate { get; init; }
    public DateTime? OpenDate { get; init; }
    public DateTime? CloseDate { get; init; }
    public DateTime? DistrictCloseDate { get; init; }
    public DateTime? ReportDate { get; init; }
    public DateTime? QuestionFrozenDate { get; init; }
}

/// <summary>Row from Speakup.dbo.DistrictOpenClose (GetDistrictOpenClose).</summary>
public sealed class DistrictOpenClose
{
    public int OrganizationId { get; init; }
    public DateTime? OpenDate { get; init; }
    public DateTime? CloseDate { get; init; }
    public bool? SurveyStatus { get; init; }
    public string? ClosedMessage { get; init; }
}

/// <summary>First result set of GetOrganizationInfo; only the columns the survey taker uses.</summary>
public sealed class OrganizationInfo
{
    public int OrganizationId { get; init; }
    public string? LinkCode { get; init; }
    public string? OrgName { get; init; }
    public string? MailCity { get; init; }
    public string? MailState { get; init; }
    public string? SurveyDeckCode { get; init; }
    public string? Status { get; init; }
}

/// <summary>School found by link code (legacy SchoolStart inline query on Registrations).</summary>
public sealed class SchoolRegistration
{
    public int? OrganizationId { get; init; }
    public int RegistrationId { get; init; }
    public string? RegistrantName { get; init; }
    public string? MailState { get; init; }
}

/// <summary>A school in the /D/ school picker (GetSchoolsForSurvey).</summary>
public sealed class SchoolItem
{
    public int RegistrationId { get; init; }
    public string? RegistrantName { get; init; }
    public string? RegistrantType { get; init; }
}

/// <summary>A survey type in the picker (GetSurveyTypesDist).</summary>
public sealed class SurveyTypeItem
{
    public string SurveyType { get; init; } = "";
    public string? SurveyTypeName { get; init; }
}

/// <summary>A survey in the picker (GetSurveyListByTypeDist).</summary>
public sealed class SurveyListItem
{
    public int SurveyId { get; init; }
    public string? Name { get; init; }
    public string? SurveyType { get; init; }
    public bool GroupSurvey { get; init; }
}

/// <summary>Survey header from SurveyBank.dbo.surveys (GetSurveyDesc).</summary>
public sealed class SurveyInfo
{
    public int SurveyId { get; init; }
    public int? RelatedSurveyId { get; init; }
    public string? Title { get; init; }
    public string? Name { get; init; }
    public int? TotalQuestions { get; init; }
    public string? SurveyType { get; init; }
    public bool GroupSurvey { get; init; }
    public string? Intro { get; init; }
    public string? Outro { get; init; }
    public bool? Archive { get; init; }
}

/// <summary>Result of ChkSurveyId: present only when the survey exists and is not archived.</summary>
public sealed record ActiveSurvey(string? Name, string? SurveyType)
{
    /// <summary>A Development survey (SurveyBank surveys.Status = 'D'): only the test organization may take it; its takes don't count.</summary>
    public bool IsDevelopment { get; init; }
}

/// <summary>A Development survey, for the test organization's picker.</summary>
public sealed record DevelopmentSurvey(int SurveyId, string? Name, string? SurveyType);

/// <summary>First result set of GetSurveyToTake: one row per question (grid rows are separate questions sharing QuesGrid).</summary>
public sealed class SurveyQuestion
{
    public int QuestionId { get; init; }
    public int Reference { get; init; }
    public int Version { get; init; }
    public string? QuestionText { get; init; }
    public string? QuestionType { get; init; }
    public bool GroupQuestion { get; init; }
    public bool Required { get; init; }
    public string? QuesGrid { get; init; }
    public int? SortGrid { get; init; }
    public string? GridAnswerType { get; init; }
    public int? LikertScale { get; init; }
    public string? QuestionGridHeader { get; init; }
    public int QuestionSort { get; init; }
}

/// <summary>Second result set of GetSurveyToTake: one row per option.</summary>
public sealed class SurveyOption
{
    public int OptionId { get; init; }
    public int? RelatedOptionId { get; init; }
    public int QuestionId { get; init; }
    public string? OptionText { get; init; }
    public string? FilterGroup { get; init; }
    public int? OptionSort { get; init; }
}

public sealed record SurveyDefinition(IReadOnlyList<SurveyQuestion> Questions, IReadOnlyList<SurveyOption> Options)
{
    /// <summary>Forked positions (GetSurveyForks), keyed by the default version's question id. Empty for most surveys.</summary>
    public IReadOnlyDictionary<int, SurveyFork> Forks { get; init; } = new Dictionary<int, SurveyFork>();
    /// <summary>The alternative versions' question rows (not in <see cref="Questions"/>), by question id.</summary>
    public IReadOnlyDictionary<int, SurveyQuestion> Alternatives { get; init; } = new Dictionary<int, SurveyQuestion>();
}

/// <summary>One line of a fork's rule: if the deciding question's answer includes any of these choices, show this version.</summary>
public sealed record ForkLine(int ShowQuestionId, IReadOnlySet<int> OptionIds);

/// <summary>
/// A forked position (SpeakupAdmin "Show a different version based on an earlier answer"; Sam's storyboard, Bob 2026-12-07):
/// the default version is the question in the survey; lines are checked in order and the first match wins.
/// </summary>
public sealed record SurveyFork(int DefaultQuestionId, int WhenQuestionId, IReadOnlyList<ForkLine> Lines)
{
    /// <summary>Every version this position can show (the default first).</summary>
    public IEnumerable<int> Members => Lines.Select(l => l.ShowQuestionId).Prepend(DefaultQuestionId).Distinct();
}

/// <summary>A row of GetSurveyForks' first result set.</summary>
public sealed record ForkRuleRow(int ForkId, int DefaultQuestionId, int WhenQuestionId, int RuleOrder, int ShowQuestionId, int OptionId);

/// <summary>Row from Speakup.dbo.users_surveys (GetRestartInfo).</summary>
public sealed class TakenSurvey
{
    public int TakenSurveyId { get; init; }
    public int? SurveyId { get; init; }
    public int? RelatedSurveyId { get; init; }
    public string? SurveyName { get; init; }
    public string? SurveyTitle { get; init; }
    public string? SurveyType { get; init; }
    public int StartQuesOffset { get; init; }
    public int QuesCompleted { get; init; }
    public int QuesPerPage { get; init; }
    public int? SurveyPage { get; init; }
    public int? OrganizationId { get; init; }
    public int? RegistrationId { get; init; }
    public int? K2GrpCnt { get; init; }
    public DateTime? TimeEntered { get; init; }
    public DateTime? LastUpdate { get; init; }
    public string? Completed { get; init; }

    public bool IsCompleted => string.Equals(Completed, "YES", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Row from answersDaily (RetrievePartialSurvey) or a row to save (SaveAnswer).</summary>
public sealed record Answer(int QuestionId, int? OptionId, string? OptionValue);

/// <summary>One SpeakupLog row (LogEntryEnhanced). EntryType: DEBUG, ERROR, STATUS, LOG, ...</summary>
public sealed record LogEntry(
    string PageFile,
    string Method,
    string EntryType,
    string? Ip = null,
    string? Referer = null,
    string? UserAgent = null,
    string? ValueName = null,
    string? Value = null,
    string? EntryText = null);

/// <summary>Parameters for StartNewSurvey.</summary>
public sealed record NewSurvey(
    int SurveyId,
    int OrganizationId,
    int RegistrationId,
    string SurveyName,
    string SurveyTitle,
    string SurveyType,
    int QuesPerPage,
    string Ip);
