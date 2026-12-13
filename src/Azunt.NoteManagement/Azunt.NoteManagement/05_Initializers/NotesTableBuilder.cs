using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Azunt.NoteManagement;

public class NotesTableBuilder
{
    private readonly string _connectionString;
    private readonly ILogger _logger;
    private readonly NoteManagementOptions _options;
    private string Table => _options.QualifiedTableName;

    public NotesTableBuilder(string connectionString, ILogger<NotesTableBuilder> logger)
        : this(connectionString, logger, new NoteManagementOptions()) { }

    public NotesTableBuilder(string connectionString, ILogger<NotesTableBuilder> logger, NoteManagementOptions options)
        : this(connectionString, (ILogger)logger, options) { }

    internal NotesTableBuilder(string connectionString, ILogger logger, NoteManagementOptions options)
    {
        _connectionString = connectionString;
        _logger = logger;
        _options = options.Snapshot();
    }

    public void BuildMasterDatabase() => Build(_connectionString, "master DB");

    public void BuildTenantDatabases()
    {
        List<string> connections;
        try
        {
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            using var command = new SqlCommand("SELECT ConnectionString FROM dbo.Tenants", connection);
            using var reader = command.ExecuteReader();
            connections = new List<string>();
            while (reader.Read())
                if (!reader.IsDBNull(0) && !string.IsNullOrWhiteSpace(reader.GetString(0)))
                    connections.Add(reader.GetString(0));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to read tenant connections for {Table}.", Table);
            if (_options.FailOnSchemaError) throw;
            return;
        }
        for (int i = 0; i < connections.Count; i++)
            Build(connections[i], $"tenant DB #{i + 1}");
    }

    private void Build(string connectionString, string target)
    {
        try
        {
            EnsureNotesTable(connectionString);
            _logger.LogInformation("{Table} table processed ({Target}).", Table, target);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Schema initialization failed for {Table} ({Target}).", Table, target);
            if (_options.FailOnSchemaError) throw;
        }
    }

