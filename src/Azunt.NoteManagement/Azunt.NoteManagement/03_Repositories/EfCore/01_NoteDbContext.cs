using Azunt.NoteManagement.Models.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Azunt.NoteManagement;

public class NoteDbContext : DbContext
{
    internal string TableName { get; }

    public NoteDbContext(DbContextOptions<NoteDbContext> options)
        : this(options, new NoteManagementOptions()) { }

    public NoteDbContext(DbContextOptions<NoteDbContext> options, NoteManagementOptions noteOptions)
        : base(options)
    {
        TableName = noteOptions.ValidatedTableName();
        ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.ReplaceService<IModelCacheKeyFactory, NoteModelCacheKeyFactory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfiguration(new NoteConfiguration(TableName));

    public DbSet<Note> Notes { get; set; } = null!;
}

public sealed class NoteModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime) => context is NoteDbContext notes
        ? (context.GetType(), notes.TableName, designTime)
        : (context.GetType(), designTime);

    public object Create(DbContext context) => Create(context, false);
}
