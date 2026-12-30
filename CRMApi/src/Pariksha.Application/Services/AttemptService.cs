using FluentValidation;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Attempts;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Validators;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Attempts;

namespace Pariksha.Application.Services;

public sealed class AttemptService : IAttemptService
{
    private readonly IAttemptRepository _attempts;
    private readonly ITestAccessService _access;
    private readonly IAttemptAutoSubmitter _autoSubmitter;
    private readonly IAttemptScheduler _scheduler;
    private readonly AttemptSubmissionNotifier _notifier;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<StartAttemptRequest> _startValidator;
    private readonly IValidator<SaveAnswersRequest> _saveValidator;
    private readonly IValidator<SubmitAttemptRequest> _submitValidator;
    private readonly ILogger<AttemptService> _logger;

    public AttemptService(
        IAttemptRepository attempts,
        ITestAccessService access,
        IAttemptAutoSubmitter autoSubmitter,
        IAttemptScheduler scheduler,
        AttemptSubmissionNotifier notifier,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<StartAttemptRequest> startValidator,
        IValidator<SaveAnswersRequest> saveValidator,
        IValidator<SubmitAttemptRequest> submitValidator,
        ILogger<AttemptService> logger)
    {
        _attempts = attempts;
        _access = access;
        _autoSubmitter = autoSubmitter;
        _scheduler = scheduler;
        _notifier = notifier;
        _currentUser = currentUser;
        _clock = clock;
        _startValidator = startValidator;
        _saveValidator = saveValidator;
        _submitValidator = submitValidator;
        _logger = logger;
    }

    // ------------------------------------------------------------------ Before the test

    public async Task<Result<TestBriefDto>> GetBriefAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var brief = await _attempts.GetBriefAsync(tenantId, testId, studentId, _clock.UtcNow, cancellationToken);
        if (brief is null || IsHidden(brief))
        {
            return Errors.TestNotFound;
        }

        var evaluation = await _access.EvaluateAsync(tenantId, testId, studentId, cancellationToken);
        var decision = StartEligibility.Decide(
            hasRunningAttempt: brief.RunningAttemptId.HasValue,
            evaluation.Decision.Denial,
            brief.AttemptsUsed,
            brief.MaxAttempts,
            brief.TotalQuestions);

        var sections = await _attempts.GetBriefSectionsAsync(tenantId, testId, cancellationToken);
        var marking = await _attempts.GetMarkingAsync(tenantId, testId, cancellationToken);

