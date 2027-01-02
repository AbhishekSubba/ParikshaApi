using Pariksha.Domain.Assessment;
using Pariksha.Domain.Content;

namespace Pariksha.Domain.Tests;

public class ExamPatternTests
{
    [Theory]
    [InlineData("jee-main", 75, 300, 3)]
    [InlineData("jee-advanced", 54, 198, 3)]
    [InlineData("neet-ug", 180, 720, 4)]
    [InlineData("upsc-prelims", 100, 200, 1)]
    [InlineData("ssc-cgl", 100, 200, 4)]
    [InlineData("bank-po", 100, 100, 3)]
    [InlineData("ssc-chsl", 100, 200, 4)]
    [InlineData("bank-clerk", 100, 100, 3)]
    [InlineData("rrb-ntpc", 100, 100, 3)]
    public void Each_pattern_adds_up(string code, int questions, decimal marks, int sections)
    {
        var pattern = ExamPatterns.Find(code);

        Assert.NotNull(pattern);
        Assert.Equal(questions, pattern.TotalQuestions);
        Assert.Equal(marks, pattern.TotalMarks);
        Assert.Equal(sections, pattern.Sections.Count);
        Assert.Equal(questions, pattern.Sections.Sum(section => section.QuestionCount));
    }

    [Fact]
    public void There_are_nine_patterns_and_unknown_codes_are_not_found()
    {
        Assert.Equal(9, ExamPatterns.All.Count);
        Assert.Null(ExamPatterns.Find("gate-cs"));
        Assert.Null(ExamPatterns.Find(null));
        Assert.False(ExamPatterns.IsKnown("JEE-MAIN"));
    }

    [Fact]
    public void Only_the_bank_papers_are_timed_by_section_and_every_section_has_its_time()
    {
        var timed = ExamPatterns.All.Where(pattern => pattern.TimingMode == TimingModes.Sectional).ToList();

        Assert.Equal(new[] { "bank-po", "bank-clerk" }, timed.Select(pattern => pattern.Code).ToArray());
        Assert.All(timed.SelectMany(pattern => pattern.Sections), section => Assert.Equal(20, section.DurationMinutes));
        Assert.All(ExamPatterns.All.Where(pattern => pattern.TimingMode == TimingModes.Overall),
            pattern => Assert.All(pattern.Sections, section => Assert.Null(section.DurationMinutes)));
    }

    [Theory]
    [InlineData("General Intelligence and Reasoning", "Reasoning")]
    [InlineData("Reasoning Ability", "Reasoning")]
    [InlineData("General Awareness", "General awareness")]
    [InlineData("Quantitative Aptitude", "Quantitative aptitude")]
    [InlineData("English Comprehension", "English")]
    [InlineData("English Language", "English")]
    [InlineData("Physics", "Physics")]
    [InlineData("  Botany ", "Botany")]
    public void A_section_name_maps_to_the_bank_subject(string sectionName, string subject)
    {
        Assert.Equal(subject, ExamPatterns.BankSubjectFor(sectionName));
    }

    [Fact]
    public void Section_subjects_follow_the_bank_names_and_upsc_takes_any_subject()
    {
        var ssc = ExamPatterns.Find("ssc-cgl")!;
        Assert.Equal(new[] { "Reasoning", "General awareness", "Quantitative aptitude", "English" }, ssc.Sections.Select(section => section.Subject).ToArray());

        var upsc = ExamPatterns.Find("upsc-prelims")!;
        Assert.Equal(ExamPatterns.GeneralStudies, upsc.Sections[0].Subject);
    }

    [Theory]
    [InlineData("Physics", "Physics", true)]
    [InlineData("physics", "Physics", true)]
    [InlineData("Physics", "Chemistry", false)]
    [InlineData("General Studies", "History", true)]
    [InlineData("General Studies", "Polity", true)]
    public void A_section_takes_its_own_subject_and_general_studies_takes_all(string section, string question, bool accepted)
    {
        Assert.Equal(accepted, ExamPatterns.SectionAccepts(section, question));
    }

