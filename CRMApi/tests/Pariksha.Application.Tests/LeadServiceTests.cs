using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;

namespace Pariksha.Application.Tests;

public sealed class LeadServiceTests
{
    private const string Actor = "Rajesh Kulkarni";

    private readonly ILeadRepository _leads = Substitute.For<ILeadRepository>();
    private readonly IAccountRepository _accounts = CrmTestData.Accounts();
    private readonly FakeClock _clock = new();

    private LeadService Service(bool withTenant = true) => new(
        _leads,
        _accounts,
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null),
        _clock,
        new CreateLeadRequestValidator(),
        new MoveLeadRequestValidator(),
        new UpdateQuoteRequestValidator(),
        new AddLeadEventRequestValidator());

    private void LeadsAre(params LeadRecord[] leads)
    {
        IReadOnlyList<LeadRecord> list = leads;
        _leads.ListAsync(TestData.TenantId, Arg.Any<LeadFilter>(), Arg.Any<CancellationToken>()).Returns(list);
    }

    private void NoFollowUps() =>
        _leads.ListFollowUpsAsync(TestData.TenantId, Arg.Any<FollowUpFilter>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<FollowUpRecord>>([]));

    private static CreateLeadRequest NewLead() => new()
    {
        Name = "  Rahul Verma ",
        Phone = "98765 43210",
        ProgramId = "JEE-Main",
        Level = "class-12",
        TargetYear = 2028,
        Source = "referral",
        ReferredBy = "Mr Gupta",
        CounsellorId = CrmTestData.CounsellorId,
        CourseFee = 108000m,
    };

    // ---- The list ----

    [Fact]
    public async Task Listing_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).ListAsync(new LeadQuery(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
        await _leads.DidNotReceiveWithAnyArgs().ListAsync(default, default!, default);
    }

    [Fact]
    public async Task The_list_counts_open_leads_and_the_fees_they_could_bring()
    {
        var today = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.FromMinutes(330));
        var tomorrow = new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.FromMinutes(330));
        LeadsAre(
            CrmTestData.Lead(LeadStages.New, today, id: Guid.NewGuid()),
            CrmTestData.Lead(LeadStages.Negotiation, tomorrow, scholarshipPercent: 10m, id: Guid.NewGuid()),
            CrmTestData.Lead(LeadStages.New, null, id: Guid.NewGuid()),
            CrmTestData.Lead(LeadStages.Lost, null, id: Guid.NewGuid()),
            CrmTestData.Lead(LeadStages.Admitted, null, id: Guid.NewGuid()));

        var result = await Service().ListAsync(new LeadQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var counts = result.Value.Counts;
        Assert.Equal(5, result.Value.Items.Count);
        Assert.Equal(3, counts.Open);
        Assert.Equal(1, counts.FollowUpDue);
        Assert.Equal(108000m + 97200m + 108000m, counts.PotentialFees);
        Assert.Equal(2, counts.ByStage[LeadStages.New]);
        Assert.Equal(1, counts.ByStage[LeadStages.Negotiation]);
        Assert.Equal(1, counts.ByStage[LeadStages.Lost]);
        Assert.Equal(1, counts.ByStage[LeadStages.Admitted]);
        Assert.Equal(0, counts.ByStage[LeadStages.Contacted]);
        Assert.Equal(6, counts.ByStage.Count);
    }

    [Fact]
    public async Task The_soonest_follow_up_comes_first_and_leads_without_one_come_last()
    {
        var soon = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.FromMinutes(330));
        var later = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.FromMinutes(330));
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        LeadsAre(
            CrmTestData.Lead(nextFollowUpAt: null, id: third),
            CrmTestData.Lead(nextFollowUpAt: later, id: second),
            CrmTestData.Lead(nextFollowUpAt: soon, id: first));

        var result = await Service().ListAsync(new LeadQuery(), CancellationToken.None);

        Assert.Equal(new[] { first, second, third }, result.Value.Items.Select(item => item.Id).ToArray());
    }

    [Fact]
    public async Task Due_means_today_or_earlier_by_the_indian_calendar()
    {
        var oneMinuteToMidnight = CrmTestData.EndOfToday.AddMinutes(-1);
        var atMidnight = CrmTestData.EndOfToday;
        var overdue = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromMinutes(330));
        var justBefore = Guid.NewGuid();
        var justAfter = Guid.NewGuid();
        var late = Guid.NewGuid();
        LeadsAre(
            CrmTestData.Lead(nextFollowUpAt: oneMinuteToMidnight, id: justBefore),
            CrmTestData.Lead(nextFollowUpAt: atMidnight, id: justAfter),
            CrmTestData.Lead(nextFollowUpAt: overdue, id: late));

        var result = await Service().ListAsync(new LeadQuery { FollowUpDue = true }, CancellationToken.None);

        Assert.Equal(2, result.Value.Counts.FollowUpDue);
        Assert.Equal(new[] { late, justBefore }, result.Value.Items.Select(item => item.Id).ToArray());
    }

    [Fact]
    public async Task The_search_box_and_the_filters_are_cleaned_before_they_reach_the_database()
    {
        LeadsAre();

        await Service().ListAsync(
            new LeadQuery { Search = "  rahul ", Exam = "clat", Source = "newspaper", CounsellorId = CrmTestData.CounsellorId },
            CancellationToken.None);

        await _leads.Received(1).ListAsync(
            TestData.TenantId,
            Arg.Is<LeadFilter>(filter =>
                filter.Search == "rahul" && filter.Digits == null && filter.Family == null && filter.Source == null
                && filter.CounsellorId == CrmTestData.CounsellorId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_known_exam_and_source_pass_through_and_a_phone_search_carries_its_digits()
    {
        LeadsAre();

        await Service().ListAsync(new LeadQuery { Search = "98765 43210", Exam = "neet", Source = "walk-in" }, CancellationToken.None);

        await _leads.Received(1).ListAsync(
            TestData.TenantId,
            Arg.Is<LeadFilter>(filter => filter.Family == "neet" && filter.Source == "walk-in" && filter.Digits == "9876543210"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_phone_in_the_list_is_masked()
    {
        LeadsAre(CrmTestData.Lead());

        var result = await Service().ListAsync(new LeadQuery(), CancellationToken.None);

        Assert.Equal("98•••• 3210", result.Value.Items[0].PhoneMasked);
    }

    // ---- One lead ----

    [Fact]
    public async Task A_lead_that_does_not_exist_is_not_found()
    {
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<LeadRecord?>(null));

        var result = await Service().GetAsync(CrmTestData.LeadId, CancellationToken.None);

        Assert.Equal("LEAD_NOT_FOUND", result.Error.Code);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task An_open_lead_comes_with_its_next_follow_up_and_a_quote()
    {
        var due = new DateTimeOffset(2026, 12, 7, 11, 0, 0, TimeSpan.FromMinutes(330));
        var followUp = CrmTestData.FollowUp(due);
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead(nextFollowUpAt: due));
        _leads.ListFollowUpsAsync(TestData.TenantId, Arg.Any<FollowUpFilter>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<FollowUpRecord>>([followUp]));

        var result = await Service().GetAsync(CrmTestData.LeadId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(followUp.Id, result.Value.NextFollowUp?.Id);
        Assert.Equal(108000m, result.Value.Quote.Payable);
        Assert.Equal(3, result.Value.Quote.Schedule.Count);
        await _leads.Received(1).ListFollowUpsAsync(
            TestData.TenantId,
            Arg.Is<FollowUpFilter>(filter => filter.LeadId == CrmTestData.LeadId && filter.OpenOnly),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_closed_lead_does_not_look_for_a_follow_up()
    {
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead(LeadStages.Lost));

        var result = await Service().GetAsync(CrmTestData.LeadId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.NextFollowUp);
        await _leads.DidNotReceiveWithAnyArgs().ListFollowUpsAsync(default, default!, default);
    }

    [Fact]
    public async Task Looking_at_a_phone_number_goes_through_the_repository_so_it_is_written_down()
    {
        _leads.RevealPhoneAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>("9876543210"));

        var result = await Service().RevealPhoneAsync(CrmTestData.LeadId, CancellationToken.None);

        Assert.Equal("9876543210", result.Value.Phone);
        await _leads.Received(1).RevealPhoneAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Looking_at_the_phone_of_a_lead_that_does_not_exist_is_not_found()
    {
        _leads.RevealPhoneAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));

        var result = await Service().RevealPhoneAsync(CrmTestData.LeadId, CancellationToken.None);

        Assert.Equal("LEAD_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task The_timeline_of_a_missing_lead_is_not_found()
    {
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<LeadRecord?>(null));

        var result = await Service().ListEventsAsync(CrmTestData.LeadId, CancellationToken.None);

        Assert.Equal("LEAD_NOT_FOUND", result.Error.Code);
        await _leads.DidNotReceiveWithAnyArgs().ListEventsAsync(default, default, default);
    }

    [Fact]
    public async Task The_timeline_reads_the_parameters_of_each_line()
    {
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead());
        IReadOnlyList<LeadEventRecord> events =
        [
            new LeadEventRecord
            {
                Id = Guid.NewGuid(),
                LeadId = CrmTestData.LeadId,
                Code = "call",
                Params = """{"outcome":"spoke","minutes":12}""",
                Body = "Talked about fees",
                At = new DateTimeOffset(2026, 12, 4, 6, 0, 0, TimeSpan.Zero),
                ByName = Actor,
            },
        ];
        _leads.ListEventsAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(events);

        var result = await Service().ListEventsAsync(CrmTestData.LeadId, CancellationToken.None);

        var line = Assert.Single(result.Value);
        Assert.Equal("call", line.Code);
        Assert.Equal("Talked about fees", line.Text);
        Assert.Equal("spoke", line.Params["outcome"].ToString());
        Assert.Equal(Actor, line.ByName);
    }

    [Fact]
    public async Task The_counsellors_are_listed_by_name()
    {
        IReadOnlyList<CounsellorRecord> people = [new CounsellorRecord { Id = CrmTestData.CounsellorId, FullName = Actor }];
        _leads.ListCounsellorsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(people);

        var result = await Service().ListCounsellorsAsync(CancellationToken.None);

        var person = Assert.Single(result.Value);
        Assert.Equal(CrmTestData.CounsellorId, person.Id);
        Assert.Equal(Actor, person.Name);
    }

    // ---- Creating a lead ----

    private void CreateWillAnswer(string code, string? otherName = null)
    {
        _leads.CreateAsync(TestData.TenantId, Arg.Any<LeadWrite>(), Arg.Any<CancellationToken>())
            .Returns(new LeadCreateRecord { Code = code, OtherName = otherName });
        _leads.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead());
        NoFollowUps();
    }

    [Fact]
    public async Task Creating_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).CreateAsync(NewLead(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_bad_phone_number_is_a_validation_error_on_the_phone_field()
    {
        var result = await Service().CreateAsync(NewLead() with { Phone = "12345" }, CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("phone", result.Error.Details!.Keys);
        await _leads.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default);
    }

    [Fact]
    public async Task A_follow_up_hours_ago_is_refused()
    {
        var result = await Service().CreateAsync(NewLead() with { FollowUpAt = "2026-12-05T10:00" }, CancellationToken.None);

        Assert.Contains("followUpAt", result.Error.Details!.Keys);
        await _leads.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default);
    }

    [Fact]
    public async Task A_follow_up_a_couple_of_minutes_ago_is_allowed_because_the_form_was_open()
    {
        LeadWrite? written = null;
        _leads.CreateAsync(TestData.TenantId, Arg.Do<LeadWrite>(write => written = write), Arg.Any<CancellationToken>())
            .Returns(new LeadCreateRecord { Code = "ok" });
        _leads.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead());
        NoFollowUps();

        // 14:58 in India is 09:28 UTC; the clock reads 09:30 UTC.
        var result = await Service().CreateAsync(NewLead() with { FollowUpAt = "2026-12-05T14:58" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 9, 28, 0, TimeSpan.Zero), written!.FollowUpAt);
    }

    [Fact]
    public async Task A_new_lead_is_cleaned_and_quoted_with_the_standard_terms()
    {
        LeadWrite? written = null;
        _leads.CreateAsync(TestData.TenantId, Arg.Do<LeadWrite>(write => written = write), Arg.Any<CancellationToken>())
            .Returns(new LeadCreateRecord { Code = "ok" });
        _leads.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead());
        NoFollowUps();

        var result = await Service().CreateAsync(NewLead(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(written);
        Assert.Equal("Rahul Verma", written.Name);
        Assert.Equal("9876543210", written.Phone);
        Assert.Equal("jee-main", written.ExamCode);
        Assert.Equal(2028, written.TargetYear);
        Assert.Equal("Mr Gupta", written.ReferredBy);
        Assert.Equal(Actor, written.ActorName);
        Assert.Equal(TestData.AdminId, written.ActorId);
        Assert.Equal(108000m, written.CourseFee);
        Assert.Equal(43000m, written.AdmissionPayment);
        Assert.Equal(3, written.InstalmentCount);
        Assert.Null(written.FollowUpAt);
    }

    [Theory]
    [InlineData(8000, 8000, 1)]
    [InlineData(40000, 20000, 2)]
    [InlineData(108000, 43000, 3)]
    public async Task The_first_quote_follows_the_size_of_the_fee(int fee, int admission, int count)
    {
        LeadWrite? written = null;
        _leads.CreateAsync(TestData.TenantId, Arg.Do<LeadWrite>(write => written = write), Arg.Any<CancellationToken>())
            .Returns(new LeadCreateRecord { Code = "ok" });
        _leads.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead());
        NoFollowUps();

        await Service().CreateAsync(NewLead() with { CourseFee = fee }, CancellationToken.None);

        Assert.Equal((decimal)admission, written!.AdmissionPayment);
        Assert.Equal(count, written.InstalmentCount);
    }

    [Fact]
    public async Task Only_a_referral_keeps_the_name_of_who_referred_and_exams_that_run_once_have_no_year()
    {
        LeadWrite? written = null;
        _leads.CreateAsync(TestData.TenantId, Arg.Do<LeadWrite>(write => written = write), Arg.Any<CancellationToken>())
            .Returns(new LeadCreateRecord { Code = "ok" });
        _leads.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead());
        NoFollowUps();

        await Service().CreateAsync(NewLead() with { Source = "instagram", ProgramId = "ssc-cgl", TargetYear = 2028 }, CancellationToken.None);

        Assert.Null(written!.ReferredBy);
        Assert.Null(written.TargetYear);
    }

    [Fact]
    public async Task A_phone_number_that_is_already_a_lead_names_the_other_lead()
    {
        CreateWillAnswer("duplicate_phone", "Sunita Verma");

        var result = await Service().CreateAsync(NewLead(), CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("Sunita Verma", result.Error.Details!["phone"][0]);
    }

    [Theory]
    [InlineData("unknown_exam", "programId")]
    [InlineData("counsellor_not_found", "counsellorId")]
    public async Task A_missing_exam_or_counsellor_is_shown_on_its_own_field(string code, string field)
    {
        CreateWillAnswer(code);

        var result = await Service().CreateAsync(NewLead(), CancellationToken.None);

        Assert.Contains(field, result.Error.Details!.Keys);
    }

    [Fact]
    public async Task An_answer_the_service_does_not_know_is_a_bug_and_throws()
    {
        CreateWillAnswer("something_new");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().CreateAsync(NewLead(), CancellationToken.None));
    }

    // ---- Moving a lead ----

    [Fact]
    public async Task An_unknown_stage_is_refused()
    {
        var result = await Service().MoveAsync(CrmTestData.LeadId, new MoveLeadRequest { Stage = "won" }, CancellationToken.None);

        Assert.Contains("stage", result.Error.Details!.Keys);
        await _leads.DidNotReceiveWithAnyArgs().MoveAsync(default, default, default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task A_lead_moved_to_lost_carries_the_reason_and_the_note()
    {
        _leads.MoveAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "lost", "fees-too-high", "Said it was costly", CancellationToken.None)
            .Returns("ok");
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead(LeadStages.Lost));

        var result = await Service().MoveAsync(
            CrmTestData.LeadId,
            new MoveLeadRequest { Stage = "lost", LostReason = "fees-too-high", LostNote = " Said it was costly " },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("lost", result.Value.Stage);
        await _leads.Received(1).MoveAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "lost", "fees-too-high", "Said it was costly", CancellationToken.None);
    }

    [Fact]
    public async Task A_reason_sent_with_another_stage_is_not_stored()
    {
        _leads.MoveAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "contacted", null, null, CancellationToken.None).Returns("ok");
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead(LeadStages.Contacted));

        var result = await Service().MoveAsync(
            CrmTestData.LeadId,
            new MoveLeadRequest { Stage = "contacted", LostReason = "fees-too-high", LostNote = "old note" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _leads.Received(1).MoveAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "contacted", null, null, CancellationToken.None);
    }

    [Theory]
    [InlineData("not_found", "LEAD_NOT_FOUND")]
    [InlineData("already_admitted", "ALREADY_ADMITTED")]
    public async Task A_move_the_database_refuses_is_reported(string code, string error)
    {
        _leads.MoveAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "contacted", null, null, CancellationToken.None).Returns(code);

        var result = await Service().MoveAsync(CrmTestData.LeadId, new MoveLeadRequest { Stage = "contacted" }, CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }

    // ---- Admission ----

    private void AdmitWillAnswer(string code, Action<IReadOnlyList<AdmissionInstalment>>? capture = null)
    {
        _leads.AdmitAsync(
                TestData.TenantId,
                CrmTestData.LeadId,
                TestData.AdminId,
                Actor,
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Do<IReadOnlyList<AdmissionInstalment>>(plan => capture?.Invoke(plan)),
                Arg.Any<CancellationToken>())
            .Returns(new LeadAdmitRecord { Code = code, StudentId = code == "ok" ? CrmTestData.StudentId : null });
    }

    [Fact]
    public async Task Admitting_a_lead_turns_the_quote_into_a_payment_plan_dated_from_today()
    {
        IReadOnlyList<AdmissionInstalment>? plan = null;
        AdmitWillAnswer("ok", sent => plan = sent);
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>())
            .Returns(CrmTestData.Lead(LeadStages.Negotiation), CrmTestData.Lead(LeadStages.Admitted));

        var result = await Service().MoveAsync(CrmTestData.LeadId, new MoveLeadRequest { Stage = "admitted" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("admitted", result.Value.Stage);
        Assert.NotNull(plan);
        Assert.Equal(3, plan.Count);
        Assert.Equal(new AdmissionInstalment(1, 43000m, new DateOnly(2026, 12, 5)), plan[0]);
        Assert.Equal(new AdmissionInstalment(2, 32500m, new DateOnly(2027, 1, 15)), plan[1]);
        Assert.Equal(new AdmissionInstalment(3, 32500m, new DateOnly(2027, 2, 15)), plan[2]);
        Assert.Equal(108000m, plan.Sum(part => part.Amount));
    }

    [Fact]
    public async Task The_scholarship_comes_off_the_fee_before_the_plan_is_laid_out()
    {
        IReadOnlyList<AdmissionInstalment>? plan = null;
        AdmitWillAnswer("ok", sent => plan = sent);
        var lead = CrmTestData.Lead(LeadStages.Negotiation, courseFee: 100000m, scholarshipPercent: 20m, admissionPayment: 30000m, instalmentCount: 2);
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(lead);

        await Service().MoveAsync(CrmTestData.LeadId, new MoveLeadRequest { Stage = "admitted" }, CancellationToken.None);

        Assert.Equal(80000m, plan!.Sum(part => part.Amount));
        Assert.Equal(30000m, plan[0].Amount);
        Assert.Equal(50000m, plan[1].Amount);
    }

    [Fact]
    public async Task The_batch_chosen_at_admission_goes_to_the_database()
    {
        AdmitWillAnswer("ok");
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead(LeadStages.Negotiation));

        await Service().MoveAsync(CrmTestData.LeadId, new MoveLeadRequest { Stage = "admitted", BatchId = CrmTestData.BatchId }, CancellationToken.None);

        await _leads.Received(1).AdmitAsync(
            TestData.TenantId,
            CrmTestData.LeadId,
            TestData.AdminId,
            Actor,
            Arg.Any<Guid>(),
            CrmTestData.BatchId,
            Arg.Any<IReadOnlyList<AdmissionInstalment>>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("not_found", "LEAD_NOT_FOUND")]
    [InlineData("already_admitted", "ALREADY_ADMITTED")]
    [InlineData("no_email", "LEAD_NEEDS_EMAIL")]
    [InlineData("email_taken", "LEAD_EMAIL_TAKEN")]
    [InlineData("has_plan", "FEE_PLAN_EXISTS")]
    [InlineData("schedule_mismatch", "QUOTE_INVALID")]
    [InlineData("batch_not_found", "BATCH_NOT_FOUND")]
    [InlineData("batch_full", "BATCH_FULL")]
    public async Task An_admission_the_database_refuses_says_why(string code, string error)
    {
        AdmitWillAnswer(code);
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead(LeadStages.Negotiation));

        var result = await Service().MoveAsync(CrmTestData.LeadId, new MoveLeadRequest { Stage = "admitted" }, CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }

    [Fact]
    public async Task A_lead_that_has_already_joined_is_not_admitted_twice()
    {
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead(LeadStages.Admitted));

        var result = await Service().MoveAsync(CrmTestData.LeadId, new MoveLeadRequest { Stage = "admitted" }, CancellationToken.None);

        Assert.Equal("ALREADY_ADMITTED", result.Error.Code);
        await _leads.DidNotReceiveWithAnyArgs().AdmitAsync(default, default, default, default!, default, default, default!, default);
    }

    [Fact]
    public async Task Admitting_a_lead_that_does_not_exist_is_not_found()
    {
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<LeadRecord?>(null));

        var result = await Service().MoveAsync(CrmTestData.LeadId, new MoveLeadRequest { Stage = "admitted" }, CancellationToken.None);

        Assert.Equal("LEAD_NOT_FOUND", result.Error.Code);
    }

    // ---- The quote ----

    [Fact]
    public async Task One_payment_means_the_first_payment_is_the_whole_fee()
    {
        _leads.UpdateQuoteAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, 108000m, 10m, 97200m, 1, 97200m, CancellationToken.None)
            .Returns("ok");
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead());
        NoFollowUps();

        var result = await Service().UpdateQuoteAsync(
            CrmTestData.LeadId,
            new UpdateQuoteRequest { CourseFee = 108000m, ScholarshipPercent = 10m, AdmissionPayment = 5000m, InstalmentCount = 1 },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _leads.Received(1).UpdateQuoteAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, 108000m, 10m, 97200m, 1, 97200m, CancellationToken.None);
    }

    [Fact]
    public async Task Several_payments_keep_the_first_payment_the_counsellor_typed()
    {
        _leads.UpdateQuoteAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, 108000m, 10m, 40000m, 3, 97200m, CancellationToken.None)
            .Returns("ok");
        _leads.GetAsync(TestData.TenantId, CrmTestData.LeadId, Arg.Any<CancellationToken>()).Returns(CrmTestData.Lead());
        NoFollowUps();

        var result = await Service().UpdateQuoteAsync(
            CrmTestData.LeadId,
            new UpdateQuoteRequest { CourseFee = 108000m, ScholarshipPercent = 10m, AdmissionPayment = 40000m, InstalmentCount = 3 },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_first_payment_as_large_as_the_fee_is_refused_when_there_are_more_payments()
    {
        var result = await Service().UpdateQuoteAsync(
            CrmTestData.LeadId,
            new UpdateQuoteRequest { CourseFee = 108000m, ScholarshipPercent = 10m, AdmissionPayment = 97200m, InstalmentCount = 2 },
            CancellationToken.None);

        Assert.Contains("admissionPayment", result.Error.Details!.Keys);
        await _leads.DidNotReceiveWithAnyArgs().UpdateQuoteAsync(default, default, default, default!, default, default, default, default, default, default);
    }

    [Theory]
    [InlineData("not_found", "LEAD_NOT_FOUND")]
    [InlineData("already_admitted", "ALREADY_ADMITTED")]
    public async Task A_quote_change_the_database_refuses_is_reported(string code, string error)
    {
        _leads.UpdateQuoteAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, 108000m, 0m, 40000m, 3, 108000m, CancellationToken.None)
            .Returns(code);

        var result = await Service().UpdateQuoteAsync(
            CrmTestData.LeadId,
            new UpdateQuoteRequest { CourseFee = 108000m, ScholarshipPercent = 0m, AdmissionPayment = 40000m, InstalmentCount = 3 },
            CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }

    // ---- Notes and calls ----

    [Fact]
    public async Task A_note_goes_on_the_timeline_without_parameters()
    {
        var saved = new LeadEventRecord
        {
            Id = Guid.NewGuid(),
            LeadId = CrmTestData.LeadId,
            Code = "note",
            Body = "Father works at the railways",
            At = _clock.UtcNow,
            ByName = Actor,
        };
        _leads.AddEventAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "note", "{}", "Father works at the railways", CancellationToken.None)
            .Returns(saved);

        var result = await Service().AddEventAsync(
            CrmTestData.LeadId,
            new AddLeadEventRequest { Kind = "note", Text = " Father works at the railways " },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Father works at the railways", result.Value.Text);
    }

    [Fact]
    public async Task A_call_records_how_it_went_and_how_long_it_took()
    {
        string? json = null;
        _leads.AddEventAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "call", Arg.Do<string>(sent => json = sent), "Talked about fees", CancellationToken.None)
            .Returns(new LeadEventRecord { Id = Guid.NewGuid(), LeadId = CrmTestData.LeadId, Code = "call", At = _clock.UtcNow, ByName = Actor });

        var result = await Service().AddEventAsync(
            CrmTestData.LeadId,
            new AddLeadEventRequest { Kind = "call", Text = "Talked about fees", Outcome = "spoke", Minutes = 12 },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("\"outcome\":\"spoke\"", json);
        Assert.Contains("\"minutes\":12", json);
    }

    [Fact]
    public async Task A_note_on_a_lead_that_does_not_exist_is_not_found()
    {
        _leads.AddEventAsync(TestData.TenantId, CrmTestData.LeadId, TestData.AdminId, Actor, "note", "{}", "Called twice", CancellationToken.None)
            .Returns(Task.FromResult<LeadEventRecord?>(null));

        var result = await Service().AddEventAsync(
            CrmTestData.LeadId,
            new AddLeadEventRequest { Kind = "note", Text = "Called twice" },
            CancellationToken.None);

        Assert.Equal("LEAD_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task A_call_without_an_outcome_is_refused()
    {
        var result = await Service().AddEventAsync(
            CrmTestData.LeadId,
            new AddLeadEventRequest { Kind = "call", Text = "Talked about fees", Minutes = 5 },
            CancellationToken.None);

        Assert.Contains("outcome", result.Error.Details!.Keys);
        await _leads.DidNotReceiveWithAnyArgs().AddEventAsync(default, default, default, default!, default!, default!, default, default);
    }
}
