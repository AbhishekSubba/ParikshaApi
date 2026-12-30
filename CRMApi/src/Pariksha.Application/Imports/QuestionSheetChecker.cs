using System.Globalization;
using System.Text.RegularExpressions;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Imports;

/// <summary>The outcome of checking a question sheet. Nothing is saved.</summary>
public sealed record CheckedQuestionSheet(
    int TotalRows,
    int DuplicateRows,
    int ErrorRows,
    IReadOnlyList<ImportErrorRecord> Errors,
    IReadOnlyList<ImportQuestionRow> Valid);

/// <summary>
/// Checks every row of a question sheet, the same way as the React importer, and reports each problem
/// with the row, the column, what is wrong and how to fix it. A row with any problem is skipped as a
/// whole. A row whose question is already in the bank, or earlier in the sheet, is skipped as a duplicate.
/// </summary>
public sealed partial class QuestionSheetChecker
{
    private sealed record ColumnSpec(string Key, string Label, string[] Names, bool Required);

    private static readonly ColumnSpec[] Columns =
    [
        new("exam", "Exam", ["exam"], true),
        new("subject", "Subject", ["subject"], true),
        new("topic", "Topic", ["topic"], true),
        new("type", "Type", ["type", "questiontype"], true),
        new("difficulty", "Difficulty", ["difficulty", "level"], true),
        new("stem", "Question text", ["questiontext", "question", "stem"], true),
        new("a", "Option A", ["optiona", "a"], true),
        new("b", "Option B", ["optionb", "b"], true),
        new("c", "Option C", ["optionc", "c"], true),
        new("d", "Option D", ["optiond", "d"], true),
        new("answer", "Correct answer", ["correctanswer", "answer", "correct"], true),
        new("numeric", "Numeric answer", ["numericanswer", "numeric"], false),
        new("tolerance", "Tolerance", ["tolerance"], false),
        new("solution", "Solution", ["solution", "explanation"], false),
        new("marks", "Marks", ["marks", "correctmarks"], false),
        new("negative", "Negative marks", ["negativemarks", "negative"], false),
        new("image", "Image URL", ["imageurl", "image", "figure"], false),
        new("also", "Also accept", ["alsoaccept", "alternateanswers", "alternateanswer"], false),
        new("toall", "Marks to all", ["markstoall", "dropped"], false),
    ];

    private static readonly string[] OptionColumnKeys = ["a", "b", "c", "d"];