    [Theory]
    [InlineData("jee-main", "single", 4, 1)]
    [InlineData("jee-main", "numerical", 4, 1)]
    [InlineData("jee-advanced", "single", 3, 1)]
    [InlineData("jee-advanced", "multiple", 4, 2)]
    [InlineData("jee-advanced", "numerical", 4, 0)]
    [InlineData("neet-ug", "single", 4, 1)]
    [InlineData("upsc-prelims", "single", 2, 0.67)]
    [InlineData("ssc-cgl", "single", 2, 0.5)]
    [InlineData("bank-po", "single", 1, 0.25)]
    public void Marking_follows_the_pattern(string code, string type, double correct, double lost)
    {
        var marking = ExamPatterns.Find(code)!.MarkingFor(type);

        Assert.Equal((decimal)correct, marking.Correct);
        Assert.Equal((decimal)lost, marking.Lost);
    }

    [Fact]
    public void Only_jee_advanced_gives_partial_marks()
    {
        Assert.Equal(1m, ExamPatterns.Find("jee-advanced")!.MarkingFor(QuestionTypes.Multiple).PartialPerOption);
        Assert.All(
            ExamPatterns.All.Where(pattern => pattern.Code != "jee-advanced"),
            pattern => Assert.All(pattern.Marking.Values, marking => Assert.Null(marking.PartialPerOption)));
    }

    [Fact]
    public void A_passage_question_is_marked_like_a_single_one()
    {
        var pattern = ExamPatterns.Find("neet-ug")!;

        Assert.Equal(pattern.MarkingFor(QuestionTypes.Single), pattern.MarkingFor(QuestionTypes.Passage));
    }

    [Fact]
    public void A_type_the_paper_does_not_use_falls_back_to_the_family_default()
    {
        // NEET has no numerical questions in its pattern. The family default is +4 and no negative marking.
        var marking = ExamPatterns.Find("neet-ug")!.MarkingFor(QuestionTypes.Numerical);

        Assert.Equal(new MarkingPattern(4, 0), marking);
    }

    [Theory]
    [InlineData("jee-main", 75, 300)]
    [InlineData("jee-main", 25, 100)]
    [InlineData("jee-main", 0, 0)]
    [InlineData("neet-ug", 45, 180)]
    [InlineData("upsc-prelims", 33, 66)]
    [InlineData("jee-advanced", 18, 66)]
    [InlineData("bank-po", 35, 35)]
    public void Marks_for_places_still_open_keep_the_papers_ratio(string code, int questions, decimal marks)
    {
        var pattern = ExamPatterns.Find(code)!;

        Assert.Equal(marks, Math.Round(SectionMarking.MarksFor(pattern, questions, [], SectionMarking.Rules(pattern, null, [], [])), 2));
    }
}

public class TestKindClassifierTests
{
    private static readonly ExamPattern JeeMain = ExamPatterns.Find("jee-main")!;

    private static SectionShape[] FullPaper() =>
        [new("Physics", 25), new("Chemistry", 25), new("Mathematics", 25)];

    [Fact]
    public void Every_section_of_the_paper_is_a_full_test()
    {
        Assert.Equal(TestKinds.Full, TestKindClassifier.Classify(JeeMain, FullPaper()));
    }

    [Fact]
    public void Section_names_are_matched_without_regard_to_case_or_spaces()
    {
        SectionShape[] sections = [new(" physics", 25), new("CHEMISTRY ", 25), new("Mathematics", 25)];

        Assert.Equal(TestKinds.Full, TestKindClassifier.Classify(JeeMain, sections));
    }

    [Fact]
    public void A_full_test_stays_full_when_the_counts_were_changed()
    {
        SectionShape[] sections = [new("Physics", 10), new("Chemistry", 10), new("Mathematics", 10)];

        Assert.Equal(TestKinds.Full, TestKindClassifier.Classify(JeeMain, sections));
    }

    [Fact]
    public void A_paper_that_splits_every_subject_into_sections_is_a_full_test()
    {
        var paper = PaperTemplates.All.Single(template => template.Code == "jee-advanced-2018-1");
        var sections = paper.Sections.Select(section => new SectionShape(section.Name, section.QuestionCount, section.Subject)).ToList();
        var advanced = ExamPatterns.Find("jee-advanced")!;

        Assert.Equal(TestKinds.Full, TestKindClassifier.Classify(advanced, sections));
        Assert.Equal(TestKinds.Sectional, TestKindClassifier.Classify(advanced, sections.Where(section => section.Subject == "Physics").ToList()));
    }

