using SurveyTaker.Data;
using SurveyTaker.Web.Services;

namespace SurveyTaker.Tests;

/// <summary>
/// Forked questions (Sam's storyboard, Bob 2026-12-07). Grade question 6 (check all that apply) decides which version
/// of question 10 is shown: (1) All grades → 6-12; (2) PreK, K, 1, 2 → K-2; (3) 3, 4, 5 → 3-5; otherwise → 6-12.
/// </summary>
public class SurveyForkTests
{
    // Question 6's choices
    private const int PreK = 1, K = 2, G1 = 3, G2 = 4, G3 = 5, G4 = 6, G5 = 7, G6 = 8, G8 = 9, G12 = 10, All = 11;
    // Question 10's versions: 612 is the default (in SurveyQuestions); K2 and G35 are alternatives
    private const int Q6 = 600, V612 = 1000, VK2 = 1001, V35 = 1002, Q9 = 900, Q11 = 1100;

    private static readonly SurveyFork Fork = new(V612, Q6,
    [
        new ForkLine(V612, new HashSet<int> { All }),
        new ForkLine(VK2, new HashSet<int> { PreK, K, G1, G2 }),
        new ForkLine(V35, new HashSet<int> { G3, G4, G5 }),
    ]);

    // Sam's test cases (page 4): which choices are ticked on question 6 → which version of question 10.
    [Theory]
    [InlineData(new[] { K }, VK2)]                       // K only
    [InlineData(new[] { PreK }, VK2)]                    // PreK counts as K-2
    [InlineData(new[] { G1, G2 }, VK2)]
    [InlineData(new[] { G4 }, V35)]
    [InlineData(new[] { G3, G5 }, V35)]
    [InlineData(new[] { G8 }, V612)]                     // no line matches → otherwise
    [InlineData(new[] { G6, G12 }, V612)]
    [InlineData(new[] { G2, G4 }, VK2)]                  // spans K-2 and 3-5: first line that matches wins
    [InlineData(new[] { G4, G8 }, V35)]                  // spans 3-5 and 6-12
    [InlineData(new int[0], V612)]                       // nothing ticked (decision 4: otherwise)
    [InlineData(new[] { K, G4, All }, V612)]             // All grades overrides
    public void PickVersion_FollowsTheRuleLinesInOrder(int[] ticked, int expected) =>
        Assert.Equal(expected, SurveyRules.PickVersion(Fork, ticked));

    private static SurveyDefinition Definition() =>
        new([Q(Q6, 1), Q(Q9, 2), Q(V612, 3), Q(Q11, 4)], [])
        {
            Forks = new Dictionary<int, SurveyFork> { [V612] = Fork },
            Alternatives = new Dictionary<int, SurveyQuestion> { [VK2] = Q(VK2, 3), [V35] = Q(V35, 3) },
        };

    private static SurveyQuestion Q(int id, int sort) => new() { QuestionId = id, QuestionSort = sort, QuestionType = "radio" };

    private static SurveyContext Context()
    {
        var def = Definition();
        return new SurveyContext
        {
            Taken = new TakenSurvey(),
            Survey = new SurveyInfo(),
            Definition = def,
            Pages = SurveyRules.AssignPages(def.Questions, 1),
            OptionsByQuestion = def.Options.ToLookup(o => o.QuestionId),
        };
    }

    [Fact]
    public void Page_ShowsTheVersionPickedFromSavedAnswers_WithTheSameNumberOfPages()
    {
        var ctx = Context();
        Assert.Equal(4, ctx.TotalPages);
        Assert.Equal(V612, ctx.ItemsOnPage(3).Single().First.QuestionId);                                     // not answered yet
        Assert.Equal(VK2, ctx.ItemsOnPage(3, [new Answer(Q6, K, null)]).Single().First.QuestionId);
        Assert.Equal(V35, ctx.ItemsOnPage(3, [new Answer(Q6, G4, null), new Answer(Q6, G8, null)]).Single().First.QuestionId);
        Assert.Equal(Q11, ctx.ItemsOnPage(4, [new Answer(Q6, K, null)]).Single().First.QuestionId);           // back on the main line
        Assert.True(ctx.DecidesFork(ctx.ItemsOnPage(1)));
        Assert.False(ctx.DecidesFork(ctx.ItemsOnPage(2)));
    }

    [Fact]
    public void ChangingTheDecidingAnswer_ClearsTheVersionNoLongerShown()
    {
        // Sam's case 11: answered K on Q6 and the K-2 version of Q10, went back and changed Q6 to 4th grade.
        var def = Definition();
        Assert.Equal([VK2], SurveyRules.StaleVersionAnswers(def, [new Answer(Q6, G4, null), new Answer(VK2, 50, null), new Answer(Q11, 70, null)]));
        // Still K-2: nothing cleared.
        Assert.Empty(SurveyRules.StaleVersionAnswers(def, [new Answer(Q6, K, null), new Answer(VK2, 50, null)]));
        // Deciding answer cleared (blank): the default applies, so the K-2 answer goes.
        Assert.Equal([VK2], SurveyRules.StaleVersionAnswers(def, [new Answer(VK2, 50, null)]));
    }
}