    private static readonly Dictionary<string, string> ExpectedColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Active"] = "BIT NOT NULL DEFAULT (1)",
        ["ParentId"] = "BIGINT NULL",
        ["ParentKey"] = "NVARCHAR(255) NULL",
        ["CreatedBy"] = "NVARCHAR(255) NULL",
        ["Created"] = "DATETIMEOFFSET(7) NOT NULL DEFAULT (SYSDATETIMEOFFSET())",
        ["ModifiedBy"] = "NVARCHAR(255) NULL",
        ["Modified"] = "DATETIMEOFFSET(7) NULL",
        ["Name"] = "NVARCHAR(255) NULL",
        ["PostDate"] = "DATETIME NULL DEFAULT (GETDATE())",
        ["PostIp"] = "NVARCHAR(20) NULL",
        ["Title"] = "NVARCHAR(255) NULL",
        ["Content"] = "NVARCHAR(MAX) NULL",
        ["Category"] = "NVARCHAR(255) NULL DEFAULT (N'Free')",
        ["Email"] = "NVARCHAR(255) NULL",
        ["Password"] = "NVARCHAR(255) NULL",
        ["ReadCount"] = "INT NULL DEFAULT (0)",
        ["Encoding"] = "NVARCHAR(20) NULL",
        ["Homepage"] = "NVARCHAR(100) NULL",
        ["ModifyDate"] = "DATETIME NULL",
        ["ModifyIp"] = "NVARCHAR(15) NULL",
        ["CommentCount"] = "INT NULL",
        ["IsPinned"] = "BIT NULL",
        ["FileName"] = "NVARCHAR(255) NULL",
        ["FileSize"] = "INT NULL",
        ["DownCount"] = "INT NULL DEFAULT (0)",
        ["Ref"] = "INT NULL DEFAULT (0)",
        ["Step"] = "INT NULL DEFAULT (0)",
        ["RefOrder"] = "INT NULL DEFAULT (0)",
        ["AnswerNum"] = "INT NULL DEFAULT (0)",
        ["ParentNum"] = "INT NULL DEFAULT (0)",
        ["Status"] = "NVARCHAR(255) NULL",
        ["TenantId"] = "BIGINT NULL",
        ["TenantName"] = "NVARCHAR(255) NULL",
        ["AppId"] = "INT NULL",
        ["AppName"] = "NVARCHAR(255) NULL",
        ["ModuleId"] = "INT NULL",
        ["ModuleName"] = "NVARCHAR(255) NULL",
        ["IsLocked"] = "BIT NULL",
        ["Vote"] = "INT NULL",
        ["Weather"] = "TINYINT NULL",
        ["ReplyEmail"] = "BIT NULL",
        ["Published"] = "BIT NULL",
        ["BoardType"] = "NVARCHAR(100) NULL",
        ["BoardName"] = "NVARCHAR(255) NULL",
        ["NickName"] = "NVARCHAR(255) NULL",
        ["IconName"] = "NVARCHAR(100) NULL",
        ["Price"] = "DECIMAL(18,2) NULL",
        ["Community"] = "NVARCHAR(255) NULL",
        ["StartDate"] = "DATETIMEOFFSET(7) NULL",
        ["EndDate"] = "DATETIMEOFFSET(7) NULL",
        ["Video"] = "NVARCHAR(1024) NULL",
        ["SecurityLevel"] = "NVARCHAR(10) NULL",
        ["AvailableCustomerLevel"] = "NVARCHAR(10) NULL",
        ["Num"] = "INT NULL",
        ["UID"] = "INT NULL",
        ["UserId"] = "NVARCHAR(255) NULL",
        ["UserName"] = "NVARCHAR(255) NULL",
        ["DivisionId"] = "INT NULL",
        ["CategoryId"] = "INT NULL",
        ["BoardId"] = "INT NULL",
        ["ApplicationId"] = "INT NULL",
        ["IsDeleted"] = "BIT NOT NULL DEFAULT (0)",
        ["DeletedBy"] = "NVARCHAR(255) NULL",
        ["Deleted"] = "DATETIMEOFFSET(7) NULL",
        ["ApprovalStatus"] = "NVARCHAR(50) NULL",
        ["ApprovalBy"] = "NVARCHAR(255) NULL",
        ["ApprovalDate"] = "DATETIMEOFFSET(7) NULL",
        ["UserAgent"] = "NVARCHAR(512) NULL",
        ["Referer"] = "NVARCHAR(512) NULL",
        ["SessionId"] = "NVARCHAR(255) NULL",
        ["DisplayOrder"] = "INT NOT NULL DEFAULT (0)",
        ["ViewRoles"] = "NVARCHAR(255) NULL",
        ["Tags"] = "NVARCHAR(255) NULL",
        ["LikeCount"] = "INT NULL",
        ["DislikeCount"] = "INT NULL",
        ["Rating"] = "DECIMAL(3,2) NULL",
        ["Culture"] = "NVARCHAR(10) NULL",
        ["IsSystem"] = "BIT NULL",
        ["SearchKeywords"] = "NVARCHAR(1024) NULL",
        ["SortKey"] = "NVARCHAR(255) NULL",
        ["Version"] = "INT NULL",
        ["HistoryGroupId"] = "UNIQUEIDENTIFIER NULL",
        ["IsNotified"] = "BIT NULL",
        ["IsSubscribed"] = "BIT NULL",
        ["ExternalId"] = "NVARCHAR(255) NULL",
        ["ExternalUrl"] = "NVARCHAR(1024) NULL",
        ["SourceType"] = "NVARCHAR(50) NULL",
        ["IsMobile"] = "BIT NULL",
    };

    private static readonly Dictionary<string, string> Defaults = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Active"] = "(1)", ["IsDeleted"] = "(0)", ["Created"] = "(SYSDATETIMEOFFSET())",
        ["DisplayOrder"] = "(0)", ["Category"] = "(N'Free')", ["Ref"] = "(0)",
        ["Step"] = "(0)", ["RefOrder"] = "(0)", ["AnswerNum"] = "(0)",
        ["ParentNum"] = "(0)", ["ReadCount"] = "(0)", ["DownCount"] = "(0)"
    };

    private sealed record Column(string Type, short Length, bool Nullable, bool Identity,
        bool HasDefault, bool Generated, bool PrimaryKey);

    private Dictionary<string, Column> ReadColumns(SqlConnection connection, SqlTransaction transaction)
    {
        using var command = new SqlCommand(@"
SELECT c.name, TYPE_NAME(c.system_type_id), c.max_length, c.is_nullable, c.is_identity,
       CAST(CASE WHEN c.default_object_id <> 0 THEN 1 ELSE 0 END AS bit),
       CAST(CASE WHEN c.is_computed = 1 OR c.generated_always_type <> 0 OR c.system_type_id = 189 THEN 1 ELSE 0 END AS bit),
       CAST(CASE WHEN EXISTS (SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic
            ON i.object_id = ic.object_id AND i.index_id = ic.index_id
            WHERE i.object_id = c.object_id AND i.is_primary_key = 1
            AND ic.column_id = c.column_id AND ic.key_ordinal > 0) THEN 1 ELSE 0 END AS bit)
FROM sys.columns c
JOIN sys.tables t ON c.object_id = t.object_id
JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = N'dbo' AND t.name = @TableName;", connection, transaction);
        command.Parameters.AddWithValue("@TableName", _options.TableName);
        using var reader = command.ExecuteReader();
        var columns = new Dictionary<string, Column>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
            columns.Add(reader.GetString(0), new Column(reader.GetString(1), reader.GetInt16(2),
                reader.GetBoolean(3), reader.GetBoolean(4), reader.GetBoolean(5), reader.GetBoolean(6), reader.GetBoolean(7)));
        return columns;
    }

    private void ValidateColumns(Dictionary<string, Column> columns)
    {
        void Conflict(string reason) => throw new InvalidOperationException(
            $"Incompatible note table {Table}: {reason}. Choose a separate Azunt:NoteManagement:TableName or migrate explicitly. No schema changes were applied.");

        if (!columns.TryGetValue("Id", out var id) || id.Type != "bigint" || !id.Identity || id.Nullable || !id.PrimaryKey
            || columns.Values.Count(c => c.PrimaryKey) != 1)
            Conflict("Id must be the single BIGINT IDENTITY primary key");

        // Validate only entity-mapped columns; leave historical optional columns untouched.
        var mapped = new Dictionary<string, (string Type, int MinBytes, bool Required)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Active"] = ("bit", 0, false), ["IsDeleted"] = ("bit", 0, true),
            ["Created"] = ("datetimeoffset", 0, true), ["DisplayOrder"] = ("int", 0, true),
            ["Name"] = ("nvarchar", 510, false), ["CreatedBy"] = ("nvarchar", 510, false),
            ["Category"] = ("nvarchar", 510, false), ["FileName"] = ("nvarchar", 510, false),
            ["ParentKey"] = ("nvarchar", 510, false), ["Title"] = ("nvarchar", 510, false),
            ["Content"] = ("nvarchar", -1, false), ["FileSize"] = ("int", 0, false),
            ["DownCount"] = ("int", 0, false), ["ParentId"] = ("bigint", 0, false)
        };
        foreach (var (name, rule) in mapped)
        {
            if (!columns.TryGetValue(name, out var column)) continue;
            // 1.0.x used NTEXT for Content and NVARCHAR(512) for Title; accept both.
            bool legacyContent = name == "Content" && column.Type == "ntext";
            bool lengthOk = rule.MinBytes == 0 || column.Length == -1 ||
                (rule.MinBytes > 0 && column.Length >= rule.MinBytes);
            if ((!legacyContent && (column.Type != rule.Type || !lengthOk)) || column.Generated || column.Identity)
                Conflict($"column {name} has an incompatible SQL type or generation rule");
            if (rule.Required && column.Nullable)
                Conflict($"column {name} must be NOT NULL");
            if (!rule.Required && !column.Nullable && name != "Active")
                Conflict($"column {name} must allow NULL");
        }
        foreach (var (name, column) in columns)
            if (name != "Id" && !mapped.ContainsKey(name) && !column.Nullable && !column.HasDefault && !column.Generated && !column.Identity)
                Conflict($"unmapped required column {name} has no default");
    }

    private void EnsureNotesTable(string connectionString)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        // Serialize concurrent app instances targeting the same table within a database.
        using (var command = new SqlCommand(@"
DECLARE @result int;
EXEC @result = sys.sp_getapplock @Resource = @Resource, @LockMode = 'Exclusive',
    @LockOwner = 'Transaction', @LockTimeout = 30000;
IF @result < 0 THROW 50000, 'Could not acquire note schema initialization lock.', 1;", connection, transaction))
        {
            command.CommandTimeout = 60;
            command.Parameters.AddWithValue("@Resource", "Azunt.NoteManagement:dbo:" + _options.TableName.ToUpperInvariant());
            command.ExecuteNonQuery();
        }

        var columns = ReadColumns(connection, transaction);
        bool created = columns.Count == 0;
        if (created)
        {
            Execute(connection, transaction, $"CREATE TABLE {Table} ([Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY, " +
                string.Join(", ", ExpectedColumns.Select(c => $"[{c.Key}] {c.Value}")) + ");");
        }
        else
        {
            // Validate before any ALTER or INSERT. Existing data and column types are never rewritten.
            ValidateColumns(columns);
            var missing = ExpectedColumns.Where(c => !columns.ContainsKey(c.Key)).ToList();
            if (missing.Count > 0)
                Execute(connection, transaction, $"ALTER TABLE {Table} ADD " +
                    string.Join(", ", missing.Select(c => $"[{c.Key}] {c.Value}")) + ";");

            var defaults = Defaults.Where(c => columns.TryGetValue(c.Key, out var column) && !column.HasDefault && !column.Generated && !column.Identity);
            var sql = string.Join("\n", defaults.Select(c => $"ALTER TABLE {Table} ADD DEFAULT {c.Value} FOR [{c.Key}];"));
            if (sql.Length > 0) Execute(connection, transaction, sql);
        }

        if (_options.EnableSeeding)
        {
            // Samples are inserted only for an empty, validated Azunt table; disabled by default.
            Execute(connection, transaction, $@"
IF NOT EXISTS (SELECT 1 FROM {Table} WITH (UPDLOCK, HOLDLOCK))
    INSERT INTO {Table} ([Active], [IsDeleted], [Created], [CreatedBy], [Name], [Title], [Content], [DisplayOrder])
    VALUES (1, 0, SYSDATETIMEOFFSET(), N'System', N'Initial Note 1', N'Initial Note 1', N'', 1),
           (1, 0, SYSDATETIMEOFFSET(), N'System', N'Initial Note 2', N'Initial Note 2', N'', 2);");
        }
        transaction.Commit();
        if (created) _logger.LogInformation("Created note table {Table}.", Table);
    }

    private static void Execute(SqlConnection connection, SqlTransaction transaction, string sql)
    {
        using var command = new SqlCommand(sql, connection, transaction) { CommandTimeout = 60 };
        command.ExecuteNonQuery();
    }

    public static void Run(IServiceProvider services, bool forMaster, string? optionalConnectionString = null)
    {
        var logger = services.GetRequiredService<ILogger<NotesTableBuilder>>();
        var config = services.GetRequiredService<IConfiguration>();
        var options = services.GetService<NoteManagementOptions>() ?? NoteManagementOptions.FromConfiguration(config);
        try
        {
            var connectionString = string.IsNullOrWhiteSpace(optionalConnectionString)
                ? config.GetConnectionString("DefaultConnection") : optionalConnectionString;
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("DefaultConnection is not configured in appsettings.json.");
            var builder = new NotesTableBuilder(connectionString, logger, options);
            if (forMaster) builder.BuildMasterDatabase(); else builder.BuildTenantDatabases();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error running NotesTableBuilder.Run.");
            if (options.FailOnSchemaError) throw;
        }
    }
}