    [GeneratedRegex(@"^https://[^\s/]+/[^\s""'<>]*\.(png|jpe?g|gif|webp|svg)(\?[^\s""'<>]*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ImageUrlPattern();

    [GeneratedRegex(@"[\s,;/&]+", RegexOptions.CultureInvariant)]
    private static partial Regex AnswerSeparator();

    private sealed record RowOutcome(List<ImportErrorRecord> Errors, QuestionWrite? Question);

    private readonly IQuestionRepository _questions;

    public QuestionSheetChecker(IQuestionRepository questions)
    {
        _questions = questions;
    }

    /// <param name="rows">The first row is the header.</param>
    /// <param name="allowedSubjects">The subjects a limited teacher may use, or null when there is no limit.</param>
    public async Task<Result<CheckedQuestionSheet>> CheckAsync(
        Guid tenantId,
        IReadOnlyList<IReadOnlyList<string>> rows,
        TaxonomyIndex taxonomy,
        IReadOnlySet<Guid>? allowedSubjects,
        CancellationToken cancellationToken)
    {
        if (rows.Count < 2)
        {
            return Errors.ImportEmpty;
        }

        var (index, missing) = FindColumns(rows[0]);
        if (missing.Count > 0)
        {
            return Errors.ImportColumnsMissing(missing);
        }

        var filled = 0;
        for (var i = 1; i < rows.Count; i++)
        {
            if (!IsBlankRow(rows[i]))
            {
                filled++;
            }
        }

        if (filled == 0)
        {
            return Errors.ImportEmpty;
        }

        if (filled > ImportLimits.MaxRows)
        {
            return Errors.ImportTooManyRows(ImportLimits.MaxRows);
        }

        var errors = new List<ImportErrorRecord>();
        var failedRows = new HashSet<int>();
        var candidates = new List<QuestionWrite>();

        for (var i = 1; i < rows.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (IsBlankRow(rows[i]))
            {
                continue;
            }

            // The header is row 1, like the numbers Excel shows.
            var rowNumber = i + 1;
            var outcome = CheckRow(rows[i], index, rowNumber, taxonomy, allowedSubjects);
            if (outcome.Errors.Count > 0 || outcome.Question is null)
            {
                errors.AddRange(outcome.Errors);
                failedRows.Add(rowNumber);
                continue;
            }

            candidates.Add(outcome.Question);
        }

        var hashes = candidates.Select(candidate => candidate.StemHash).Where(hash => hash.Length > 0).Distinct().ToList();
        var known = hashes.Count == 0
            ? new HashSet<string>(StringComparer.Ordinal)
            : new HashSet<string>(await _questions.GetExistingStemHashesAsync(tenantId, hashes, cancellationToken), StringComparer.Ordinal);

        var valid = new List<ImportQuestionRow>();
        var duplicates = 0;
        foreach (var candidate in candidates)
        {
            if (candidate.StemHash.Length > 0 && !known.Add(candidate.StemHash))
            {
                duplicates++;
                continue;
            }

            valid.Add(new ImportQuestionRow(Guid.CreateVersion7(), candidate));
        }

        return new CheckedQuestionSheet(filled, duplicates, failedRows.Count, errors, valid);
    }

    private static (Dictionary<string, int> Index, List<string> Missing) FindColumns(IReadOnlyList<string> header)
    {
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var missing = new List<string>();
        var normalised = header.Select(SheetVocabulary.Normal).ToList();

        foreach (var column in Columns)
        {
            var found = normalised.FindIndex(cell => column.Names.Contains(cell, StringComparer.Ordinal));
            if (found >= 0)
            {
                index[column.Key] = found;
            }
            else if (column.Required)
            {
                missing.Add(column.Label);
            }
        }

        return (index, missing);
    }

    private static bool IsBlankRow(IReadOnlyList<string> cells) =>
        cells.All(cell => string.IsNullOrWhiteSpace(cell));

    private static RowOutcome CheckRow(
        IReadOnlyList<string> cells,
        Dictionary<string, int> index,
        int rowNumber,
        TaxonomyIndex taxonomy,
        IReadOnlySet<Guid>? allowedSubjects)
    {
        var errors = new List<ImportErrorRecord>();

        string Get(string key) =>
            index.TryGetValue(key, out var at) && at < cells.Count ? cells[at].Trim() : string.Empty;

        void Fail(string column, string message, string fix) =>
            errors.Add(new ImportErrorRecord { RowNumber = rowNumber, ColumnName = column, Message = message, Fix = fix });

        // Exam, subject, topic
        var examText = Get("exam");
        var family = SheetVocabulary.ExamNames.TryGetValue(SheetVocabulary.Normal(examText), out var foundFamily) ? foundFamily : null;
        if (family is null)
        {
            Fail("Exam", examText.Length > 0 ? $"\"{examText}\" is not an exam we teach." : "The exam is empty.", "Use JEE, NEET, UPSC, SSC or Banking.");
        }

        TaxonomyIndex.SubjectEntry? subject = null;
        if (family is not null)
        {
            var subjectText = Get("subject");
            subject = taxonomy.FindSubject(family, subjectText);
            if (subject is null)
            {
                var names = taxonomy.SubjectsOf(family).Select(item => item.Name).ToList();
                var guess = DidYouMean.Find(subjectText, names);
                Fail(
                    "Subject",
                    subjectText.Length > 0 ? $"Subject \"{subjectText}\" was not found for {ExamFamilies.Label(family)}." : "The subject is empty.",
                    guess is not null ? $"Did you mean \"{guess}\"?"
                        : names.Count > 0 ? $"Use one of: {string.Join(", ", names)}."
                        : "Add this subject in the question bank first.");
            }
            else if (allowedSubjects is not null && !allowedSubjects.Contains(subject.Id))
            {
                Fail(
                    "Subject",
                    $"You can add questions only in the subjects you were given. \"{subject.Name}\" is not one of them.",
                    "Ask your admin to add this subject to your list, or remove these rows.");
            }
        }

        TaxonomyIndex.TopicEntry? topic = null;
        if (subject is not null)
        {
            var topicText = Get("topic");
            topic = subject.FindTopic(topicText);
            if (topic is null)
            {
                var guess = DidYouMean.Find(topicText, subject.TopicNames);
                Fail(
                    "Topic",
                    topicText.Length > 0 ? $"Topic \"{topicText}\" was not found in {subject.Name}." : "The topic is empty.",
                    guess is not null ? $"Did you mean \"{guess}\"?" : "Pick a topic from the filter list in the question bank.");
            }
        }

        // Type and difficulty
        var typeText = Get("type");
        var type = SheetVocabulary.TypeNames.TryGetValue(SheetVocabulary.Normal(typeText), out var foundType) ? foundType : null;
        if (type is null)
        {
            Fail("Type", typeText.Length > 0 ? $"\"{typeText}\" is not a question type we can import." : "The type is empty.", "Use Single, Multiple or Numerical.");
        }

        var difficultyText = Get("difficulty");
        var difficulty = SheetVocabulary.DifficultyNames.TryGetValue(SheetVocabulary.Normal(difficultyText), out var foundDifficulty) ? foundDifficulty : null;
        if (difficulty is null)
        {
            var alias = SheetVocabulary.DifficultyAliases.TryGetValue(SheetVocabulary.Normal(difficultyText), out var foundAlias) ? foundAlias : null;
            Fail(
                "Difficulty",
                difficultyText.Length > 0 ? $"\"{difficultyText}\" is not one of Easy, Medium or Hard." : "The difficulty is empty.",
                alias is not null ? $"Use \"{alias}\"." : "Use Easy, Medium or Hard.");
        }

        // Question text, solution and options: each may hold formulas.
        var stemText = Get("stem");
        var stem = RichCell.FromCell(stemText);
        if (stemText.Length == 0)
        {
            Fail("Question text", "The question text is empty.", "Write the question in this column.");
        }
        else if (stem.Problem is not null)
        {
            Fail("Question text", $"{stem.Problem}.", RichCell.FixFor(stem.Problem));
        }

        var solution = RichCell.FromCell(Get("solution"));
        if (solution.Problem is not null)
        {
            Fail("Solution", $"{solution.Problem}.", RichCell.FixFor(solution.Problem));
        }

        var options = new List<(string Key, string Html)>();
        for (var position = 0; position < OptionColumnKeys.Length; position++)
        {
            var letter = OptionKeys.Standard[position];
            var label = $"Option {letter}";
            var text = Get(OptionColumnKeys[position]);
            var converted = RichCell.FromCell(text);

            if (type is not null && type != QuestionTypes.Numerical)
            {
                if (text.Length == 0)
                {
                    var kind = type == QuestionTypes.Multiple ? "Multiple" : "Single";
                    Fail(label, $"{label} is empty. {kind}-correct questions need four options.", $"Fill in option {letter}.");
                }
                else if (converted.Problem is not null)
                {
                    Fail(label, $"{converted.Problem}.", RichCell.FixFor(converted.Problem));
                }
            }

            options.Add((letter, converted.Html));
        }

        // The answer
        var correctKeys = new List<string>();
        double? numericValue = null;
        double? numericTolerance = null;

        if (type == QuestionTypes.Numerical)
        {
            var numericText = Get("numeric");
            if (numericText.Length == 0)
            {
                Fail("Numeric answer", "Numerical questions need a numeric answer.", "Enter the answer as a number, for example 12.5.");
            }
            else if (!TryNumber(numericText, out var value))
            {
                Fail("Numeric answer", $"The value \"{numericText}\" is not a number.", "Enter digits only, for example 12.5.");
            }
            else
            {
                var toleranceText = Get("tolerance");
                var tolerance = 0d;
                if (toleranceText.Length > 0 && (!TryNumber(toleranceText, out tolerance) || tolerance < 0))
                {
                    Fail("Tolerance", $"The value \"{toleranceText}\" is not a valid tolerance.", "Enter 0 for an exact answer, or a number such as 0.5.");
                }
                else
                {
                    numericValue = value;
                    numericTolerance = tolerance;
                }
            }
        }
        else if (type is not null)
        {
            var letters = AnswerSeparator()
                .Split(Get("answer").ToUpperInvariant())
                .Where(letter => letter.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            var bad = letters.FirstOrDefault(letter => !OptionKeys.Standard.Contains(letter));

            if (bad is not null)
            {
                Fail("Correct answer", $"\"{bad}\" is not a valid answer. Use A, B, C or D.", "Change it to a letter from A to D.");
            }
            else if (letters.Count == 0)
            {
                if (type == QuestionTypes.Multiple)
                {
                    Fail("Correct answer", "A multiple-correct question needs at least one correct option.", "Enter answers like A,C.");
                }
                else
                {
                    Fail("Correct answer", "The correct answer is empty.", "Enter A, B, C or D.");
                }
            }
            else if (type == QuestionTypes.Single && letters.Count > 1)
            {
                Fail("Correct answer", "A single-correct question has exactly one answer.", "Keep one letter, or change the type to Multiple.");
            }
            else
            {
                correctKeys = letters;
            }
        }

        // What else the key accepts: "A,C | A,B,C", or "3.14 | 0.5" for a number, with the tolerance of the row.
        var alternates = new List<AlternateAnswer>();
        var alsoText = Get("also");
        if (alsoText.Length > 0 && (correctKeys.Count > 0 || numericValue is not null))
        {
            var problem = ReadAlternates(alsoText, type!, correctKeys, numericValue, numericTolerance ?? 0, alternates);
            if (problem is not null)
            {
                Fail("Also accept", problem, type == QuestionTypes.Numerical
                    ? "Enter numbers with | between them, for example 3.14 | 0.5."
                    : type == QuestionTypes.Multiple ? "Put | between two answers, for example A,C | A,B,C." : "Enter one letter, or letters with | between them, for example B | D.");
            }
        }

        var toAllText = Get("toall");
        var marksToAll = SheetVocabulary.Normal(toAllText) is "yes" or "y" or "true" or "1";
        if (!marksToAll && toAllText.Length > 0 && SheetVocabulary.Normal(toAllText) is not ("no" or "n" or "false" or "0"))
        {
            Fail("Marks to all", $"The value \"{toAllText}\" is not Yes or No.", "Write Yes for a question the exam dropped. Otherwise leave it empty.");
        }

        // Marks
        var (defaultMarks, defaultLost) = family is not null && type is not null
            ? MarkingDefaults.For(family, type)
            : (4m, 1m);
        var marks = defaultMarks;
        var lost = defaultLost;

        var marksText = Get("marks");
        if (marksText.Length > 0)
        {
            if (TryAmount(marksText, out var value) && value >= QuestionLimits.MinMarks && value <= QuestionLimits.MaxMarks)
            {
                marks = value;
            }
            else
            {
                Fail("Marks", $"The value \"{marksText}\" is not a number from {Inv(QuestionLimits.MinMarks)} to {Inv(QuestionLimits.MaxMarks)}.", "Enter a number such as 4.");
            }
        }

        var negativeText = Get("negative");
        if (negativeText.Length > 0)
        {
            // Sheets write the penalty as 1 or -1. Both mean one mark is taken off.
            if (TryAmount(negativeText, out var value) && Math.Abs(value) <= QuestionLimits.MaxLost)
            {
                lost = Math.Abs(value);
            }
            else
            {
                Fail("Negative marks", $"The value \"{negativeText}\" is not a number from 0 to {Inv(QuestionLimits.MaxLost)}.", "Enter the marks lost for a wrong answer, for example 1.");
            }
        }

        // Picture
        string? figureUrl = null;
        string? figureAlt = null;
        var imageText = Get("image");
        if (imageText.Length > 0)
        {
            if (imageText.Length > QuestionLimits.MaxFigureUrlLength || !ImageUrlPattern().IsMatch(imageText))
            {
                Fail("Image URL", "This is not a link to an image.", "Use a link that starts with https:// and ends in .png, .jpg or .webp.");
            }
            else
            {
                figureUrl = imageText;
                figureAlt = $"Figure for the {topic?.Name ?? "question"}";
            }
        }

        if (errors.Count > 0 || family is null || subject is null || topic is null || type is null || difficulty is null)
        {
            return new RowOutcome(errors, null);
        }

        var plain = RichTextRules.ToPlainText(stem.Html);
        var write = new QuestionWrite(
            family,
            subject.Id,
            topic.Id,
            type,
            difficulty,
            stem.Html,
            plain,
            RichTextRules.StemHash(plain),
            solution.Html,
            marks,
            lost,
            numericValue,
            numericTolerance,
            figureUrl,
            figureAlt,
            null,
            QuestionStatuses.Draft,
            type == QuestionTypes.Numerical
                ? []
                : options.Select((option, position) => new OptionWrite(option.Key, option.Html, correctKeys.Contains(option.Key), position + 1)).ToList(),
            null,
            alternates,
            marksToAll);

        return new RowOutcome(errors, write);
    }

    /// <summary>Fills answers and returns null, or returns what is wrong.</summary>
    private static string? ReadAlternates(
        string text, string type, List<string> correctKeys, double? numeric, double tolerance, List<AlternateAnswer> answers)
    {
        foreach (var part in text.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            AlternateAnswer answer;
            if (type == QuestionTypes.Numerical)
            {
                // A number may bring its own tolerance: "3.14 ± 0.01".
                var pieces = part.Split('±', 3);
                var own = tolerance;
                if (pieces.Length > 2 || !TryNumber(pieces[0], out var value) || (pieces.Length == 2 && (!TryNumber(pieces[1], out own) || own < 0)))
                {
                    return "One of the values is not a number.";
                }

                answer = new AlternateAnswer([], value, own);
                if (value == numeric && own == tolerance)
                {
                    return $"\"{part}\" is already the correct answer.";
                }
            }
            else
            {
                var letters = AnswerSeparator().Split(part.ToUpperInvariant()).Where(letter => letter.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
                if (letters.Count == 0 || letters.Exists(letter => !OptionKeys.Standard.Contains(letter)))
                {
                    return $"\"{part}\" is not a valid answer. Use A, B, C or D.";
                }

                if (type != QuestionTypes.Multiple && letters.Count > 1)
                {
                    return "A single-correct question takes one letter in each accepted answer.";
                }

                answer = new AlternateAnswer(letters);
                if (letters.ToHashSet(StringComparer.Ordinal).SetEquals(correctKeys))
                {
                    return $"\"{part}\" is already the correct answer.";
                }
            }

            if (answers.TrueForAll(other => other.Canonical != answer.Canonical))
            {
                answers.Add(answer);

                // Stop at once: a cell can hold any number of values, and each is compared with the ones before it.
                if (answers.Count > AlternateAnswers.Max)
                {
                    return $"There are more than {AlternateAnswers.Max} other answers.";
                }
            }
        }

        answers.Sort((left, right) => string.CompareOrdinal(left.Canonical, right.Canonical));
        return null;
    }

    private static string Inv(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static string CleanNumber(string text) =>
        text.Replace('−', '-').Replace('–', '-').Replace(",", string.Empty, StringComparison.Ordinal).Trim();

    /// <summary>The database refuses 1e300 and above, so a sheet with such a number has to fail here and not while it is saved.</summary>
    private static bool TryNumber(string text, out double value) =>
        double.TryParse(CleanNumber(text), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value) && Math.Abs(value) < 1e300;

    /// <summary>A number with at most two decimals, because marks are stored with two.</summary>
    private static bool TryAmount(string text, out decimal value) =>
        decimal.TryParse(CleanNumber(text), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && decimal.Round(value, 2) == value;
}