    [Fact]
    public void One_whole_section_is_a_sectional_test()
    {
        Assert.Equal(TestKinds.Sectional, TestKindClassifier.Classify(JeeMain, [new("Mathematics", 25)]));
    }

    [Fact]
    public void One_short_section_is_a_chapter_test()
    {
        Assert.Equal(TestKinds.Chapter, TestKindClassifier.Classify(JeeMain, [new("Physics", 15)]));
    }

    [Fact]
    public void A_section_the_paper_does_not_have_is_a_chapter_test()
    {
        Assert.Equal(TestKinds.Chapter, TestKindClassifier.Classify(JeeMain, [new("Organic Chemistry", 30)]));
    }

    [Fact]
    public void Some_but_not_all_sections_is_a_sectional_test()
    {
        Assert.Equal(TestKinds.Sectional, TestKindClassifier.Classify(JeeMain, [new("Physics", 25), new("Mathematics", 25)]));
    }

    [Fact]
    public void A_test_with_no_sections_yet_is_a_full_test()
    {
        Assert.Equal(TestKinds.Full, TestKindClassifier.Classify(JeeMain, []));
    }

    [Fact]
    public void The_single_section_of_upsc_makes_a_full_test()
    {
        Assert.Equal(TestKinds.Full, TestKindClassifier.Classify(ExamPatterns.Find("upsc-prelims")!, [new("General Studies", 100)]));
    }
}

public class TestReadinessTests
{
    private static ReadinessInput Ready() => new(
        "JEE Main 2027 · Full Test 08",
        Guid.NewGuid(),
        180,
        2,
        TimingModes.Overall,
        [new SectionProgress("Physics", 25, 25, null), new SectionProgress("Chemistry", 25, 25, null)]);

    [Fact]
    public void A_complete_test_has_no_blockers()
    {
        Assert.Empty(TestReadiness.Blockers(Ready()));
        Assert.True(TestReadiness.IsReady(Ready()));
    }

    [Fact]
    public void Each_missing_basic_field_has_its_own_message()
    {
        var input = Ready() with { Name = "  ", SeriesId = null, DurationMinutes = 4, LanguageCount = 0 };

        var blockers = TestReadiness.Blockers(input);

        Assert.Equal(
            new[]
            {
                "Give the test a name.",
                "Choose the test series this test belongs to.",
                "Enter a duration of at least 5 minutes.",
                "Choose at least one language.",
            },
            blockers.ToArray());
    }

    [Fact]
    public void Five_minutes_is_the_shortest_duration()
    {
        Assert.Empty(TestReadiness.Blockers(Ready() with { DurationMinutes = 5 }));
        Assert.Single(TestReadiness.Blockers(Ready() with { DurationMinutes = 4 }));
    }

    [Fact]
    public void Sectional_timing_needs_a_time_for_every_section()
    {
        var input = Ready() with
        {
            TimingMode = TimingModes.Sectional,
            Sections =
            [
                new SectionProgress("English Language", 30, 30, 20),
                new SectionProgress("Quantitative Aptitude", 35, 35, null),
                new SectionProgress("Reasoning Ability", 35, 35, 0),
            ],
        };

        Assert.Equal(
            new[] { "Set a time limit for Quantitative Aptitude.", "Set a time limit for Reasoning Ability." },
            TestReadiness.Blockers(input).ToArray());
    }

    [Fact]
    public void Overall_timing_does_not_look_at_section_times()
    {
        Assert.Empty(TestReadiness.Blockers(Ready()));
    }

    [Fact]
    public void One_short_section_names_the_section_and_counts_what_is_missing()
    {
        var input = Ready() with { Sections = [new SectionProgress("Physics", 25, 25, null), new SectionProgress("Mathematics", 25, 22, null)] };

        Assert.Equal(new[] { "Add 3 more Mathematics questions to finish this test." }, TestReadiness.Blockers(input).ToArray());
    }

