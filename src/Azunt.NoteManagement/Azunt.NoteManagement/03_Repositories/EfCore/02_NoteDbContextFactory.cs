using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Azunt.NoteManagement;

public class NoteDbContextFactory
{
    private readonly IConfiguration? _configuration;
    private readonly NoteManagementOptions _noteOptions = new();

    public NoteDbContextFactory() { }

    public NoteDbContextFactory(IConfiguration configuration)
    {
        _configuration = configuration;
        _noteOptions = NoteManagementOptions.FromConfiguration(configuration).Snapshot();
    }

    public NoteDbContextFactory(IConfiguration? configuration, NoteManagementOptions noteOptions)
    {
        _configuration = configuration;
        _noteOptions = noteOptions.Snapshot();
    }

    public NoteDbContext CreateDbContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<NoteDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new NoteDbContext(options, _noteOptions);
    }

    public NoteDbContext CreateDbContext(DbContextOptions<NoteDbContext> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new NoteDbContext(options, _noteOptions);
    }

    public NoteDbContext CreateDbContext()
    {
        if (_configuration == null)
        {
            throw new InvalidOperationException("Configuration is not provided.");
        }

        var defaultConnection = _configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(defaultConnection))
        {
            throw new InvalidOperationException("DefaultConnection is not configured properly.");
        }

        return CreateDbContext(defaultConnection);
    }
}