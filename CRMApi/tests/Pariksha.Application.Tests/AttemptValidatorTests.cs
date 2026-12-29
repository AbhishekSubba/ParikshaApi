using Pariksha.Application.Dtos;
using Pariksha.Application.Validators;
using Pariksha.Domain.Attempts;
using static Pariksha.Application.Tests.AttemptTestData;

namespace Pariksha.Application.Tests;

public sealed class AttemptValidatorTests
{
    private readonly SaveAnswersRequestValidator _save = new();
    private readonly SubmitAttemptRequestValidator _submit = new();
    private readonly StartAttemptRequestValidator _start = new();

    private static AttemptAnswerDto Good(int number = 1) => new()
    {
        QuestionId = QuestionId(number),
        SelectedKeys = ["A"],
        NumericText = string.Empty,
        Status = "answered",
        TimeSpentSeconds = 30,
    };

    private async Task<string[]> SaveErrorKeys(SaveAnswersRequest request)
    {
        var error = await _save.CheckAsync(request, CancellationToken.None);
        return error?.Details?.Keys.OrderBy(key => key).ToArray() ?? [];
    }

    [Fact]
    public async Task A_good_save_passes()
    {
        var request = new SaveAnswersRequest { Answers = [Good(1), Good(2)], TabSwitchCount = 3 };

        Assert.Empty(await SaveErrorKeys(request));
    }

    [Fact]
    public async Task An_empty_save_is_fine_it_may_carry_only_the_tab_count()
    {
        Assert.Empty(await SaveErrorKeys(new SaveAnswersRequest { Answers = [], TabSwitchCount = 1 }));
    }

    [Theory]
    [InlineData("A", true)]
    [InlineData("F", true)]
    [InlineData("G", false)]
    [InlineData("a", false)]
    [InlineData("", false)]
    [InlineData("AB", false)]
    public async Task Option_keys_must_be_A_to_F(string key, bool valid)
    {
        var answer = Good() with { SelectedKeys = [key] };

        var keys = await SaveErrorKeys(new SaveAnswersRequest { Answers = [answer] });

        Assert.Equal(valid, keys.Length == 0);
        if (!valid)
        {
            Assert.Contains("answers[0].selectedKeys", keys);
        }
    }

    [Fact]
    public async Task An_option_cannot_be_chosen_twice()
    {
        var keys = await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good() with { SelectedKeys = ["A", "A"] }] });

        Assert.Contains("answers[0].selectedKeys", keys);
    }

    [Fact]
    public async Task A_missing_list_of_keys_is_a_message_not_a_crash()
    {
        var keys = await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good() with { SelectedKeys = null! }] });

        Assert.Contains("answers[0].selectedKeys", keys);
    }

    [Fact]
    public async Task A_missing_list_of_answers_is_a_message_not_a_crash()
    {
        var keys = await SaveErrorKeys(new SaveAnswersRequest { Answers = null! });

        Assert.Contains("answers", keys);
    }

    [Fact]
    public async Task The_numeric_text_is_limited_to_forty_characters()
    {
        Assert.Empty(await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good() with { NumericText = new string('9', 40) }] }));

        var keys = await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good() with { NumericText = new string('9', 41) }] });
        Assert.Contains("answers[0].numericText", keys);
    }

    [Theory]
    [InlineData("not-visited", true)]
    [InlineData("answered-marked", true)]
    [InlineData("done", false)]
    [InlineData("", false)]
    public async Task The_status_must_be_one_of_the_five(string status, bool valid)
    {
        var keys = await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good() with { Status = status }] });

        Assert.Equal(valid, keys.Length == 0);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(86_400, true)]
    [InlineData(86_401, false)]
    [InlineData(-1, false)]
    public async Task Time_spent_is_from_zero_to_a_day(int seconds, bool valid)
    {
        var keys = await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good() with { TimeSpentSeconds = seconds }] });

        Assert.Equal(valid, keys.Length == 0);
    }

    [Fact]
    public async Task The_save_number_cannot_be_negative()
    {
        Assert.Empty(await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good() with { Seq = 0 }] }));
        Assert.Empty(await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good() with { Seq = null }] }));

        var keys = await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good() with { Seq = -1 }] });
        Assert.Contains("answers[0].seq", keys);
    }

    [Fact]
    public async Task A_question_can_be_sent_once_in_a_request()
    {
        var keys = await SaveErrorKeys(new SaveAnswersRequest { Answers = [Good(1), Good(1)] });

        Assert.Contains("answers", keys);
    }

    [Fact]
    public async Task A_request_has_a_limit_on_how_many_answers_it_may_carry()
    {
        var within = Enumerable.Range(1, AttemptLimits.MaxAnswersPerRequest)
            .Select(number => Good() with { QuestionId = Guid.CreateVersion7() })
            .ToList();
        var over = within.Append(Good() with { QuestionId = Guid.CreateVersion7() }).ToList();

        Assert.Empty(await SaveErrorKeys(new SaveAnswersRequest { Answers = within }));
        Assert.Contains("answers", await SaveErrorKeys(new SaveAnswersRequest { Answers = over }));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1_000, true)]
    [InlineData(1_001, false)]
    [InlineData(-1, false)]
    public async Task The_tab_switch_count_is_from_zero_to_a_thousand(int count, bool valid)
    {
        var keys = await SaveErrorKeys(new SaveAnswersRequest { TabSwitchCount = count });

        Assert.Equal(valid, keys.Length == 0);
    }

    [Theory]
    [InlineData("student", true)]
    [InlineData("timeout", true)]
    [InlineData("tab-limit", true)]
    [InlineData("tab_limit", false)]
    [InlineData("", false)]
    public async Task A_submit_needs_one_of_the_three_reasons(string reason, bool valid)
    {
        var error = await _submit.CheckAsync(new SubmitAttemptRequest { Reason = reason, Answers = [Good()] }, CancellationToken.None);

        Assert.Equal(valid, error is null);
    }

    [Fact]
    public async Task A_submit_checks_its_answers_like_a_save_does()
    {
        var error = await _submit.CheckAsync(
            new SubmitAttemptRequest { Answers = [Good() with { SelectedKeys = ["Q"] }] },
            CancellationToken.None);

        Assert.NotNull(error);
        Assert.Contains("answers[0].selectedKeys", error!.Details!.Keys);
    }

    [Theory]
    [InlineData("en", true)]
    [InlineData("hi", true)]
    [InlineData("fr", false)]
    [InlineData("", false)]
    public async Task A_start_needs_english_or_hindi(string language, bool valid)
    {
        var error = await _start.CheckAsync(new StartAttemptRequest { Language = language }, CancellationToken.None);

        Assert.Equal(valid, error is null);
    }
}
