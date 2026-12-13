using Azunt.NoteManagement;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

var modelOptions = new DbContextOptionsBuilder<NoteDbContext>()
    .UseSqlServer("Server=localhost;Database=Unused;Integrated Security=true;TrustServerCertificate=true").Options;
using var first = new NoteDbContext(modelOptions);
using var second = new NoteDbContext(modelOptions, new NoteManagementOptions { TableName = "BlazorNotes" });
using var third = new NoteDbContext(modelOptions);
Check(first.Model.FindEntityType(typeof(Note))!.GetTableName() == "Notes", "Default mapping failed");
Check(second.Model.FindEntityType(typeof(Note))!.GetTableName() == "BlazorNotes", "Custom mapping failed");
Check(third.Model.FindEntityType(typeof(Note))!.GetTableName() == "Notes", "Model cache isolation failed");
Check(second.Model.FindEntityType(typeof(Note))!.GetSchema() == "dbo", "Schema mismatch");
try
{
    using var invalid = new NoteDbContext(modelOptions, new NoteManagementOptions { TableName = "Notes]; DROP TABLE Notes;--" });
    throw new Exception("Invalid identifier accepted");
}
catch (ArgumentException) { }
Console.WriteLine("PASS: EF mapping, model cache and identifier validation.");

var cs = Environment.GetEnvironmentVariable("AZUNT_NOTE_TEST_CONNECTION");
if (string.IsNullOrWhiteSpace(cs))
{
    Console.WriteLine("SKIP: SQL tests (AZUNT_NOTE_TEST_CONNECTION not set).");
    return;
}

var name = "AzuntNoteTest_" + Guid.NewGuid().ToString("N");
var legacy = name + "_Legacy";
var options = new NoteManagementOptions { TableName = name, FailOnSchemaError = true };
var logger = NullLogger<NotesTableBuilder>.Instance;
var factoryLogger = NullLoggerFactory.Instance;
async Task Execute(string sql)
{
    using var connection = new SqlConnection(cs);
    await connection.OpenAsync();
    using var command = new SqlCommand(sql, connection);
    await command.ExecuteNonQueryAsync();
}
async Task<int> Scalar(string sql)
{
    using var connection = new SqlConnection(cs);
    await connection.OpenAsync();
    using var command = new SqlCommand(sql, connection);
    return Convert.ToInt32(await command.ExecuteScalarAsync());
}
try
{
    var builder = new NotesTableBuilder(cs, logger, options);
    builder.BuildMasterDatabase();
    builder.BuildMasterDatabase();
    Check(await Scalar($"SELECT COUNT(*) FROM dbo.[{name}]") == 0, "Unexpected default seed");
    var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["ConnectionStrings:DefaultConnection"] = cs,
        ["Azunt:NoteManagement:TableName"] = name
    }).Build();
    var repositories = new INoteRepository[]
    {
        new NoteRepository(new NoteDbContextFactory(config), factoryLogger),
        new NoteRepositoryDapper(cs, factoryLogger, options),
        new NoteRepositoryAdoNet(cs, factoryLogger, options)
    };
    foreach (var repository in repositories)
    {
        var note = await repository.AddAsync(new Note { Name = "Smoke", Title = "Title", Content = "Content", Category = "Smoke", FileName = "test.txt", ParentId = 42 });
        Check(note.Id > 0, "Insert failed");
        foreach (var reader in repositories)
        {
            var loaded = await reader.GetByIdAsync(note.Id);
            Check(loaded.Title == "Title" && loaded.Content == "Content" && loaded.ParentId == 42 && loaded.FileName == "test.txt", "Cross-repository mapping failed");
        }
        note.Content = "Updated";
        Check(await repository.UpdateAsync(note), "Update failed");
        Check((await repository.GetByIdAsync(note.Id)).Content == "Updated", "Content update failed");
        Check(await repository.DeleteAsync(note.Id), "Delete failed");
        Check((await repository.GetByIdAsync(note.Id)).Id == 0, "Soft delete failed");
    }
    await Execute($"CREATE TABLE dbo.[{legacy}] (Id INT IDENTITY PRIMARY KEY, Title NVARCHAR(150) NOT NULL)");
    try
    {
        new NotesTableBuilder(cs, logger, new NoteManagementOptions { TableName = legacy, FailOnSchemaError = true }).BuildMasterDatabase();
        throw new Exception("Legacy table was not rejected");
    }
    catch (InvalidOperationException ex) when (ex.Message.Contains("Incompatible note table")) { }
    Check(await Scalar($"SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.[{legacy}]')") == 2, "Legacy table was modified");
    await Execute($"DELETE FROM dbo.[{name}]");
    options.EnableSeeding = true;
    var seeder = new NotesTableBuilder(cs, logger, options);
    seeder.BuildMasterDatabase();
    seeder.BuildMasterDatabase();
    Check(await Scalar($"SELECT COUNT(*) FROM dbo.[{name}]") == 2, "Seeding was not idempotent");
    Console.WriteLine("PASS: SQL initialization, CRUD, collision protection and optional seeding.");
}
finally
{
    await Execute($"DROP TABLE IF EXISTS dbo.[{legacy}]; DROP TABLE IF EXISTS dbo.[{name}];");
}
