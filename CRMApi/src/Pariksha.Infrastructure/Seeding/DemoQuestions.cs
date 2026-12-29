using Pariksha.Application.Abstractions;
using Pariksha.Domain.Content;

namespace Pariksha.Infrastructure.Seeding;

/// <summary>
/// A few original sample questions for the demo institute, so the question bank is not empty the first time
/// someone opens it. They use subjects and topics that every institute starts with.
/// </summary>
internal static class DemoQuestions
{
    internal sealed record Sample(string Family, string Subject, string Topic, QuestionWrite Write);

    private static string Formula(string latex) => $"<span data-latex=\"{latex}\"></span>";

    private static IReadOnlyList<OptionWrite> Options(string correct, params string[] texts) =>
        texts.Select((text, position) => new OptionWrite(
                OptionKeys.Standard[position],
                $"<p>{text}</p>",
                correct.Split(',').Contains(OptionKeys.Standard[position]),
                position + 1))
            .ToList();

    private static Sample Make(
        string family, string subject, string topic, string type, string difficulty, string stemHtml, string solutionHtml,
        decimal marks, decimal lost, string status, IReadOnlyList<OptionWrite> options, double? numeric = null)
    {
        var stemText = RichTextRules.ToPlainText(stemHtml);
        return new Sample(
            family,
            subject,
            topic,
            new QuestionWrite(
                family,
                Guid.Empty,
                Guid.Empty,
                type,
                difficulty,
                stemHtml,
                stemText,
                RichTextRules.StemHash(stemText),
                solutionHtml,
                marks,
                lost,
                numeric,
                numeric is null ? null : 0d,
                null,
                null,
                null,
                status,
                options,
                null));
    }

    public static IReadOnlyList<Sample> All { get; } =
    [
        Make(
            "jee", "Physics", "Laws of Motion", "single", "medium",
            $"<p>A block of mass {Formula("2")} kg is pulled with a force of {Formula("10")} N on a smooth floor. Its acceleration is:</p>",
            $"<p>Acceleration is force divided by mass: {Formula("a = \\frac{F}{m} = \\frac{10}{2} = 5")} m/s².</p>",
            4, 1, "published",
            Options("B", "2 m/s²", "5 m/s²", "8 m/s²", "12 m/s²")),

        Make(
            "jee", "Physics", "Optics", "multiple", "hard",
            "<p>Which of these statements about a concave mirror are correct?</p>",
            $"<p>The focal length is half the radius of curvature, {Formula("f = R/2")}. A concave mirror can form a real image. An object at the centre of curvature has its image there too. A concave mirror does not always form a virtual image.</p>",
            4, 2, "published",
            Options("A,B,D",
                "Its focal length is half its radius of curvature",
                "It can form a real image",
                "It always forms a virtual image",
                "An object at the centre of curvature has its image at the same place")),

        Make(
            "jee", "Mathematics", "Quadratic Equations", "numerical", "easy",
            $"<p>The sum of the roots of {Formula("x^2 - 7x + 12 = 0")} is</p>",
            $"<p>For {Formula("ax^2 + bx + c = 0")} the sum of the roots is {Formula("-b/a")}. Here it is {Formula("7")}.</p>",
            4, 0, "published",
            [],
            numeric: 7),

        Make(
            "neet", "Zoology", "Human reproduction", "single", "easy",
            "<p>Which hormone triggers ovulation?</p>",
            "<p>A surge of luteinising hormone (LH) in the middle of the menstrual cycle causes the follicle to release the egg.</p>",
            4, 1, "published",
            Options("B", "FSH", "LH", "Oxytocin", "Prolactin")),

        // A draft, so the bank shows the Draft tab with something in it: no solution yet.
        Make(
            "neet", "Botany", "Photosynthesis", "single", "medium",
            "<p>The enzyme that fixes carbon dioxide in the Calvin cycle is:</p>",
            string.Empty,
            4, 1, "draft",
            Options("B", "PEP carboxylase", "RuBisCO", "ATP synthase", "Hexokinase")),
    ];
}
