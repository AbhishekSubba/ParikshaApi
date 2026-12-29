using Npgsql;

namespace Pariksha.Infrastructure.Persistence;

internal static class PostgresErrors
{
    /// <summary>Raised by fn_staff_update and fn_staff_remove when the change would leave an institute with no admin.</summary>
    public const string LastAdmin = "PK001";

    /// <summary>Raised when a change would alter the answer key of a question that students have already attempted.</summary>
    public const string QuestionLocked = "PK010";

    /// <summary>Raised when a published question does not have the right number of correct options.</summary>
    public const string QuestionIncomplete = "PK011";

    /// <summary>Raised when a subject or topic is removed while questions still use it.</summary>
    public const string TaxonomyInUse = "PK012";

    /// <summary>Raised when a test that has opened is changed.</summary>
    public const string TestLocked = "PK020";

    /// <summary>Raised when an exam code is not one of the exams in the database.</summary>
    public const string UnknownExam = "PK021";

    public static bool IsUnique(PostgresException exception, string constraintName) =>
        exception.SqlState == PostgresErrorCodes.UniqueViolation && exception.ConstraintName == constraintName;

    public static bool IsLastAdmin(PostgresException exception) => exception.SqlState == LastAdmin;

    public static bool IsQuestionLocked(PostgresException exception) => exception.SqlState == QuestionLocked;

    public static bool IsQuestionIncomplete(PostgresException exception) => exception.SqlState == QuestionIncomplete;

    public static bool IsTaxonomyInUse(PostgresException exception) => exception.SqlState == TaxonomyInUse;

    public static bool IsTestLocked(PostgresException exception) => exception.SqlState == TestLocked;

    public static bool IsUnknownExam(PostgresException exception) => exception.SqlState == UnknownExam;

    /// <summary>A value the table's check constraint does not allow.</summary>
    public static bool IsCheckViolation(PostgresException exception) => exception.SqlState == PostgresErrorCodes.CheckViolation;

    /// <summary>A subject or topic that was removed between the check and the save.</summary>
    public static bool IsForeignKey(PostgresException exception) => exception.SqlState == PostgresErrorCodes.ForeignKeyViolation;
}
