using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Azunt.NoteManagement;

public class NoteTableEnhancer
{
    private readonly NotesTableBuilder _builder;

    public NoteTableEnhancer(string connectionString, ILogger<NoteTableEnhancer> logger)
        : this(connectionString, logger, new NoteManagementOptions { FailOnSchemaError = true }) { }

    public NoteTableEnhancer(string connectionString, ILogger<NoteTableEnhancer> logger, NoteManagementOptions options)
    {
        var schemaOnly = options.Snapshot();
        schemaOnly.EnableSeeding = false;
        _builder = new NotesTableBuilder(connectionString, (ILogger)logger, schemaOnly);
    }

    public void EnhanceNotesTable() => _builder.BuildMasterDatabase();

    public static void Run(IServiceProvider services, bool forMaster, string? optionalConnectionString = null)
    {
        var logger = services.GetRequiredService<ILogger<NoteTableEnhancer>>();
        var config = services.GetRequiredService<IConfiguration>();
        var options = services.GetService<NoteManagementOptions>() ?? NoteManagementOptions.FromConfiguration(config);
        try
        {
            var connectionString = string.IsNullOrWhiteSpace(optionalConnectionString)
                ? config.GetConnectionString("DefaultConnection") : optionalConnectionString;
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("DefaultConnection is not configured in appsettings.json.");
            var enhancer = new NoteTableEnhancer(connectionString, logger, options);
            if (forMaster) enhancer.EnhanceNotesTable(); else enhancer._builder.BuildTenantDatabases();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while enhancing note table schema.");
            if (options.FailOnSchemaError) throw;
        }
    }
}
