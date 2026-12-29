using Npgsql;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Content;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class TaxonomyRepository : ITaxonomyRepository
{
    private const string SubjectNameIndex = "ux_subjects_name";
    private const string TopicNameIndex = "ux_topics_name";

    private readonly IDbExecutor _db;

    public TaxonomyRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<TaxonomyRow>> ListAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryAsync<TaxonomyRow>(
            DbScope.ForTenant(tenantId),
            "fn_taxonomy_list",
            new { tenantId },
            cancellationToken);

    public Task<ResolvedTaxonomy?> ResolveAsync(Guid tenantId, string family, string subject, string topic, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<ResolvedTaxonomy>(
            DbScope.ForTenant(tenantId),
            "fn_taxonomy_resolve",
            new { tenantId, family, subject, topic },
            cancellationToken);

    public Task<SubjectRecord?> GetSubjectAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<SubjectRecord>(
            DbScope.ForTenant(tenantId),
            "fn_subjects_get",
            new { tenantId, id },
            cancellationToken);

    public Task<Guid?> GetSubjectIdOfTopicAsync(Guid tenantId, Guid topicId, CancellationToken cancellationToken) =>
        _db.ScalarAsync<Guid?>(
            DbScope.ForTenant(tenantId),
            "fn_topics_get_subject",
            new { tenantId, id = topicId },
            cancellationToken);

    public async Task<Result<SubjectRecord>> CreateSubjectAsync(Guid tenantId, Guid id, string family, string name, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _db.QueryFirstOrDefaultAsync<SubjectRecord>(
                DbScope.ForTenant(tenantId),
                "fn_subjects_create",
                new { tenantId, id, family, name },
                cancellationToken);

            return created ?? throw new InvalidOperationException("fn_subjects_create returned no row.");
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, SubjectNameIndex))
        {
            return Errors.NameTaken;
        }
    }

    public async Task<Result> RenameSubjectAsync(Guid tenantId, Guid id, string name, CancellationToken cancellationToken)
    {
        try
        {
            var renamed = await _db.ScalarAsync<bool>(
                DbScope.ForTenant(tenantId),
                "fn_subjects_rename",
                new { tenantId, id, name },
                cancellationToken);

            return renamed ? Result.Success() : Errors.SubjectNotFound;
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, SubjectNameIndex))
        {
            return Errors.NameTaken;
        }
    }

    public async Task<Result> RemoveSubjectAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var removed = await _db.ScalarAsync<bool>(
                DbScope.ForTenant(tenantId),
                "fn_subjects_remove",
                new { tenantId, id },
                cancellationToken);

            return removed ? Result.Success() : Errors.SubjectNotFound;
        }
        catch (PostgresException exception) when (PostgresErrors.IsTaxonomyInUse(exception))
        {
            return Errors.TaxonomyInUse;
        }
    }

    public async Task<Result<TopicRecord>> CreateTopicAsync(Guid tenantId, Guid id, Guid subjectId, string name, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _db.QueryFirstOrDefaultAsync<TopicRecord>(
                DbScope.ForTenant(tenantId),
                "fn_topics_create",
                new { tenantId, id, subjectId, name },
                cancellationToken);

            if (created is null)
            {
                return Errors.SubjectNotFound;
            }

            return created;
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, TopicNameIndex))
        {
            return Errors.NameTaken;
        }
    }

    public async Task<Result> RenameTopicAsync(Guid tenantId, Guid id, string name, CancellationToken cancellationToken)
    {
        try
        {
            var renamed = await _db.ScalarAsync<bool>(
                DbScope.ForTenant(tenantId),
                "fn_topics_rename",
                new { tenantId, id, name },
                cancellationToken);

            return renamed ? Result.Success() : Errors.TopicNotFound;
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, TopicNameIndex))
        {
            return Errors.NameTaken;
        }
    }

    public async Task<Result> RemoveTopicAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var removed = await _db.ScalarAsync<bool>(
                DbScope.ForTenant(tenantId),
                "fn_topics_remove",
                new { tenantId, id },
                cancellationToken);

            return removed ? Result.Success() : Errors.TopicNotFound;
        }
        catch (PostgresException exception) when (PostgresErrors.IsTaxonomyInUse(exception))
        {
            return Errors.TaxonomyInUse;
        }
    }

    public Task BackfillAsync(CancellationToken cancellationToken) =>
        _db.ExecuteAsync(DbScope.Platform, "sp_taxonomy_backfill", null, cancellationToken);
}