    [Fact]
    public void One_missing_question_is_singular()
    {
        var input = Ready() with { Sections = [new SectionProgress("Physics", 25, 24, null)] };

        Assert.Equal(new[] { "Add 1 more Physics question to finish this test." }, TestReadiness.Blockers(input).ToArray());
    }

    [Fact]
    public void Several_short_sections_are_added_up_without_naming_one()
    {
        var input = Ready() with { Sections = [new SectionProgress("Physics", 25, 20, null), new SectionProgress("Chemistry", 25, 24, null)] };

        Assert.Equal(new[] { "Add 6 more questions to finish this test." }, TestReadiness.Blockers(input).ToArray());
    }

    [Fact]
    public void A_test_with_no_sections_has_nothing_missing_yet()
    {
        Assert.Empty(TestReadiness.Blockers(Ready() with { Sections = [] }));
    }
}

public class TestWindowTests
{
    private static readonly DateTimeOffset Opens = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_test_stays_open_when_no_closing_time_is_given()
    {
        Assert.Null(TestWindow.ClosesAt(Opens, 180, null));
    }

    [Fact]
    public void A_later_closing_time_leaves_the_test_open_longer()
    {
        Assert.Equal(Opens.AddDays(2), TestWindow.ClosesAt(Opens, 180, Opens.AddDays(2)));
    }

    [Fact]
    public void A_closing_time_before_the_attempt_could_finish_is_ignored()
    {
        Assert.Equal(Opens.AddMinutes(180), TestWindow.ClosesAt(Opens, 180, Opens.AddMinutes(30)));
    }

    [Fact]
    public void There_is_no_window_without_an_opening_time()
    {
        Assert.Null(TestWindow.ClosesAt(null, 180, Opens.AddDays(1)));
    }

    [Theory]
    [InlineData("scheduled", 1, 4, "scheduled")]
    [InlineData("scheduled", -1, 2, "live")]
    [InlineData("scheduled", -4, -1, "closed")]
    [InlineData("live", -4, -1, "closed")]
    [InlineData("live", -1, 2, "live")]
    [InlineData("draft", -4, -1, "draft")]
    [InlineData("closed", -4, -1, "closed")]
    public void The_status_follows_the_clock(string stored, int opensInHours, int closesInHours, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(expected, TestWindow.EffectiveStatus(stored, now.AddHours(opensInHours), now.AddHours(closesInHours), now));
    }

    [Fact]
    public void A_scheduled_test_with_no_dates_stays_scheduled()
    {
        Assert.Equal("scheduled", TestWindow.EffectiveStatus("scheduled", null, null, DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("draft", "draft")]
    [InlineData("scheduled", "scheduled")]
    [InlineData("live", "live")]
    [InlineData("closed", "ended")]
    [InlineData("archived", "ended")]
    public void The_client_sees_closed_and_archived_as_ended(string stored, string client)
    {
        Assert.Equal(client, TestStatuses.ToClient(stored));
    }

    [Theory]
    [InlineData("draft", false)]
    [InlineData("scheduled", false)]
    [InlineData("live", true)]
    [InlineData("closed", true)]
    [InlineData("archived", true)]
    [InlineData("ended", true)]
    public void A_live_or_finished_test_is_locked(string status, bool locked)
    {
        Assert.Equal(locked, TestStatuses.IsLocked(status));
    }

    [Theory]
    [InlineData("ssc-cgl", true)]
    [InlineData("ssc-chsl", true)]
    [InlineData("rrb-ntpc", false)]
    public void Tier_2_marks_are_known_only_for_the_exams_with_a_tier_2(string code, bool known)
    {
        var pattern = ExamPatterns.Find(code)!;

        Assert.Equal(known, SectionMarking.IsKnown(pattern, new SectionRule(QuestionTypes.Single, new MarkingPattern(3, 1))));
        Assert.Equal(known, SectionMarking.IsKnown(pattern, new SectionRule(QuestionTypes.Passage, new MarkingPattern(3, 1))));
        Assert.False(SectionMarking.IsKnown(pattern, new SectionRule(QuestionTypes.Multiple, new MarkingPattern(3, 1))));
    }
}
