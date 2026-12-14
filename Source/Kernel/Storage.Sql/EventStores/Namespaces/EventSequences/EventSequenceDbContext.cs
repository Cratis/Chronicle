// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Represents a DbContext for a specific event sequence table within a namespace.
/// </summary>
/// <remarks>
/// This DbContext is used to manage a single table per event sequence,
/// similar to how MongoDB uses a separate collection per event sequence.
/// Each instance manages a table named after the event sequence.
/// </remarks>
/// <param name="options">The options to be used by a <see cref="DbContext"/>.</param>
/// <param name="tableName">The name of the table (event sequence name).</param>
/// <param name="migrator">The <see cref="IEventSequenceMigrator"/> for managing table migrations.</param>
public class EventSequenceDbContext(DbContextOptions<EventSequenceDbContext> options, string tableName, IEventSequenceMigrator migrator) : BaseDbContext(options), ITableDbContext
{
    /// <inheritdoc/>
    public string TableName => tableName;

    /// <summary>
    /// Gets or sets the event entries DbSet.
    /// </summary>
    public DbSet<EventEntry> Events { get; set; } = null!;

    /// <summary>Gets or sets the shared named-tag rows for this namespace.</summary>
    public DbSet<NamedTagEntry> NamedTags { get; set; } = null!;

    /// <summary>
    /// Ensures the table exists in the database using migrations.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task EnsureTableExists()
    {
        await migrator.EnsureTableMigrated(tableName, this);
    }

    /// <summary>
    /// Captures the construction inputs for a background worker without retaining this context.
    /// </summary>
    /// <returns>A factory for an independent context.</returns>
    internal Func<EventSequenceDbContext> IndependentContextFactory()
    {
        var workerOptions = options;
        var workerTable = tableName;
        var workerMigrator = migrator;
        return () => new(workerOptions, workerTable, workerMigrator);
    }

    /// <inheritdoc/>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        // SQLite doesn't support unsigned 64-bit integers natively
        // Configure ulong properties to use signed INT64 in the database
        configurationBuilder
            .Properties<ulong>()
            .HaveConversion<long>();
    }

    /// <inheritdoc/>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);

        // CRITICAL: EF Core caches models by DbContext type + model cache key.
        // Since we use the same EventSequenceDbContext type for different tables,
        // we must include the table name in the cache key to prevent model reuse.
        optionsBuilder.ReplaceService<IModelCacheKeyFactory, DynamicTableModelCacheKeyFactory>();
    }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        NamespaceMarkerRow.Configure(modelBuilder);
        EventStores.Occurrences.OccurrenceModel.ConfigureReceipts(modelBuilder);
        EventStores.ScheduledAppends.ScheduledAppendModel.Configure(modelBuilder);
        if (Database.IsSqlServer())
        {
            ExactIdentifiers.RegisterByteLength(modelBuilder);
            SqlServerCorrelation.Register(modelBuilder);
        }

#pragma warning disable RCS1201 // Separate EF entity configurations cannot be combined into a fluent chain.
        modelBuilder.Entity<NamedTagEntry>(entity =>
        {
            entity.ToTable(EventSequenceMigrator.NamedTagsTable)
                .HasKey(tag => new { tag.EventSequenceId, tag.SequenceNumber, tag.Position });
            entity.HasIndex(tag => new { tag.EventSequenceId, tag.NameHash, tag.SequenceNumber });
            entity.HasIndex(tag => new { tag.EventSequenceId, tag.NameHash, tag.ValueHash, tag.SequenceNumber });
            if (Database.IsSqlServer())
            {
                entity.HasIndex(tag => new { tag.EventSequenceId, tag.SequenceNumber });
            }

            entity.Property(tag => tag.EventSequenceId).HasMaxLength(200).IsRequired();
            entity.Property(tag => tag.NameHash).HasMaxLength(32).IsRequired();
            entity.Property(tag => tag.ValueHash).HasMaxLength(32).IsRequired();
            entity.Property(tag => tag.Name).IsRequired();
            entity.Property(tag => tag.Value).IsRequired();
            entity.Property(tag => tag.CratisNamedTagsVersion).IsRequired();
        });

#pragma warning restore RCS1201
        modelBuilder.Entity<EventEntry>(entity =>
        {
            entity.ToTable(tableName);
            entity.HasKey(e => e.SequenceNumber);
            if (!Database.IsNpgsql())
            {
                entity.HasIndex(e => e.SequenceNumber);
            }
            if (!Database.IsNpgsql())
            {
                entity.HasIndex(e => e.EventSourceId);
            }

            entity.HasIndex(e => e.Type);
            entity.HasIndex(e => new { e.EventSourceId, e.Type, e.SequenceNumber }).HasDatabaseName(EventSequenceMigrator.ParentHistoryIndexName(tableName));

            if (Database.IsNpgsql() || Database.IsSqlite())
            {
                entity.HasIndex(e => e.CorrelationId).HasDatabaseName(EventSequenceMigrator.CorrelationIndexName(tableName));
            }

            entity.Property(e => e.PublicationIdentityHash).HasMaxLength(32);
            entity.HasIndex(e => e.PublicationIdentityHash).IsUnique()
                .HasFilter(Database.IsSqlServer() ? "[PublicationIdentityHash] IS NOT NULL" : "\"PublicationIdentityHash\" IS NOT NULL");
            entity.Property(e => e.SequenceNumber).IsRequired().ValueGeneratedNever();
            entity.Property(e => e.EventSourceId).IsRequired();
            entity.Property(e => e.EventSourceType).IsRequired();
            entity.Property(e => e.EventStreamId).IsRequired();
            entity.Property(e => e.EventStreamType).IsRequired();
            entity.Property(e => e.Type).IsRequired();
            entity.Property(e => e.Content).IsRequired();
            entity.Property(e => e.OriginalContent).Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            entity.Property(e => e.Revisions).Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            entity.Property(e => e.Occurred).IsRequired();
        });

        if (Database.IsSqlite())
        {
            SqliteOccurred.Map(modelBuilder);
        }
    }
}
