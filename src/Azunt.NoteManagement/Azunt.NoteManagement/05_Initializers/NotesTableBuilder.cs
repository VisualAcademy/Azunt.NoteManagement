using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;

namespace Azunt.NoteManagement
{
    public class NotesTableBuilder
    {
        private readonly string _connectionString;
        private readonly ILogger<NotesTableBuilder> _logger;

        public NotesTableBuilder(string connectionString, ILogger<NotesTableBuilder> logger)
        {
            _connectionString = connectionString;
            _logger = logger;
        }

        public void BuildMasterDatabase()
        {
            try
            {
                EnsureNotesTable(_connectionString);
                _logger.LogInformation("Notes table processed (master DB).");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing Notes table (master DB).");
            }
        }

        public void BuildTenantDatabases()
        {
            var tenantConnectionStrings = GetTenantConnectionStrings();

            for (int i = 0; i < tenantConnectionStrings.Count; i++)
            {
                var connStr = tenantConnectionStrings[i];
                var tenantIndex = i + 1;

                try
                {
                    EnsureNotesTable(connStr);
                    _logger.LogInformation("Notes table processed (tenant DB #{Index}).", tenantIndex);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing tenant DB #{Index}.", tenantIndex);
                }
            }
        }

        private List<string> GetTenantConnectionStrings()
        {
            var result = new List<string>();

            using var connection = new SqlConnection(_connectionString);
            connection.Open();

            using var cmd = new SqlCommand("SELECT ConnectionString FROM dbo.Tenants", connection);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                var connStr = reader["ConnectionString"]?.ToString();
                if (!string.IsNullOrWhiteSpace(connStr))
                {
                    result.Add(connStr);
                }
            }

            return result;
        }

