using System.Text.Json;
using Npgsql;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Content;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class ImportRepository : IImportRepository
{
    private readonly IDbExecutor _db;

    public ImportRepository(IDbExecutor db)
    {
        _db = db;
    }

    public async Task CreateAsync(Guid tenantId, Guid userId, NewImportJob job, CancellationToken cancellationToken)
    {
        // The routine reads the problems as {row, column_name, message, fix}.
        var errors = JsonSerializer.Serialize(job.Errors.Select(error => new
        {
            row = error.RowNumber,
            column_name = error.ColumnName,
            message = error.Message,
            fix = error.Fix,
        }));

        await _db.ScalarAsync<Guid>(
            DbScope.ForTenant(tenantId),
            "fn_import_create",
            new
            {
                tenantId,
                id = job.Id,
                userId,
                kind = job.Kind,
                fileName = job.FileName,
                sheetName = job.SheetName,
                sizeBytes = job.SizeBytes,
                content = job.Content,
                totalRows = job.TotalRows,
                validRows = job.ValidRows,
                errorRows = job.ErrorRows,
                duplicateRows = job.DuplicateRows,
                errorsTruncated = job.ErrorsTruncated,
                errors,
            },
            cancellationToken);
    }

    public Task<ImportJobRecord?> GetAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<ImportJobRecord>(
            DbScope.ForTenant(tenantId),
            "fn_import_get",
            new { tenantId, userId, id },
            cancellationToken);

    public Task<IReadOnlyList<ImportErrorRecord>> GetErrorsAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryAsync<ImportErrorRecord>(
            DbScope.ForTenant(tenantId),
            "fn_import_errors",
            new { tenantId, userId, id },
            cancellationToken);

    public Task<ClaimedImport?> ClaimAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<ClaimedImport>(
            DbScope.ForTenant(tenantId),
            "fn_import_claim",
            new { tenantId, userId, id },
            cancellationToken);

    public Task CancelAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken) =>
        _db.ExecuteAsync(
            DbScope.ForTenant(tenantId),
            "sp_import_cancel",
            new { tenantId, userId, id },
            cancellationToken);

    public Task FailAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.ExecuteAsync(
            DbScope.ForTenant(tenantId),
            "sp_import_fail",
            new { tenantId, id },
            cancellationToken);

    public Task<int> CommitQuestionsAsync(Guid tenantId, Guid userId, Guid jobId, IReadOnlyList<ImportQuestionRow> rows, CancellationToken cancellationToken)
    {
        // The routine reads the rows as {id, family, subject_id, topic_id, ..., options: [{key, html, correct, ord}]}.
        var json = JsonSerializer.Serialize(rows.Select(row => new
        {
            id = row.Id,
            family = row.Question.Family,
            subject_id = row.Question.SubjectId,
            topic_id = row.Question.TopicId,
            type = row.Question.Type,
            difficulty = row.Question.Difficulty,
            stem_html = row.Question.StemHtml,
            stem_text = row.Question.StemText,
            stem_hash = row.Question.StemHash,
            solution_html = row.Question.SolutionHtml,
            marks = row.Question.Marks,
            negative = row.Question.Negative,
            numeric_answer = row.Question.NumericAnswer,
            numeric_tolerance = row.Question.NumericTolerance,
            figure_url = row.Question.FigureUrl,
            figure_alt = row.Question.FigureAlt,
            options = row.Question.Options.Select(option => new { key = option.Key, html = option.Html, correct = option.Correct, ord = option.Order }),
            alternate_answers = AlternateAnswers.ToElement(row.Question.Alternates ?? []),
            marks_to_all = row.Question.MarksToAll,
        }));

        return _db.ScalarAsync<int>(
            DbScope.ForTenant(tenantId),
            "fn_import_questions_commit",
            new { tenantId, userId, jobId, rows = json },
            cancellationToken);
    }

    public async Task<int> CommitStudentsAsync(Guid tenantId, Guid userId, Guid jobId, IReadOnlyList<ImportStudentRow> rows, CancellationToken cancellationToken)
    {
        // The routine reads the rows as {id, email, email_key, name, phone, city, batch_id}.
        var json = JsonSerializer.Serialize(rows.Select(row => new
        {
            id = row.Id,
            email = row.Email,
            email_key = row.EmailKey,
            name = row.Name,
            phone = row.Phone,
            city = row.City,
            batch_id = row.BatchId,
        }));

        try
        {
            return await _db.ScalarAsync<int>(
                DbScope.ForTenant(tenantId),
                "fn_import_students_commit",
                new { tenantId, actorId = userId, jobId, rows = json },
                cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // A Gmail that belongs to another institute cannot be seen from here, so only the database could tell. Nothing was saved.
            return -2;
        }
    }

    public async Task<int> CommitLeadsAsync(Guid tenantId, Guid userId, string userName, Guid jobId, IReadOnlyList<ImportLeadRow> rows, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(rows.Select(row => new
        {
            id = row.Id,
            name = row.Name,
            phone = row.Phone,
            email = row.Email,
            email_key = row.EmailKey,
            city = row.City,
            parent_name = row.ParentName,
            exam_code = row.ExamCode,
            target_year = row.TargetYear,
            level = row.Level,
            source = row.Source,
            referred_by = row.ReferredBy,
            preferred_batch = row.PreferredBatch,
            counsellor_id = row.CounsellorId,
            course_fee = row.CourseFee,
            admission_payment = row.AdmissionPayment,
            instalment_count = row.InstalmentCount,
            whatsapp_opt_in = row.WhatsappOptIn,
        }));

        try
        {
            return await _db.ScalarAsync<int>(
                DbScope.ForTenant(tenantId),
                "fn_import_leads_commit",
                new { tenantId, actorId = userId, actorName = userName, jobId, rows = json },
                cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Another lead took one of the phone numbers between the check and the save. Nothing was saved.
            return -2;
        }
    }
}
