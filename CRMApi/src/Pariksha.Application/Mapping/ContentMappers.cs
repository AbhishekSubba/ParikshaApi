using System.Text.Json;
using Mapster;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Mapping;

/// <summary>Turns question records into the DTOs the React app reads, and cleans up a question that arrives with missing parts.</summary>
public static class ContentMappers
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record OptionJson(string Key, string Html, bool Correct);

    public static string CodeOf(long questionNo) => $"Q-{questionNo}";

    public static QuestionListItemDto ToDto(this QuestionSummary summary) => new()
    {
        Id = summary.Id,
        Code = CodeOf(summary.QuestionNo),
        StemPreview = summary.StemPreview,
        Exam = summary.Family,
        Subject = summary.SubjectName,
        Topic = summary.TopicName,
        Type = summary.Type,
        Difficulty = summary.Difficulty,
        Marking = MarkingOf(summary.MarksCorrect, summary.MarksLost),
        UsedInTests = summary.UsedInTests,
        UpdatedAt = summary.UpdatedOn,
        Status = summary.Status,
    };

    public static QuestionBankCountsDto ToDto(this QuestionCounts counts) => new()
    {
        Total = counts.Total,
        Published = counts.Published,
        Draft = counts.Draft,
        InReview = 0,
        Archived = counts.Archived,
    };

    public static QuestionDetailDto ToDto(this QuestionRecord record, Guid? replaces = null, bool answered = false)
    {
        var options = ParseOptions(record.Options);

        return new QuestionDetailDto
        {
            Id = record.Id,
            Code = CodeOf(record.QuestionNo),
            Exam = record.Family,
            Subject = record.SubjectName,
            Topic = record.TopicName,
            Type = record.Type,
            Difficulty = record.Difficulty,
            Stem = new RichTextDto { Html = record.StemHtml },
            Options = record.Type == QuestionTypes.Numerical
                ? new List<QuestionOptionDto>()
                : options.Select(option => new QuestionOptionDto { Key = option.Key, Text = new RichTextDto { Html = option.Html } }).ToList(),
            CorrectKeys = options.Where(option => option.Correct).Select(option => option.Key).ToList(),
            NumericAnswer = record.NumericAnswer is { } value
                ? new NumericAnswerDto { Value = value, Tolerance = record.NumericTolerance ?? 0 }
                : null,
            Solution = new RichTextDto { Html = record.SolutionHtml },
            Marking = MarkingOf(record.MarksCorrect, record.MarksLost),
            Figure = record.FigureUrl is { } src
                ? new QuestionFigureDto { Src = src, Alt = record.FigureAlt ?? string.Empty, Caption = record.FigureCaption }
                : null,
            Passage = record.Type == QuestionTypes.Passage
                ? new PassageDraftDto { Title = record.PassageTitle ?? string.Empty, Body = new RichTextDto { Html = record.PassageBodyHtml ?? string.Empty } }
                : null,
            AlternateAnswers = AlternateAnswers.Parse(record.AlternateAnswers).Select(answer => answer.ToDto()).ToList(),
            MarksToAll = record.MarksToAll,
            Status = record.Status,
            UsedInTests = record.UsedInTests,
            Answered = answered,
            UpdatedAt = record.UpdatedOn,
            CreatedBy = record.CreatedByName,
            Replaces = replaces,
        };
    }

    /// <summary>The answer key a saved question has now.</summary>
    public static AnswerKey ToAnswerKey(this QuestionRecord record)
    {
        var options = record.Type == QuestionTypes.Numerical ? new List<OptionJson>() : ParseOptions(record.Options);
        return new AnswerKey(
            record.Type,
            record.MarksCorrect,
            record.MarksLost,
            record.NumericAnswer,
            record.NumericAnswer is null ? null : record.NumericTolerance ?? 0,
            options.Select(option => option.Key).ToList(),
            options.Where(option => option.Correct).Select(option => option.Key).ToList(),
            AlternateAnswers.Parse(record.AlternateAnswers),
            record.MarksToAll);
    }

    /// <summary>The answer key a question would have if this were saved.</summary>
    public static AnswerKey ToAnswerKey(this QuestionWrite write) =>
        new(
            write.Type,
            write.Marks,
            write.Negative,
            write.NumericAnswer,
            write.NumericAnswer is null ? null : write.NumericTolerance ?? 0,
            write.Options.Select(option => option.Key).ToList(),
            write.Options.Where(option => option.Correct).Select(option => option.Key).ToList(),
            write.Alternates,
            write.MarksToAll);

    public static AlternateAnswerDto ToDto(this AlternateAnswer answer) => answer.Value is { } value
        ? new AlternateAnswerDto { Numeric = new NumericAnswerDto { Value = value, Tolerance = answer.Tolerance } }
        : new AlternateAnswerDto { Keys = answer.Keys };

    /// <summary>The answers as they are stored: letters in order, the same answer once, and always in the same
    /// order, because the key lock compares what is stored as it is.</summary>
    public static IReadOnlyList<AlternateAnswer>? ToAlternates(this IReadOnlyList<AlternateAnswerDto>? answers) =>
        answers?
            .Select(answer => answer.Numeric is { } numeric
                ? new AlternateAnswer([], numeric.Value, numeric.Tolerance)
                : new AlternateAnswer((answer.Keys ?? []).Order(StringComparer.Ordinal).ToList()))
            .DistinctBy(answer => answer.Canonical)
            .OrderBy(answer => answer.Canonical, StringComparer.Ordinal)
            .ToList();

    public static ImportRowErrorDto ToDto(this ImportErrorRecord error)
    {
        MappingConfig.Register();
        return error.Adapt<ImportRowErrorDto>();
    }

    public static TeacherSubjectDto ToDto(this TeacherSubjectRecord subject)
    {
        MappingConfig.Register();
        return subject.Adapt<TeacherSubjectDto>();
    }

    public static MarkingSchemeDto MarkingOf(decimal correct, decimal lost) =>
        new() { Correct = correct, Wrong = lost == 0 ? 0 : -lost };

    /// <summary>
    /// A request body can leave out parts or send null for them, even where the type says they are always there.
    /// This fills those in, so the validators and the service never meet a null.
    /// </summary>
    public static QuestionInputDto Normalized(this QuestionInputDto input) =>
        input with
        {
            Exam = input.Exam ?? string.Empty,
            Subject = (input.Subject ?? string.Empty).Trim(),
            Topic = (input.Topic ?? string.Empty).Trim(),
            Type = input.Type ?? string.Empty,
            Difficulty = input.Difficulty ?? string.Empty,
            Stem = RichOf(input.Stem),
            Options = (input.Options ?? [])
                .Where(option => option is not null)
                .Select(option => new QuestionOptionDto { Key = option.Key ?? string.Empty, Text = RichOf(option.Text) })
                .ToList(),
            CorrectKeys = (input.CorrectKeys ?? []).Where(key => key is not null).ToList(),
            Solution = RichOf(input.Solution),
            Marking = input.Marking ?? new MarkingSchemeDto(),
            Figure = input.Figure is null
                ? null
                : new QuestionFigureDto
                {
                    Src = (input.Figure.Src ?? string.Empty).Trim(),
                    Alt = (input.Figure.Alt ?? string.Empty).Trim(),
                    Caption = string.IsNullOrWhiteSpace(input.Figure.Caption) ? null : input.Figure.Caption.Trim(),
                },
            AlternateAnswers = input.AlternateAnswers?.Where(answer => answer is not null).ToList(),
            Passage = input.Passage is null
                ? null
                : new PassageDraftDto { Title = (input.Passage.Title ?? string.Empty).Trim(), Body = RichOf(input.Passage.Body) },
        };

    private static RichTextDto RichOf(RichTextDto? text) => new() { Html = text?.Html ?? string.Empty };

    private static List<OptionJson> ParseOptions(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        return JsonSerializer.Deserialize<List<OptionJson>>(json, Json) ?? [];
    }
}
