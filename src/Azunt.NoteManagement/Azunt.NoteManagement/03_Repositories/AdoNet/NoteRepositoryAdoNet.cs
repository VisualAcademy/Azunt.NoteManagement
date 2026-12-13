using Azunt.Models.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using System.Data;

namespace Azunt.NoteManagement;

public class NoteRepositoryAdoNet : INoteRepository
{
    private readonly string _connectionString;
    private readonly string _table;
    private readonly ILogger<NoteRepositoryAdoNet> _logger;

    public NoteRepositoryAdoNet(string connectionString, ILoggerFactory loggerFactory)
        : this(connectionString, loggerFactory, new NoteManagementOptions()) { }

    public NoteRepositoryAdoNet(string connectionString, ILoggerFactory loggerFactory, NoteManagementOptions options)
    {
        _table = options.QualifiedTableName;
        _connectionString = connectionString;
        _logger = loggerFactory.CreateLogger<NoteRepositoryAdoNet>();
    }

    private SqlConnection GetConnection() => new(_connectionString);

    public async Task<Note> AddAsync(Note model)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"
            INSERT INTO {_table} (Active, Created, CreatedBy, Name, Category, FileName, FileSize, DownCount, ParentId, ParentKey, Title, Content, IsDeleted, DisplayOrder)
            OUTPUT INSERTED.Id, INSERTED.DisplayOrder
            SELECT @Active, @Created, @CreatedBy, @Name, @Category, @FileName, @FileSize, @DownCount, @ParentId, @ParentKey, @Title, @Content, 0, ISNULL(MAX(DisplayOrder), 0) + 1
            FROM {_table} WHERE IsDeleted = 0";
        model.Created = DateTimeOffset.UtcNow;
        model.IsDeleted = false;
        model.Active ??= true;
        AddModelParameters(cmd, model);

