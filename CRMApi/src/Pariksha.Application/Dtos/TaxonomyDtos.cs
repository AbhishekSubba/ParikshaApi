namespace Pariksha.Application.Dtos;

/// <summary>A subject with the names of its topics. The same shape as the React app's TaxonomySubject.</summary>
public sealed record TaxonomySubjectDto
{
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<string> Topics { get; init; } = [];
}

/// <summary>The subjects of one exam group. The same shape as the React app's TaxonomyExam.</summary>
public sealed record TaxonomyExamDto
{
    /// <summary>jee, neet, upsc, ssc or banking.</summary>
    public string Exam { get; init; } = string.Empty;
    public IReadOnlyList<TaxonomySubjectDto> Subjects { get; init; } = [];
}

public sealed record TopicItemDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
}

public sealed record SubjectItemDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<TopicItemDto> Topics { get; init; } = [];
}

/// <summary>The same taxonomy with ids, for the screen that adds, renames and removes subjects and topics.</summary>
public sealed record TaxonomyManageExamDto
{
    public string Exam { get; init; } = string.Empty;
    public IReadOnlyList<SubjectItemDto> Subjects { get; init; } = [];
}

/// <summary>POST /admin/taxonomy/subjects</summary>
public sealed record CreateSubjectRequest(string Exam, string Name);

/// <summary>POST /admin/taxonomy/subjects/{id}/topics</summary>
public sealed record CreateTopicRequest(string Name);

/// <summary>PUT /admin/taxonomy/subjects/{id} and PUT /admin/taxonomy/topics/{id}</summary>
public sealed record RenameRequest(string Name);

/// <summary>PUT /admin/staff/{id}/subjects. An empty list removes the limit.</summary>
public sealed record SetTeacherSubjectsRequest(IReadOnlyList<Guid> SubjectIds);

public sealed record TeacherSubjectDto
{
    public Guid Id { get; init; }
    public string Exam { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}

/// <summary>A teacher's own subjects. With none, the teacher can write questions of every subject but cannot make a test yet.</summary>
public sealed record TeacherSubjectsDto
{
    public IReadOnlyList<TeacherSubjectDto> Subjects { get; init; } = [];
}