        private void EnsureNotesTable(string connectionString)
        {
            using var connection = new SqlConnection(connectionString);
            connection.Open();

            using var checkTableCmd = new SqlCommand(@"
SELECT COUNT(*)
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_SCHEMA = 'dbo'
  AND TABLE_NAME = 'Notes';", connection);

            int exists = (int)checkTableCmd.ExecuteScalar();

            if (exists == 0)
            {
                using var createCmd = new SqlCommand(@"
CREATE TABLE [dbo].[Notes] (
    [Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,                    -- 고유 ID
    [Active] BIT NOT NULL CONSTRAINT [DF_Notes_Active] DEFAULT ((1)),  -- 활성 상태
    [IsDeleted] BIT NOT NULL CONSTRAINT [DF_Notes_IsDeleted] DEFAULT ((0)), -- 소프트 삭제
    [Created] DATETIMEOFFSET(7) NOT NULL CONSTRAINT [DF_Notes_Created] DEFAULT (SYSDATETIMEOFFSET()), -- 생성 일시
    [CreatedBy] NVARCHAR(255) NULL,                                    -- 생성자
    [Name] NVARCHAR(255) NULL,                                         -- 노트 이름
    [Category] NVARCHAR(255) NULL CONSTRAINT [DF_Notes_Category] DEFAULT (N'Free'), -- 카테고리
    [DisplayOrder] INT NOT NULL CONSTRAINT [DF_Notes_DisplayOrder] DEFAULT ((0)),    -- 정렬 순서
    [FileName] NVARCHAR(255) NULL,                                     -- 실제 저장된 파일명
    [FileSize] INT NULL,                                               -- 파일 크기
    [DownCount] INT NULL,                                              -- 다운로드 횟수
    [ParentId] BIGINT NULL,                                            -- 부모 ID
    [ParentKey] NVARCHAR(255) NULL,
    [Ref] INT NULL CONSTRAINT [DF_Notes_Ref] DEFAULT ((0)),
    [Step] INT NULL CONSTRAINT [DF_Notes_Step] DEFAULT ((0)),
    [RefOrder] INT NULL CONSTRAINT [DF_Notes_RefOrder] DEFAULT ((0)),
    [AnswerNum] INT NULL CONSTRAINT [DF_Notes_AnswerNum] DEFAULT ((0)),
    [ParentNum] INT NULL CONSTRAINT [DF_Notes_ParentNum] DEFAULT ((0))
);", connection);

                createCmd.ExecuteNonQuery();
                _logger.LogInformation("Notes table created.");
            }

            var expectedColumns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Active"] = "BIT NULL",
                ["ParentId"] = "BIGINT NULL",
                ["ParentKey"] = "NVARCHAR(255) NULL",
                ["CreatedBy"] = "NVARCHAR(255) NULL",
                ["Created"] = "DATETIMEOFFSET(7) NULL",
                ["ModifiedBy"] = "NVARCHAR(255) NULL",
                ["Modified"] = "DATETIMEOFFSET(7) NULL",
                ["Name"] = "NVARCHAR(255) NULL",
                ["PostDate"] = "DATETIME NULL",
                ["PostIp"] = "NVARCHAR(20) NULL",
                ["Title"] = "NVARCHAR(512) NULL",
                ["Content"] = "NTEXT NULL",
                ["Category"] = "NVARCHAR(255) NULL",
                ["Email"] = "NVARCHAR(255) NULL",
                ["Password"] = "NVARCHAR(255) NULL",
                ["ReadCount"] = "INT NULL",
                ["Encoding"] = "NVARCHAR(20) NULL",
                ["Homepage"] = "NVARCHAR(100) NULL",
                ["ModifyDate"] = "DATETIME NULL",
                ["ModifyIp"] = "NVARCHAR(15) NULL",
                ["CommentCount"] = "INT NULL",
                ["IsPinned"] = "BIT NULL",
                ["FileName"] = "NVARCHAR(255) NULL",
                ["FileSize"] = "INT NULL",
                ["DownCount"] = "INT NULL",
                ["Ref"] = "INT NULL",
                ["Step"] = "INT NULL",
                ["RefOrder"] = "INT NULL",
                ["AnswerNum"] = "INT NULL",
                ["ParentNum"] = "INT NULL",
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
                ["IsDeleted"] = "BIT NULL",
                ["DeletedBy"] = "NVARCHAR(255) NULL",
                ["Deleted"] = "DATETIMEOFFSET(7) NULL",
                ["ApprovalStatus"] = "NVARCHAR(50) NULL",
                ["ApprovalBy"] = "NVARCHAR(255) NULL",
                ["ApprovalDate"] = "DATETIMEOFFSET(7) NULL",
                ["UserAgent"] = "NVARCHAR(512) NULL",
                ["Referer"] = "NVARCHAR(512) NULL",
                ["SessionId"] = "NVARCHAR(255) NULL",
                ["DisplayOrder"] = "INT NULL",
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
                ["IsMobile"] = "BIT NULL"
            };

            foreach (var column in expectedColumns)
            {
                using var checkColumnCmd = new SqlCommand(@"
SELECT COUNT(*)
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo'
  AND TABLE_NAME = 'Notes'
  AND COLUMN_NAME = @ColumnName;", connection);

                checkColumnCmd.Parameters.AddWithValue("@ColumnName", column.Key);

                int columnExists = (int)checkColumnCmd.ExecuteScalar();

                if (columnExists == 0)
                {
                    using var alterCmd = new SqlCommand($@"
ALTER TABLE [dbo].[Notes]
ADD [{column.Key}] {column.Value};", connection);

                    alterCmd.ExecuteNonQuery();
                    _logger.LogInformation("Column [{Column}] added to Notes table.", column.Key);
                }
            }

            EnsurePrimaryKeyOnId(connection);
            EnsureActiveDefault(connection);
            EnsureIsDeletedDefault(connection);
            EnsureCreatedDefault(connection);
            EnsureDisplayOrderDefault(connection);
            EnsureCategoryDefault(connection);
            EnsureRefDefault(connection);
            EnsureStepDefault(connection);
            EnsureRefOrderDefault(connection);
            EnsureAnswerNumDefault(connection);
            EnsureParentNumDefault(connection);
            EnsureReadCountDefault(connection);
            EnsureDownCountDefault(connection);

            using var cmdCountRows = new SqlCommand("SELECT COUNT(*) FROM [dbo].[Notes]", connection);
            int rowCount = (int)cmdCountRows.ExecuteScalar();

            if (rowCount == 0)
            {
                using var cmdInsertDefaults = new SqlCommand(@"
INSERT INTO [dbo].[Notes] ([Active], [IsDeleted], [Created], [CreatedBy], [Name], [DisplayOrder])
VALUES
    (1, 0, SYSDATETIMEOFFSET(), N'System', N'Initial Note 1', 1),
    (1, 0, SYSDATETIMEOFFSET(), N'System', N'Initial Note 2', 2);", connection);

                int inserted = cmdInsertDefaults.ExecuteNonQuery();
                _logger.LogInformation("Notes default data inserted: {Count} rows.", inserted);
            }
        }

        private void EnsurePrimaryKeyOnId(SqlConnection connection)
        {
            using var cmd = new SqlCommand(@"
IF EXISTS (
    SELECT 1
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'dbo'
      AND TABLE_NAME = 'Notes'
      AND COLUMN_NAME = 'Id'
)
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM sys.key_constraints kc
        WHERE kc.parent_object_id = OBJECT_ID(N'[dbo].[Notes]')
          AND kc.type = 'PK'
    )
    BEGIN
        ALTER TABLE [dbo].[Notes]
        ADD PRIMARY KEY CLUSTERED ([Id] ASC);
    END
END", connection);

            cmd.ExecuteNonQuery();
        }

        private void EnsureActiveDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "Active", "DF_Notes_Active", "((1))");

        private void EnsureIsDeletedDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "IsDeleted", "DF_Notes_IsDeleted", "((0))");

        private void EnsureCreatedDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "Created", "DF_Notes_Created", "(SYSDATETIMEOFFSET())");

        private void EnsureDisplayOrderDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "DisplayOrder", "DF_Notes_DisplayOrder", "((0))");

        private void EnsureCategoryDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "Category", "DF_Notes_Category", "(N'Free')");

