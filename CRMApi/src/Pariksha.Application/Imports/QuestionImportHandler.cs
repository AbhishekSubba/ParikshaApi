using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Imports;

/// <summary>Imports questions from a sheet. They are saved as drafts, so a teacher reads each one before it goes live.</summary>
public sealed class QuestionImportHandler : IImportHandler
{
    private readonly ITaxonomyRepository _taxonomy;
    private readonly ISubjectAccess _subjectAccess;
    private readonly QuestionSheetChecker _checker;
    private readonly IImportRepository _imports;

    public QuestionImportHandler(
        ITaxonomyRepository taxonomy,
        ISubjectAccess subjectAccess,
        QuestionSheetChecker checker,
        IImportRepository imports)
    {
        _taxonomy = taxonomy;
        _subjectAccess = subjectAccess;
        _checker = checker;
        _imports = imports;
    }

    public string Kind => ImportKinds.Questions;

    public string RequiredPermission => Permissions.EditQuestions;

    public IReadOnlyList<IReadOnlyList<string>> Template => QuestionSheetTemplate.Rows;

    public string TemplateName => "question-template";

    public async Task<Result<ImportCheck>> CheckAsync(ImportContext context, SheetData sheet, CancellationToken cancellationToken)
    {
        var checkedSheet = await RunAsync(context, sheet, cancellationToken);
        if (checkedSheet.IsFailure)
        {
            return checkedSheet.Error;
        }

        var value = checkedSheet.Value;
        return new ImportCheck(value.TotalRows, value.Valid.Count, value.ErrorRows, value.DuplicateRows, value.Errors);
    }

    public async Task<Result<ImportSaved>> CommitAsync(ImportContext context, Guid jobId, SheetData sheet, CancellationToken cancellationToken)
    {
        var checkedSheet = await RunAsync(context, sheet, cancellationToken);
        if (checkedSheet.IsFailure)
        {
            return checkedSheet.Error;
        }

        var value = checkedSheet.Value;
        var imported = await _imports.CommitQuestionsAsync(context.TenantId, context.UserId, jobId, value.Valid, cancellationToken);
        return new ImportSaved(imported, value.ErrorRows + value.DuplicateRows);
    }

    private async Task<Result<CheckedQuestionSheet>> RunAsync(ImportContext context, SheetData sheet, CancellationToken cancellationToken)
    {
        var taxonomy = TaxonomyIndex.From(await _taxonomy.ListAsync(context.TenantId, cancellationToken));
        var allowed = await _subjectAccess.GetAllowedAsync(context.TenantId, cancellationToken);
        return await _checker.CheckAsync(context.TenantId, sheet.Rows, taxonomy, allowed, cancellationToken);
    }
}
