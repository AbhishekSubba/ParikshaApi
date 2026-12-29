using Pariksha.Domain.Content;

namespace Pariksha.Application.Imports;

/// <summary>
/// The subjects and topics of an institute, held in memory for the length of one import, so checking
/// 5,000 rows makes no database calls for names. Names are matched without regard to case.
/// </summary>
public sealed class TaxonomyIndex
{
    public sealed record TopicEntry(Guid Id, string Name);

    public sealed class SubjectEntry
    {
        private readonly Dictionary<string, TopicEntry> _topics = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<TopicEntry> _ordered = [];

        public SubjectEntry(Guid id, string name)
        {
            Id = id;
            Name = name;
        }

        public Guid Id { get; }

        public string Name { get; }

        /// <summary>In display order.</summary>
        public IReadOnlyList<TopicEntry> Topics => _ordered;

        public IReadOnlyList<string> TopicNames => _ordered.Select(topic => topic.Name).ToList();

        internal void Add(TopicEntry topic)
        {
            _topics[topic.Name] = topic;
            _ordered.Add(topic);
        }

        public TopicEntry? FindTopic(string name) =>
            _topics.TryGetValue(name.Trim(), out var topic) ? topic : null;
    }

    private readonly Dictionary<string, List<SubjectEntry>> _byFamily = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, (string Family, SubjectEntry Subject)> _byId = [];

    private TaxonomyIndex()
    {
    }

    /// <summary>Builds the index from the rows of fn_taxonomy_list, which are already in display order.</summary>
    public static TaxonomyIndex From(IEnumerable<TaxonomyRow> rows)
    {
        var index = new TaxonomyIndex();
        var subjects = new Dictionary<Guid, SubjectEntry>();

        foreach (var row in rows)
        {
            if (!subjects.TryGetValue(row.SubjectId, out var subject))
            {
                subject = new SubjectEntry(row.SubjectId, row.SubjectName);
                subjects[row.SubjectId] = subject;
                index._byId[row.SubjectId] = (row.Family, subject);

                if (!index._byFamily.TryGetValue(row.Family, out var list))
                {
                    list = [];
                    index._byFamily[row.Family] = list;
                }

                list.Add(subject);
            }

            if (row.TopicId is { } topicId && row.TopicName is { } topicName)
            {
                subject.Add(new TopicEntry(topicId, topicName));
            }
        }

        return index;
    }

    public IReadOnlyList<SubjectEntry> SubjectsOf(string family) =>
        _byFamily.TryGetValue(family, out var list) ? list : [];

    public SubjectEntry? FindSubject(Guid id) => _byId.TryGetValue(id, out var found) ? found.Subject : null;

    /// <summary>The exam group of a subject, or null for an unknown subject.</summary>
    public string? FamilyOf(Guid subjectId) => _byId.TryGetValue(subjectId, out var found) ? found.Family : null;

    public SubjectEntry? FindSubject(string family, string name)
    {
        var wanted = name.Trim();
        return wanted.Length == 0
            ? null
            : SubjectsOf(family).FirstOrDefault(subject => string.Equals(subject.Name, wanted, StringComparison.OrdinalIgnoreCase));
    }
}