        return new TestBriefDto
        {
            TestId = brief.TestId,
            Name = brief.Name,
            SeriesLabel = brief.SeriesLabel,
            OpensAt = brief.OpensAt,
            DurationMinutes = brief.DurationMinutes,
            TotalQuestions = brief.TotalQuestions,
            TotalMarks = brief.TotalMarks,
            TimingMode = brief.TimingMode,
            Sections = sections
                .Select(section => new BriefSectionDto { Id = section.Id, Name = section.Name, QuestionCount = section.QuestionCount, MaxAttemptQuestions = BriefBuilder.LimitOf(section.MaxAttemptQuestions, section.QuestionCount) })
                .ToList(),
            Marking = BriefBuilder.MarkingLines(marking, sections),
            WarnOnTabSwitch = brief.WarnOnTabSwitch,
            TabSwitchLimit = brief.TabSwitchLimit,
            Languages = brief.Languages.Where(AttemptLanguages.IsValid).ToList(),
            CanStart = decision.CanStart,
            Reason = decision.Reason,
            AttemptId = brief.RunningAttemptId ?? brief.LastAttemptId,
            Finished = brief.RunningAttemptId is null && brief.LastAttemptId is not null,
        };
    }

    // ------------------------------------------------------------------ Starting

    public async Task<Result<StartAttemptResponse>> StartAsync(Guid testId, StartAttemptRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var invalid = await _startValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        // The second round is for a student whose earlier attempt ran out of time without being submitted: it is
        // submitted first, and then the start is tried again as a fresh one.
        for (var round = 0; round < 2; round++)
        {
            var brief = await _attempts.GetBriefAsync(tenantId, testId, studentId, _clock.UtcNow, cancellationToken);
            if (brief is null || IsHidden(brief))
            {
                return Errors.TestNotFound;
            }

            // A running attempt is picked up again whatever the window or the subscription says now.
            // A new one needs the attempts, the window and the subscription to allow it.
            if (brief.RunningAttemptId is null)
            {
                var refusal = await CheckNewAttemptAsync(tenantId, studentId, brief, cancellationToken);
                if (refusal is not null)
                {
                    return refusal;
                }
            }

            var started = await _attempts.StartAsync(tenantId, testId, studentId, request.Language, _clock.UtcNow, cancellationToken);
            switch (started.Code)
            {
                case "ok" when started.AttemptId is { } created:
                    ScheduleAutoSubmit(tenantId, created, started);
                    return new StartAttemptResponse { AttemptId = created };

                case "resumed" when started.AttemptId is { } running:
                    return new StartAttemptResponse { AttemptId = running };

                case "running_expired" when started.AttemptId is { } expired:
                    await _autoSubmitter.SubmitExpiredAsync(tenantId, expired, cancellationToken);
                    continue;

                case "not_found":
                    return Errors.TestNotFound;
                case "not_open":
                    return Errors.NotOpen;
                case "closed":
                    return Errors.TestClosed;
                case "limit_reached":
                    return Errors.AlreadySubmitted;
                case "empty":
                    return Errors.TestEmpty;
                case "guest_limit":
                    return Errors.GuestLimitReached;
                case "guest_not_allowed":
                    return Errors.GuestNotAllowed;
                case "language":
                    return Errors.ValidationField("language", "This test is not offered in that language.");
                default:
                    throw new InvalidOperationException($"fn_attempts_start returned an unexpected result: '{started.Code}'.");
            }
        }

        return Errors.AttemptEnded;
    }

    // ------------------------------------------------------------------ During the test

    public async Task<Result<AttemptSessionDto>> GetSessionAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var attempt = await _attempts.GetAsync(tenantId, attemptId, studentId, cancellationToken);
        if (attempt is null)
        {
            return Errors.AttemptNotFound;
        }

        if (attempt.IsSubmitted)
        {
            return Errors.AttemptSubmitted;
        }

        // Time that has run out, grace included, ends the attempt now. Inside the grace the student's own browser is
        // still sending the final answers, so the attempt is left for it.
        var now = _clock.UtcNow;
        if (now > attempt.DeadlineAt.AddSeconds(attempt.SubmitGraceSeconds))
        {
            await _autoSubmitter.SubmitExpiredAsync(tenantId, attemptId, cancellationToken);
            return Errors.AttemptSubmitted;
        }

        var paper = await _attempts.GetPaperAsync(tenantId, attempt.TestId, cancellationToken);
        var saved = await _attempts.GetAnswersAsync(tenantId, attemptId, cancellationToken);

        return AttemptSessionBuilder.Build(attempt, paper, saved, now);
    }

    public async Task<Result<SaveAnswersResponse>> SaveAnswersAsync(Guid attemptId, SaveAnswersRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var invalid = await _saveValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var saved = await _attempts.SaveAnswersAsync(
            tenantId, attemptId, studentId, ToWrites(request.Answers), request.TabSwitchCount, _clock.UtcNow, cancellationToken);

        switch (saved.Code)
        {
            case "ok" when saved.SavedAt is { } savedAt:
                return new SaveAnswersResponse { SavedAt = savedAt };

            case "not_found":
                return Errors.AttemptNotFound;

            case "submitted":
                return Errors.AttemptSubmitted;

            case "ended":
                // Past the deadline and the grace. Make sure it is submitted, then tell the browser.
                await _autoSubmitter.SubmitExpiredAsync(tenantId, attemptId, cancellationToken);
                return Errors.AttemptEnded;

            case "unknown_question":
                return Errors.ValidationField("answers", "An answer is for a question that is not on this test.");

            default:
                throw new InvalidOperationException($"fn_attempts_save_answers returned an unexpected result: '{saved.Code}'.");
        }
    }

    public async Task<Result<SubmitAttemptResponse>> SubmitAsync(Guid attemptId, SubmitAttemptRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetStudent(out var tenantId, out var studentId))
        {
            return Errors.TenantRequired;
        }

        var invalid = await _submitValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var submitted = await _attempts.SubmitAsync(
            tenantId, attemptId, studentId, ToWrites(request.Answers), request.TabSwitchCount, request.Reason, _clock.UtcNow, cancellationToken);

        switch (submitted.Code)
        {
            case "ok" when submitted.SubmittedAt is { } submittedAt:
                if (submitted.NewlySubmitted && submitted.TestId is { } testId && submitted.StudentId is { } submittedBy)
                {
                    await _notifier.PublishAsync(new AttemptSubmitted(tenantId, attemptId, testId, submittedBy, submittedAt));
                }

                return new SubmitAttemptResponse { AttemptId = attemptId, SubmittedAt = submittedAt };

            case "not_found":
                return Errors.AttemptNotFound;

            case "unknown_question":
                return Errors.ValidationField("answers", "An answer is for a question that is not on this test.");

            default:
                throw new InvalidOperationException($"fn_attempts_submit returned an unexpected result: '{submitted.Code}'.");
        }
    }

    // ------------------------------------------------------------------ Helpers

    private bool TryGetStudent(out Guid tenantId, out Guid studentId)
    {
        tenantId = _currentUser.TenantId ?? Guid.Empty;
        studentId = _currentUser.UserId ?? Guid.Empty;
        return tenantId != Guid.Empty && studentId != Guid.Empty;
    }

    /// <summary>A draft test is not there as far as a student is concerned.</summary>
    private static bool IsHidden(AttemptBriefRecord brief) => brief.Status == TestStatuses.Draft || brief.OpensAt is null;

    private async Task<Error?> CheckNewAttemptAsync(Guid tenantId, Guid studentId, AttemptBriefRecord brief, CancellationToken cancellationToken)
    {
        if (brief.AttemptsUsed >= brief.MaxAttempts)
        {
            return Errors.AlreadySubmitted;
        }

        var evaluation = await _access.EvaluateAsync(tenantId, brief.TestId, studentId, cancellationToken);
        return evaluation.Decision.Denial switch
        {
            AccessDenial.None => null,
            AccessDenial.NotOpenYet => Errors.NotOpen,
            AccessDenial.WindowClosed => Errors.TestClosed,
            AccessDenial.NotEntitled => Errors.NotEntitled,
            _ => Errors.TestNotFound,
        };
    }

    /// <summary>
    /// Arranges the automatic submit for when the time and the grace are over. If the scheduler is down the
    /// attempt is not lost: the sweep submits it within a minute.
    /// </summary>
    private void ScheduleAutoSubmit(Guid tenantId, Guid attemptId, StartRow started)
    {
        if (started.DeadlineAt is not { } deadline)
        {
            return;
        }

        try
        {
            _scheduler.ScheduleAutoSubmit(tenantId, attemptId, deadline.AddSeconds(started.GraceSeconds ?? 0));
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not schedule the automatic submit of attempt {AttemptId}. The sweep will do it.", attemptId);
        }
    }

    private static List<AnswerWrite> ToWrites(IReadOnlyList<AttemptAnswerDto> answers) =>
        answers
            .Select(answer => new AnswerWrite(
                answer.QuestionId, answer.SelectedKeys, answer.NumericText, answer.Status, answer.TimeSpentSeconds, answer.Seq))
            .ToList();
}