        private void EnsureRefDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "Ref", "DF_Notes_Ref", "((0))");

        private void EnsureStepDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "Step", "DF_Notes_Step", "((0))");

        private void EnsureRefOrderDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "RefOrder", "DF_Notes_RefOrder", "((0))");

        private void EnsureAnswerNumDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "AnswerNum", "DF_Notes_AnswerNum", "((0))");

        private void EnsureParentNumDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "ParentNum", "DF_Notes_ParentNum", "((0))");

        private void EnsureReadCountDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "ReadCount", "DF_Notes_ReadCount", "((0))");

        private void EnsureDownCountDefault(SqlConnection connection)
            => EnsureDefaultConstraint(connection, "Notes", "DownCount", "DF_Notes_DownCount", "((0))");

        private void EnsureDefaultConstraint(
            SqlConnection connection,
            string tableName,
            string columnName,
            string constraintName,
            string defaultExpression)
        {
            using var cmd = new SqlCommand($@"
IF EXISTS (
    SELECT 1
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'dbo'
      AND TABLE_NAME = '{tableName}'
      AND COLUMN_NAME = '{columnName}'
)
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM sys.default_constraints dc
        INNER JOIN sys.columns c
            ON dc.parent_object_id = c.object_id
           AND dc.parent_column_id = c.column_id
        WHERE dc.parent_object_id = OBJECT_ID(N'[dbo].[{tableName}]')
          AND c.name = N'{columnName}'
    )
    BEGIN
        ALTER TABLE [dbo].[{tableName}]
        ADD CONSTRAINT [{constraintName}] DEFAULT {defaultExpression} FOR [{columnName}];
    END
END", connection);

            cmd.ExecuteNonQuery();
        }

        public static void Run(IServiceProvider services, bool forMaster, string? optionalConnectionString = null)
        {
            try
            {
                var logger = services.GetRequiredService<ILogger<NotesTableBuilder>>();
                var config = services.GetRequiredService<IConfiguration>();

                string connectionString;
                if (!string.IsNullOrWhiteSpace(optionalConnectionString))
                {
                    connectionString = optionalConnectionString!;
                }
                else
                {
                    var tempConnectionString = config.GetConnectionString("DefaultConnection");
                    if (string.IsNullOrWhiteSpace(tempConnectionString))
                    {
                        throw new InvalidOperationException("DefaultConnection is not configured in appsettings.json.");
                    }

                    connectionString = tempConnectionString;
                }

                var builder = new NotesTableBuilder(connectionString, logger);

                if (forMaster)
                {
                    builder.BuildMasterDatabase();
                }
                else
                {
                    builder.BuildTenantDatabases();
                }
            }
            catch (Exception ex)
            {
                var fallbackLogger = services.GetService<ILogger<NotesTableBuilder>>();
                fallbackLogger?.LogError(ex, "Error running NotesTableBuilder.Run");
            }
        }
    }
}