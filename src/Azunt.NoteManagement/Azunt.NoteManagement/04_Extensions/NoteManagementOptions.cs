using Microsoft.Extensions.Configuration;
using System.Text.RegularExpressions;

namespace Azunt.NoteManagement;

public class NoteManagementOptions
{
    public const string SectionName = "Azunt:NoteManagement";
    public string TableName { get; set; } = "Notes";
    public bool EnableSeeding { get; set; }
    public bool FailOnSchemaError { get; set; }

    internal static NoteManagementOptions FromConfiguration(IConfiguration? configuration)
    {
        var section = configuration?.GetSection(SectionName);
        return new NoteManagementOptions
        {
            TableName = section?[nameof(TableName)] ?? "Notes",
            EnableSeeding = ReadBoolean(section?[nameof(EnableSeeding)]),
            FailOnSchemaError = ReadBoolean(section?[nameof(FailOnSchemaError)])
        };
    }

    private static bool ReadBoolean(string? value) => value is not null && bool.Parse(value);

    internal string ValidatedTableName()
    {
        if (TableName is null || !Regex.IsMatch(TableName, @"\A[A-Za-z_][A-Za-z0-9_]{0,127}\z"))
            throw new ArgumentException("Note table name must be a single SQL identifier (1-128 ASCII letters, digits or underscores; first character cannot be a digit).", nameof(TableName));
        return TableName;
    }

    internal NoteManagementOptions Snapshot() => new()
    {
        TableName = ValidatedTableName(), EnableSeeding = EnableSeeding, FailOnSchemaError = FailOnSchemaError
    };

    internal string QualifiedTableName => $"[dbo].[{ValidatedTableName()}]";
}