        await conn.OpenAsync();
        using var inserted = await cmd.ExecuteReaderAsync();
        if (!await inserted.ReadAsync())
        {
            throw new InvalidOperationException("Failed to insert Note. No ID was returned.");
        }
        model.Id = inserted.GetInt64(0);
        model.DisplayOrder = inserted.GetInt32(1);
        return model;
    }

    public async Task<IEnumerable<Note>> GetAllAsync()
    {
        var result = new List<Note>();
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT Id, Active, Created, CreatedBy, Name, Category, IsDeleted, DisplayOrder, FileName, FileSize, DownCount, ParentId, ParentKey, Title, Content FROM {_table} WHERE IsDeleted = 0 ORDER BY DisplayOrder";

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(ReadNote(reader));
        }

        return result;
    }

    public async Task<Note> GetByIdAsync(long id)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT Id, Active, Created, CreatedBy, Name, Category, IsDeleted, DisplayOrder, FileName, FileSize, DownCount, ParentId, ParentKey, Title, Content FROM {_table} WHERE Id = @Id AND IsDeleted = 0";
        cmd.Parameters.AddWithValue("@Id", id);

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return ReadNote(reader);
        }

        return new Note();
    }

    public async Task<bool> UpdateAsync(Note model)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"
            UPDATE {_table} SET
                Active = @Active,
                Created = @Created,
                CreatedBy = @CreatedBy,
                Name = @Name,
                Category = @Category,
                DisplayOrder = @DisplayOrder,
                FileName = @FileName,
                FileSize = @FileSize,
                DownCount = @DownCount,
                ParentId = @ParentId,
                ParentKey = @ParentKey,
                Title = @Title,
                Content = @Content
            WHERE Id = @Id AND IsDeleted = 0";
        model.Active ??= true;
        AddModelParameters(cmd, model);

        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(long id)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"UPDATE {_table} SET IsDeleted = 1 WHERE Id = @Id AND IsDeleted = 0";
        cmd.Parameters.AddWithValue("@Id", id);

        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<ArticleSet<Note, int>> GetAllAsync<TParentIdentifier>(
        int pageIndex,
        int pageSize,
        string searchField,
        string searchQuery,
        string sortOrder,
        TParentIdentifier parentIdentifier,
        string category = "")
    {
        var items = new List<Note>();
        int totalCount = 0;

        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();

        var whereClauses = new List<string> { "IsDeleted = 0" };
        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            whereClauses.Add("Name LIKE @SearchQuery");
            cmd.Parameters.AddWithValue("@SearchQuery", "%" + searchQuery + "%");
        }
        if (!string.IsNullOrWhiteSpace(category))
        {
            whereClauses.Add("Category = @Category");
            cmd.Parameters.AddWithValue("@Category", category);
        }

        string where = string.Join(" AND ", whereClauses);
        string orderBy = sortOrder switch
        {
            "Name" => "ORDER BY Name",
            "NameDesc" => "ORDER BY Name DESC",
            "DisplayOrder" => "ORDER BY DisplayOrder",
            _ => "ORDER BY DisplayOrder"
        };

        cmd.CommandText = $@"
            SELECT COUNT(*) FROM {_table} WHERE {where};
            SELECT Id, Active, Created, CreatedBy, Name, Category, IsDeleted, DisplayOrder, FileName, FileSize, DownCount, ParentId, ParentKey, Title, Content
            FROM {_table}
            WHERE {where}
            {orderBy}
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

        cmd.Parameters.AddWithValue("@Offset", pageIndex * pageSize);
        cmd.Parameters.AddWithValue("@PageSize", pageSize);

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            totalCount = reader.GetInt32(0);
        }

        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            items.Add(ReadNote(reader));
        }

        return new ArticleSet<Note, int>(items, totalCount);
    }

    public async Task<bool> MoveUpAsync(long id)
    {
        using var conn = GetConnection();
        await conn.OpenAsync();

        using var cmd1 = conn.CreateCommand();
        cmd1.CommandText = $"SELECT Id, DisplayOrder FROM {_table} WHERE Id = @Id AND IsDeleted = 0";
        cmd1.Parameters.AddWithValue("@Id", id);

        using var reader1 = await cmd1.ExecuteReaderAsync();
        if (!await reader1.ReadAsync()) return false;

        long currentId = reader1.GetInt64(0);
        int currentOrder = reader1.GetInt32(1);
        await reader1.CloseAsync();

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = $@"
        SELECT TOP 1 Id, DisplayOrder 
        FROM {_table} 
        WHERE DisplayOrder < @CurrentOrder AND IsDeleted = 0 
        ORDER BY DisplayOrder DESC";
        cmd2.Parameters.AddWithValue("@CurrentOrder", currentOrder);

        using var reader2 = await cmd2.ExecuteReaderAsync();
        if (!await reader2.ReadAsync()) return false;

        long upperId = reader2.GetInt64(0);
        int upperOrder = reader2.GetInt32(1);
        await reader2.CloseAsync();

        using var tx = conn.BeginTransaction();
        try
        {
            using var cmdUpdate1 = conn.CreateCommand();
            cmdUpdate1.Transaction = tx;
            cmdUpdate1.CommandText = $"UPDATE {_table} SET DisplayOrder = @NewOrder WHERE Id = @Id";
            cmdUpdate1.Parameters.AddWithValue("@NewOrder", upperOrder);
            cmdUpdate1.Parameters.AddWithValue("@Id", currentId);
            await cmdUpdate1.ExecuteNonQueryAsync();

            using var cmdUpdate2 = conn.CreateCommand();
            cmdUpdate2.Transaction = tx;
            cmdUpdate2.CommandText = $"UPDATE {_table} SET DisplayOrder = @NewOrder WHERE Id = @Id";
            cmdUpdate2.Parameters.AddWithValue("@NewOrder", currentOrder);
            cmdUpdate2.Parameters.AddWithValue("@Id", upperId);
            await cmdUpdate2.ExecuteNonQueryAsync();

            await tx.CommitAsync();
            return true;
        }
        catch
        {
            await tx.RollbackAsync();
            return false;
        }
    }

    public async Task<bool> MoveDownAsync(long id)
    {
        using var conn = GetConnection();
        await conn.OpenAsync();

        using var cmd1 = conn.CreateCommand();
        cmd1.CommandText = $"SELECT Id, DisplayOrder FROM {_table} WHERE Id = @Id AND IsDeleted = 0";
        cmd1.Parameters.AddWithValue("@Id", id);

        using var reader1 = await cmd1.ExecuteReaderAsync();
        if (!await reader1.ReadAsync()) return false;

        long currentId = reader1.GetInt64(0);
        int currentOrder = reader1.GetInt32(1);
        await reader1.CloseAsync();

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = $@"
        SELECT TOP 1 Id, DisplayOrder 
        FROM {_table} 
        WHERE DisplayOrder > @CurrentOrder AND IsDeleted = 0 
        ORDER BY DisplayOrder ASC";
        cmd2.Parameters.AddWithValue("@CurrentOrder", currentOrder);

        using var reader2 = await cmd2.ExecuteReaderAsync();
        if (!await reader2.ReadAsync()) return false;

        long lowerId = reader2.GetInt64(0);
        int lowerOrder = reader2.GetInt32(1);
        await reader2.CloseAsync();

        using var tx = conn.BeginTransaction();
        try
        {
            using var cmdUpdate1 = conn.CreateCommand();
            cmdUpdate1.Transaction = tx;
            cmdUpdate1.CommandText = $"UPDATE {_table} SET DisplayOrder = @NewOrder WHERE Id = @Id";
            cmdUpdate1.Parameters.AddWithValue("@NewOrder", lowerOrder);
            cmdUpdate1.Parameters.AddWithValue("@Id", currentId);
            await cmdUpdate1.ExecuteNonQueryAsync();

            using var cmdUpdate2 = conn.CreateCommand();
            cmdUpdate2.Transaction = tx;
            cmdUpdate2.CommandText = $"UPDATE {_table} SET DisplayOrder = @NewOrder WHERE Id = @Id";
            cmdUpdate2.Parameters.AddWithValue("@NewOrder", currentOrder);
            cmdUpdate2.Parameters.AddWithValue("@Id", lowerId);
            await cmdUpdate2.ExecuteNonQueryAsync();

            await tx.CommitAsync();
            return true;
        }
        catch
        {
            await tx.RollbackAsync();
            return false;
        }
    }

    private static void AddModelParameters(SqlCommand cmd, Note model)
    {
        cmd.Parameters.AddWithValue("@Id", (object?)model.Id ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Active", (object?)model.Active ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Created", (object?)model.Created ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedBy", (object?)model.CreatedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Name", (object?)model.Name ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Category", (object?)model.Category ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@DisplayOrder", (object?)model.DisplayOrder ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FileName", (object?)model.FileName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FileSize", (object?)model.FileSize ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@DownCount", (object?)model.DownCount ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ParentId", (object?)model.ParentId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ParentKey", (object?)model.ParentKey ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Title", (object?)model.Title ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Content", (object?)model.Content ?? DBNull.Value);
    }

    private static Note ReadNote(SqlDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        Active = reader.IsDBNull(1) ? null : reader.GetBoolean(1),
        Created = reader.GetDateTimeOffset(2),
        CreatedBy = reader.IsDBNull(3) ? null : reader.GetString(3),
        Name = reader.IsDBNull(4) ? null : reader.GetString(4),
        Category = reader.IsDBNull(5) ? null : reader.GetString(5),
        IsDeleted = reader.GetBoolean(6),
        DisplayOrder = reader.GetInt32(7),
        FileName = reader.IsDBNull(8) ? null : reader.GetString(8),
        FileSize = reader.IsDBNull(9) ? null : reader.GetInt32(9),
        DownCount = reader.IsDBNull(10) ? null : reader.GetInt32(10),
        ParentId = reader.IsDBNull(11) ? null : reader.GetInt64(11),
        ParentKey = reader.IsDBNull(12) ? null : reader.GetString(12),
        Title = reader.IsDBNull(13) ? null : reader.GetString(13),
        Content = reader.IsDBNull(14) ? null : reader.GetString(14),
    };
}
