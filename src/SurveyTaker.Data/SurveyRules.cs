namespace SurveyTaker.Data;

/// <summary>Rules ported from the legacy SpeakupQuestions page that must behave identically.</summary>
public static class SurveyRules
{
    /// <summary>
    /// Assigns a page number to each question, exactly as legacy LoadSurvey did. Pages are ranges of
    /// Question_Sort values, not counts of questions: page 1 holds sorts below 1 + quesPerPage, and each
    /// time a sort reaches the next boundary a new page starts and the boundary moves up by quesPerPage.
    /// Grid sub-rows share a Question_Sort, so they always land on the same page. Questions must be in
    /// GetSurveyToTake order (Question_Sort, sort_grid).
    /// </summary>
    public static int[] AssignPages(IReadOnlyList<SurveyQuestion> questions, int quesPerPage)
    {
        if (quesPerPage < 1)
            throw new ArgumentOutOfRangeException(nameof(quesPerPage), quesPerPage, "Must be at least 1.");

        var pages = new int[questions.Count];
        var page = 1;
        var nextPage = 1 + quesPerPage;
        for (var i = 0; i < questions.Count; i++)
        {
            if (questions[i].QuestionSort >= nextPage)
            {
                page++;
                nextPage += quesPerPage;
            }
            pages[i] = page;
        }
        return pages;
    }

    /// <summary>
    /// Number of question rows on pages before <paramref name="page"/>. Sent to UpdateSurveyProgress as both
    /// quesoffset and quescompleted (Bob, 2026-10-08: record real progress — legacy always sent 0).
    /// Counts rows the same way MarkSurveyCompleted does, so a finished survey ends at the total.
    /// </summary>
    public static int QuestionsBeforePage(int[] pages, int page) => pages.Count(p => p < page);

    /// <summary>
    /// Which version a forked position shows, from the saved answer to the deciding question: the first line whose
    /// choices include any of the chosen ones; otherwise (no match, or not answered) the default version
    /// (Bob, 2026-12-07: "otherwise" covers an unanswered deciding question).
    /// </summary>
    public static int PickVersion(SurveyFork fork, IEnumerable<int> chosenOptionIds)
    {
        var chosen = chosenOptionIds.ToHashSet();
        return fork.Lines.FirstOrDefault(l => l.OptionIds.Overlaps(chosen))?.ShowQuestionId ?? fork.DefaultQuestionId;
    }

    /// <summary>
    /// After answers change: answers saved for versions of a forked position that the rule no longer picks (the
    /// respondent went Back and changed the deciding answer). These are cleared, as for any changed answer (Sam's test
    /// case 11; Bob 2026-12-07).
    /// </summary>
    public static IEnumerable<int> StaleVersionAnswers(SurveyDefinition definition, IReadOnlyCollection<Answer> answers)
    {
        var answered = answers.Select(a => a.QuestionId).ToHashSet();
        foreach (var fork in definition.Forks.Values)
        {
            var shown = PickVersion(fork, answers.Where(a => a.QuestionId == fork.WhenQuestionId && a.OptionId is not null).Select(a => a.OptionId!.Value));
            foreach (var other in fork.Members.Where(id => id != shown && answered.Contains(id)))
                yield return other;
        }
    }

    /// <summary>
    /// The "Other" option of a question, matched as in the legacy interim fix (commit a994e51, 2026-09-27):
    /// option text, trimmed and upper-cased, starts with OTHER or OTR. Options are scanned in proc order and the
    /// last match wins. Null when no option matches.
    /// </summary>
    public static int? FindOtherOptionId(IEnumerable<SurveyOption> optionsForQuestion)
    {
        int? otherId = null;
        foreach (var o in optionsForQuestion)
        {
            var t = (o.OptionText ?? "").Trim().ToUpperInvariant();
            if (t.StartsWith("OTHER", StringComparison.Ordinal) || t.StartsWith("OTR", StringComparison.Ordinal))
                otherId = o.OptionId;
        }
        return otherId;
    }
}
