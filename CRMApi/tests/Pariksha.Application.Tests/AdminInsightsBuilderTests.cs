using Pariksha.Application.Results;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Tests;

public sealed class AdminInsightsBuilderTests
{
    [Fact]
    public void Reports_on_questions_lead_to_the_list_of_every_open_report()
    {
        var item = Assert.Single(AdminInsightsBuilder.Attention(new AttentionRow { ReportedQuestions = 3 }));

        Assert.Equal("reported-questions", item.Kind);
        Assert.Equal(3, item.Count);
        Assert.Equal("/admin/question-issues?category=all", item.To);
    }
}
