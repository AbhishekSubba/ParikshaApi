namespace Pariksha.Domain.Results;

/// <summary>How a student did on one topic of a test. Total counts every question on the topic that took part, answered or not.</summary>
public sealed record TopicScore(string Subject, string Topic, int Correct, int Total, decimal Accuracy);

/// <summary>Picks the topics the report praises and the ones it asks the student to revise.</summary>
public static class TopicInsights
{
    public const decimal StrongFrom = 75m;
    public const decimal WeakUpTo = 60m;
    public const int MostTopics = 3;

    /// <summary>One entry for each topic, with the accuracy to one decimal place (62.5 for five out of eight).</summary>
    public static IReadOnlyList<TopicScore> Group(IEnumerable<(string Subject, string Topic, bool Correct)> questions) =>
        questions
            .GroupBy(question => (question.Subject, question.Topic))
            .Select(group =>
            {
                var total = group.Count();
                var correct = group.Count(question => question.Correct);
                return new TopicScore(group.Key.Subject, group.Key.Topic, correct, total, Math.Round(100m * correct / total, 1, MidpointRounding.AwayFromZero));
            })
            .ToList();

    /// <summary>Topics at 75 per cent or better, best first.</summary>
    public static IReadOnlyList<TopicScore> Strongest(IReadOnlyList<TopicScore> topics) =>
        Pick(topics, topic => topic.Accuracy >= StrongFrom, topic => -topic.Accuracy);

    /// <summary>Topics at 60 per cent or worse, worst first.</summary>
    public static IReadOnlyList<TopicScore> Weakest(IReadOnlyList<TopicScore> topics) =>
        Pick(topics, topic => topic.Accuracy <= WeakUpTo, topic => topic.Accuracy);

    /// <summary>
    /// At most three. A topic with three or more questions comes before one with two, so a single lucky guess is never
    /// called a strength. A topic with one question says too little to be named at all.
    /// </summary>
    private static List<TopicScore> Pick(IReadOnlyList<TopicScore> topics, Func<TopicScore, bool> passes, Func<TopicScore, decimal> order)
    {
        var candidates = topics
            .Where(passes)
            .OrderBy(order)
            .ThenByDescending(topic => topic.Total)
            .ThenBy(topic => topic.Topic, StringComparer.Ordinal)
            .ToList();

        var solid = candidates.Where(topic => topic.Total >= 3);
        var thin = candidates.Where(topic => topic.Total == 2);
        return solid.Concat(thin).Take(MostTopics).ToList();
    }
}
