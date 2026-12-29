using Pariksha.Application.Dtos;
using Pariksha.Application.Validators;
using Pariksha.Domain.Assessment;

namespace Pariksha.Application.Tests;

public sealed class TestDraftValidatorTests
{
    private readonly TestDraftValidator _validator = new();

    private static TestDraftDto Valid() => new()
    {
        Name = "JEE Main Full Test 1",
        Exam = "jee-main",
        DurationMinutes = 180,
        Languages = ["en", "hi"],
        Sections =
        [
            new BuilderSectionDto { Id = "a", Name = "Physics", Subject = "Physics", QuestionCount = 25 },
        ],
    };

    private IReadOnlyList<string> Problems(TestDraftDto draft) =>
        _validator.Validate(draft).Errors.Select(error => error.PropertyName).Distinct().ToList();

    [Fact]
    public void A_complete_draft_passes()
    {
        Assert.Empty(Problems(Valid()));
    }

    [Fact]
    public void A_draft_with_nothing_in_it_yet_passes_except_for_the_things_that_cannot_be_empty()
    {
        var problems = Problems(new TestDraftDto { Name = "Idea", Exam = "neet-ug", DurationMinutes = 1 });

        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    public void The_name_needs_three_characters(string name)
    {
        Assert.Contains("Name", Problems(Valid() with { Name = name }));
    }

    [Fact]
    public void The_name_cannot_be_longer_than_the_limit()
    {
        Assert.Contains("Name", Problems(Valid() with { Name = new string('x', TestLimits.MaxNameLength + 1) }));
        Assert.DoesNotContain("Name", Problems(Valid() with { Name = new string('x', TestLimits.MaxNameLength) }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("gate-cse")]
    public void The_exam_must_be_one_of_the_six(string exam)
    {
        Assert.Contains("Exam", Problems(Valid() with { Exam = exam }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(601)]
    public void The_duration_must_be_from_one_to_six_hundred_minutes(int minutes)
    {
        Assert.Contains("DurationMinutes", Problems(Valid() with { DurationMinutes = minutes }));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(600)]
    public void The_edges_of_the_duration_are_allowed(int minutes)
    {
        Assert.DoesNotContain("DurationMinutes", Problems(Valid() with { DurationMinutes = minutes }));
    }

    [Fact]
    public void Only_english_and_hindi_are_languages_and_each_is_listed_once()
    {
        Assert.Contains("Languages", Problems(Valid() with { Languages = ["en", "fr"] }));
        Assert.Contains("Languages", Problems(Valid() with { Languages = ["en", "en"] }));
        Assert.DoesNotContain("Languages", Problems(Valid() with { Languages = [] }));
    }

    [Fact]
    public void The_timing_mode_is_overall_or_sectional()
    {
        Assert.Contains("TimingMode", Problems(Valid() with { TimingMode = "per-question" }));
        Assert.DoesNotContain("TimingMode", Problems(Valid() with { TimingMode = "sectional" }));
    }

    [Fact]
    public void The_tab_switch_limit_is_from_zero_to_twenty()
    {
        Assert.Contains("Rules.TabSwitchLimit", Problems(Valid() with { Rules = new TestRulesDto { TabSwitchLimit = 21 } }));
        Assert.Contains("Rules.TabSwitchLimit", Problems(Valid() with { Rules = new TestRulesDto { TabSwitchLimit = -1 } }));
        Assert.DoesNotContain("Rules.TabSwitchLimit", Problems(Valid() with { Rules = new TestRulesDto { TabSwitchLimit = 0 } }));
    }

    [Fact]
    public void A_test_has_at_most_twelve_sections()
    {
        var thirteen = Enumerable.Range(1, TestLimits.MaxSections + 1)
            .Select(number => new BuilderSectionDto { Id = $"s{number}", Name = $"Section {number}", Subject = "Physics", QuestionCount = 1 })
            .ToList();

        Assert.Contains("Sections", Problems(Valid() with { Sections = thirteen }));
    }

    [Fact]
    public void A_section_needs_a_name_a_subject_and_one_to_three_hundred_questions()
    {
        var section = new BuilderSectionDto { Id = "a", Name = "", Subject = "", QuestionCount = 0 };

        var problems = Problems(Valid() with { Sections = [section] });

        Assert.Contains("Sections[0].Name", problems);
        Assert.Contains("Sections[0].Subject", problems);
        Assert.Contains("Sections[0].QuestionCount", problems);
        Assert.Contains(
            "Sections[0].QuestionCount",
            Problems(Valid() with { Sections = [section with { Name = "P", Subject = "P", QuestionCount = TestLimits.MaxQuestionsPerSection + 1 }] }));
    }

    [Fact]
    public void A_section_time_limit_is_from_one_to_six_hundred_minutes()
    {
        var section = Valid().Sections[0];

        Assert.Contains("Sections[0].DurationMinutes", Problems(Valid() with { Sections = [section with { DurationMinutes = 0 }] }));
        Assert.DoesNotContain("Sections[0].DurationMinutes", Problems(Valid() with { Sections = [section with { DurationMinutes = 60 }] }));
    }

    [Fact]
    public void A_question_may_be_in_a_test_only_once()
    {
        var question = Guid.CreateVersion7();
        var first = Valid().Sections[0] with { QuestionIds = [question] };
        var second = first with { Id = "b", Name = "Chemistry", Subject = "Chemistry" };

        Assert.Contains("Sections", Problems(Valid() with { Sections = [first, second] }));
    }

    [Fact]
    public void An_optional_value_is_checked_only_when_it_is_given()
    {
        Assert.Empty(Problems(Valid() with { Kind = null, AccessMode = null, MaxAttempts = null, ResultsPolicy = null, BatchIds = null }));

        Assert.Contains("Kind", Problems(Valid() with { Kind = "mini" }));
        Assert.Contains("AccessMode", Problems(Valid() with { AccessMode = "private" }));
        Assert.Contains("MaxAttempts", Problems(Valid() with { MaxAttempts = 0 }));
        Assert.Contains("MaxAttempts", Problems(Valid() with { MaxAttempts = TestLimits.MaxAttempts + 1 }));
        Assert.Contains("ResultsPolicy", Problems(Valid() with { ResultsPolicy = "never" }));
    }

    [Fact]
    public void At_most_fifty_batches_can_be_chosen()
    {
        var many = Enumerable.Range(0, TestLimits.MaxBatchIds + 1).Select(_ => Guid.CreateVersion7()).ToList();

        Assert.Contains("BatchIds", Problems(Valid() with { BatchIds = many }));
    }
}

public sealed class TestListQueryValidatorTests
{
    private readonly TestListQueryValidator _validator = new();

    private bool IsValid(TestListQuery query) => _validator.Validate(query).IsValid;

    [Fact]
    public void An_empty_query_is_valid()
    {
        Assert.True(IsValid(new TestListQuery()));
    }

    [Theory]
    [InlineData("all")]
    [InlineData("draft")]
    [InlineData("scheduled")]
    [InlineData("live")]
    [InlineData("ended")]
    [InlineData("")]
    public void Every_status_the_screen_offers_is_valid(string status)
    {
        Assert.True(IsValid(new TestListQuery { Status = status }));
    }

    [Theory]
    [InlineData("closed")]
    [InlineData("archived")]
    [InlineData("LIVE")]
    public void Any_other_status_is_not(string status)
    {
        Assert.False(IsValid(new TestListQuery { Status = status }));
    }

    [Fact]
    public void The_series_is_an_id_or_all()
    {
        Assert.True(IsValid(new TestListQuery { SeriesId = "all" }));
        Assert.True(IsValid(new TestListQuery { SeriesId = Guid.NewGuid().ToString() }));
        Assert.False(IsValid(new TestListQuery { SeriesId = "jee-main" }));
    }

    [Theory]
    [InlineData(0, 10, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    [InlineData(1, 100, true)]
    [InlineData(7, 1, true)]
    public void The_page_starts_at_one_and_the_size_is_one_to_a_hundred(int page, int size, bool valid)
    {
        Assert.Equal(valid, IsValid(new TestListQuery { Page = page, PageSize = size }));
    }

    [Fact]
    public void A_very_long_search_is_refused()
    {
        Assert.False(IsValid(new TestListQuery { Search = new string('a', 201) }));
        Assert.True(IsValid(new TestListQuery { Search = new string('a', 200) }));
    }
}
