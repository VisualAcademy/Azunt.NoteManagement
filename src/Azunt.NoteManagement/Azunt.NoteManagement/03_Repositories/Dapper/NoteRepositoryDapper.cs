using Azunt.Models.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Azunt.NoteManagement;

public class NoteRepositoryDapper : INoteRepository
{
    private readonly string _connectionString;
    private readonly string _table;
    private readonly ILogger<NoteRepositoryDapper> _logger;

    public NoteRepositoryDapper(string connectionString, ILoggerFactory loggerFactory)
        : this(connectionString, loggerFactory, new NoteManagementOptions()) { }

    public NoteRepositoryDapper(string connectionString, ILoggerFactory loggerFactory, NoteManagementOptions options)
    {
        _table = options.QualifiedTableName;
        _connectionString = connectionString;
        _logger = loggerFactory.CreateLogger<NoteRepositoryDapper>();
    }

    private SqlConnection GetConnection() => new(_connectionString);

    public async Task<Note> AddAsync(Note model)
    {
        string sql = $@"
            INSERT INTO {_table} (Active, Created, CreatedBy, Name, Category, FileName, FileSize, DownCount, ParentId, ParentKey, Title, Content, IsDeleted, DisplayOrder)
            OUTPUT INSERTED.Id, INSERTED.DisplayOrder
            SELECT @Active, @Created, @CreatedBy, @Name, @Category, @FileName, @FileSize, @DownCount, @ParentId, @ParentKey, @Title, @Content, 0, ISNULL(MAX(DisplayOrder), 0) + 1
            FROM {_table} WHERE IsDeleted = 0";

        model.Created = DateTimeOffset.UtcNow;
        model.Active ??= true;
        model.IsDeleted = false;

        using var conn = GetConnection();
        var inserted = await conn.QuerySingleAsync<(long Id, int DisplayOrder)>(sql, model);
        model.Id = inserted.Id;
        model.DisplayOrder = inserted.DisplayOrder;
        return model;
    }

    public async Task<IEnumerable<Note>> GetAllAsync()
    {
        string sql = $@"
            SELECT Id, Active, Created, CreatedBy, Name, Category, IsDeleted, DisplayOrder, FileName, FileSize, DownCount, ParentId, ParentKey, Title, Content
            FROM {_table}
            WHERE IsDeleted = 0
            ORDER BY DisplayOrder";

        using var conn = GetConnection();
        return await conn.QueryAsync<Note>(sql);
    }

    public async Task<Note> GetByIdAsync(long id)
    {
        string sql = $@"
            SELECT Id, Active, Created, CreatedBy, Name, Category, IsDeleted, DisplayOrder, FileName, FileSize, DownCount, ParentId, ParentKey, Title, Content
            FROM {_table}
            WHERE Id = @Id AND IsDeleted = 0";

        using var conn = GetConnection();
        return await conn.QuerySingleOrDefaultAsync<Note>(sql, new { Id = id }) ?? new Note();
    }

    public async Task<bool> UpdateAsync(Note model)
    {
        string sql = $@"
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

        using var conn = GetConnection();
        model.Active ??= true;
        var affected = await conn.ExecuteAsync(sql, model);
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(long id)
    {
        string sql = $@"
            UPDATE {_table} SET IsDeleted = 1
            WHERE Id = @Id AND IsDeleted = 0";

        using var conn = GetConnection();
        var affected = await conn.ExecuteAsync(sql, new { Id = id });
        return affected > 0;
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

        var whereClauses = new List<string> { "IsDeleted = 0" };
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            whereClauses.Add("Name LIKE @SearchQuery");
            parameters.Add("@SearchQuery", "%" + searchQuery + "%");
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            whereClauses.Add("Category = @Category");
            parameters.Add("@Category", category);
        }

        string where = string.Join(" AND ", whereClauses);
        string orderBy = sortOrder switch
        {
            "Name" => "ORDER BY Name",
            "NameDesc" => "ORDER BY Name DESC",
            "DisplayOrder" => "ORDER BY DisplayOrder",
            _ => "ORDER BY DisplayOrder"
        };

        string countCommand = $"SELECT COUNT(*) FROM {_table} WHERE {where}";

        string dataSql = $@"
            SELECT Id, Active, Created, CreatedBy, Name, Category, IsDeleted, DisplayOrder, FileName, FileSize, DownCount, ParentId, ParentKey, Title, Content
            FROM {_table}
            WHERE {where}
            {orderBy}
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

        parameters.Add("@Offset", pageIndex * pageSize);
        parameters.Add("@PageSize", pageSize);

        totalCount = await conn.ExecuteScalarAsync<int>(countCommand, parameters);
        var result = await conn.QueryAsync<Note>(dataSql, parameters);

        items = result.ToList();

        return new ArticleSet<Note, int>(items, totalCount);
    }

    public async Task<bool> MoveUpAsync(long id)
    {
        string getCurrent = $"SELECT Id, DisplayOrder FROM {_table} WHERE Id = @Id AND IsDeleted = 0";
        string getUpper = $@"
            SELECT TOP 1 Id, DisplayOrder
            FROM {_table}
            WHERE DisplayOrder < @DisplayOrder AND IsDeleted = 0
            ORDER BY DisplayOrder DESC";
        string update = $"UPDATE {_table} SET DisplayOrder = @DisplayOrder WHERE Id = @Id";

        using var conn = GetConnection();
        await conn.OpenAsync();

        var current = await conn.QuerySingleOrDefaultAsync<(long Id, int DisplayOrder)>(getCurrent, new { Id = id });
        if (current.Id == 0) return false;

        var upper = await conn.QuerySingleOrDefaultAsync<(long Id, int DisplayOrder)>(getUpper, new { DisplayOrder = current.DisplayOrder });
        if (upper.Id == 0) return false;

        using var tx = conn.BeginTransaction();
        try
        {
            await conn.ExecuteAsync(update, new { DisplayOrder = upper.DisplayOrder, Id = current.Id }, tx);
            await conn.ExecuteAsync(update, new { DisplayOrder = current.DisplayOrder, Id = upper.Id }, tx);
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
        string getCurrent = $"SELECT Id, DisplayOrder FROM {_table} WHERE Id = @Id AND IsDeleted = 0";
        string getLower = $@"
            SELECT TOP 1 Id, DisplayOrder
            FROM {_table}
            WHERE DisplayOrder > @DisplayOrder AND IsDeleted = 0
            ORDER BY DisplayOrder ASC";
        string update = $"UPDATE {_table} SET DisplayOrder = @DisplayOrder WHERE Id = @Id";

        using var conn = GetConnection();
        await conn.OpenAsync();

        var current = await conn.QuerySingleOrDefaultAsync<(long Id, int DisplayOrder)>(getCurrent, new { Id = id });
        if (current.Id == 0) return false;

        var lower = await conn.QuerySingleOrDefaultAsync<(long Id, int DisplayOrder)>(getLower, new { DisplayOrder = current.DisplayOrder });
        if (lower.Id == 0) return false;

        using var tx = conn.BeginTransaction();
        try
        {
            await conn.ExecuteAsync(update, new { DisplayOrder = lower.DisplayOrder, Id = current.Id }, tx);
            await conn.ExecuteAsync(update, new { DisplayOrder = current.DisplayOrder, Id = lower.Id }, tx);
            await tx.CommitAsync();
            return true;
        }
        catch
        {
            await tx.RollbackAsync();
            return false;
        }
    }
}