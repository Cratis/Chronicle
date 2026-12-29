// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.EventStores.Captures;
using Cratis.Chronicle.Storage.Sql.EventStores.Constraints;
using Cratis.Chronicle.Storage.Sql.EventStores.EventSources;
using Cratis.Chronicle.Storage.Sql.EventStores.EventStoreSubscriptions;
using Cratis.Chronicle.Storage.Sql.EventStores.EventTypes;
using Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Seeding;
using Cratis.Chronicle.Storage.Sql.EventStores.Observers;
using Cratis.Chronicle.Storage.Sql.EventStores.Projections;
using Cratis.Chronicle.Storage.Sql.EventStores.Reactors;
using Cratis.Chronicle.Storage.Sql.EventStores.ReadModels;
using Cratis.Chronicle.Storage.Sql.EventStores.Reducers;
using Cratis.Chronicle.Storage.Sql.EventStores.Webhooks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores;

/// <summary>
/// DbContext for the event store.
/// </summary>
/// <param name="options">The options to be used by a <see cref="DbContext"/>.</param>
public class EventStoreDbContext(DbContextOptions<EventStoreDbContext> options) : BaseDbContext(options)
{
    /// <summary>
    /// Gets or sets initialization receipts.
    /// </summary>
    public DbSet<Generations.GenerationInitializationReceiptRow> GenerationInitializationReceipts { get; set; }

    /// <summary>
    /// Gets or sets initialization blockers.
    /// </summary>
    public DbSet<Generations.GenerationInitializationBlockerRow> GenerationInitializationBlockers { get; set; }

    /// <summary>Gets or sets the durable generation floor.</summary>
    public DbSet<Generations.GenerationFloor> GenerationFloor { get; set; }

    /// <summary>
    /// Gets or sets the unique-constraint encoding key row.
    /// </summary>
    public DbSet<UniqueConstraintEncodingKeyRow> UniqueConstraintEncodingKey { get; set; }

    /// <summary>Gets or sets the generation floor audit trail.</summary>
    public DbSet<Generations.GenerationFloorHistoryEntry> GenerationFloorHistory { get; set; }

    /// <summary>
    /// Gets or sets the first-time initialization marker.
    /// </summary>
    public DbSet<EventStoreInitialization> EventStoreInitialization { get; set; }

    /// <summary>
    /// Gets or sets the event types DbSet.
    /// </summary>
    public DbSet<EventType> EventTypes { get; set; }

    /// <summary>
    /// Gets or sets the namespaces DbSet.
    /// </summary>
    public DbSet<Namespace> Namespaces { get; set; }

    /// <summary>
    /// Gets or sets the observers DbSet.
    /// </summary>
    public DbSet<ObserverDefinition> Observers { get; set; }

    /// <summary>
    /// Gets or sets the projections DbSet.
    /// </summary>
    public DbSet<Projection> Projections { get; set; }

    /// <summary>
    /// Gets or sets the inert projection definition history.
    /// </summary>
    public DbSet<ProjectionDefinitionHistoryRow> ProjectionDefinitionHistory { get; set; }

    /// <summary>
    /// Gets or sets the recorded registrant of each projection.
    /// </summary>
    public DbSet<ProjectionRegistrantRow> ProjectionRegistrants { get; set; }

    /// <summary>
    /// Gets or sets the reactors DbSet.
    /// </summary>
    public DbSet<ReactorDefinition> Reactors { get; set; }

    /// <summary>
    /// Gets or sets the reducers DbSet.
    /// </summary>
    public DbSet<ReducerDefinition> Reducers { get; set; }

    /// <summary>
    /// Gets or sets the read models DbSet.
    /// </summary>
    public DbSet<ReadModelDefinition> ReadModels { get; set; }

    /// <summary>
    /// Gets or sets the webhooks DbSet.
    /// </summary>
    public DbSet<WebhookDefinition> WebhookDefinitions { get; set; }

    /// <summary>
    /// Gets or sets the webhook signing keys DbSet.
    /// </summary>
    public DbSet<WebhookSigningKey> WebhookSigningKeys { get; set; }

    /// <summary>
    /// Gets or sets the event source definitions DbSet.
    /// </summary>
    public DbSet<EventSourceDefinition> EventSourceDefinitions { get; set; }

    /// <summary>
    /// Gets or sets the external services DbSet.
    /// </summary>
    public DbSet<ExternalServiceDefinition> ExternalServiceDefinitions { get; set; }

    /// <summary>
    /// Gets or sets the saved event sequence queries DbSet.
    /// </summary>
    public DbSet<SequenceQueries.SequenceQueryDefinition> SequenceQueries { get; set; }

    /// <summary>
    /// Gets or sets the folders saved event sequence queries are filed into.
    /// </summary>
    public DbSet<SequenceQueries.SequenceQueryFolder> SequenceQueryFolders { get; set; }

    /// <summary>
    /// Gets or sets the captures DbSet.
    /// </summary>
    public DbSet<Capture> Captures { get; set; }

    /// <summary>
    /// Gets or sets the capture observations DbSet.
    /// </summary>
    public DbSet<CaptureObservationEntry> CaptureObservations { get; set; }

    /// <summary>
    /// Gets or sets the registration intents DbSet.
    /// </summary>
    public DbSet<Registrations.RegistrationIntentEntry> RegistrationIntents { get; set; }

    /// <summary>
    /// Gets or sets the constraints DbSet.
    /// </summary>
    public DbSet<ConstraintDefinition> Constraints { get; set; }

    /// <summary>
    /// Gets or sets the constraint reindex obligations DbSet.
    /// </summary>
    public DbSet<ConstraintReindexObligationEntry> ConstraintReindexObligations { get; set; }

    /// <summary>
    /// Gets or sets the event store subscriptions DbSet.
    /// </summary>
    public DbSet<EventStoreSubscriptionDefinition> EventStoreSubscriptions { get; set; }

    /// <summary>
    /// Gets or sets the event seeds DbSet.
    /// </summary>
    public DbSet<EventSeedsEntity> EventSeeds { get; set; }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        NamespaceLifecycleRow.Configure(modelBuilder);

        // WebhookTarget and ObserverFilters are value objects serialized as JSON columns.
        // Ignore them so EF Core does not try to create shadow tables or require primary keys.
        modelBuilder.Ignore<WebhookTarget>()
            .Ignore<ObserverFilters>();

        // ExternalServiceEndpoint (and its nested configurations) are value objects serialized as JSON
        // via [Json] on ExternalServiceDefinition.Endpoint. Ignore them as entity types.
        modelBuilder.Ignore<ExternalServiceEndpoint>();
        modelBuilder.Ignore<HttpEndpointConfiguration>();
        modelBuilder.Ignore<DatabaseEndpointConfiguration>();
        modelBuilder.Ignore<ExternalServiceWrites>();
        modelBuilder.Ignore<ExternalServiceOperation>();

        // ObserverDefinition is stored in the ObserverDefinitions table. Override the default
        // convention (DbSet name "Observers") so it doesn't collide with the NamespaceDbContext's
        // Observers table when both contexts share the same PostgreSQL/MSSQL database.
        modelBuilder.Entity<ObserverDefinition>().ToTable(WellKnownTableNames.ObserverDefinitions);

        // ReadModelDefinition is stored in ReadModelDefinitions. The DbSet is named "ReadModels"
        // which would default to table "ReadModels" and collide with user projection sink tables
        // whose read model type is named "ReadModel" (pluralized to "ReadModels" by DefaultNamingPolicy).
        modelBuilder.Entity<ReadModelDefinition>().ToTable(WellKnownTableNames.ReadModelDefinitions);

        modelBuilder.Entity<WebhookSigningKey>()
            .ToTable(WellKnownTableNames.WebhookSigningKeys)
            .HasKey(row => row.KeyId);

        modelBuilder.Entity<ProjectionDefinitionHistoryRow>()
            .ToTable(WellKnownTableNames.ProjectionDefinitionHistory)
            .HasKey(row => new { row.ProjectionId, row.Digest });

        modelBuilder.Entity<ProjectionRegistrantRow>()
            .ToTable(WellKnownTableNames.ProjectionRegistrants)
            .HasKey(row => row.Id);

        modelBuilder.Entity<Registrations.RegistrationIntentEntry>().ToTable(WellKnownTableNames.RegistrationIntents).HasKey(row => row.Id);
        modelBuilder.Entity<Registrations.RegistrationIntentEntry>().Property(row => row.Id).HasMaxLength(64).ValueGeneratedNever();
        modelBuilder.Entity<ConstraintReindexObligationEntry>().ToTable(WellKnownTableNames.ConstraintReindexObligations).HasKey(row => row.Id);
        modelBuilder.Entity<ConstraintReindexObligationEntry>().Property(row => row.Id).HasMaxLength(36).ValueGeneratedNever();
        modelBuilder.Entity<EventStoreInitialization>().ToTable(WellKnownTableNames.EventStoreInitialization);
        modelBuilder.Entity<Generations.GenerationInitializationReceiptRow>().ToTable(WellKnownTableNames.GenerationInitializationReceipts).HasKey(row => new { row.Step, row.Subject });
        modelBuilder.Entity<Generations.GenerationInitializationBlockerRow>().ToTable(WellKnownTableNames.GenerationInitializationBlockers).HasKey(row => new { row.Kind, row.Subject });
        modelBuilder.Entity<Generations.GenerationInitializationReceiptRow>().Property(row => row.Subject).HasMaxLength(400);
        modelBuilder.Entity<Generations.GenerationInitializationBlockerRow>().Property(row => row.Subject).HasMaxLength(400);
        modelBuilder.Entity<Generations.GenerationFloor>().ToTable(WellKnownTableNames.GenerationFloor).HasKey(_ => _.Id);
        modelBuilder.Entity<Generations.GenerationFloor>().Property(_ => _.Id).ValueGeneratedNever();
        modelBuilder.Entity<UniqueConstraintEncodingKeyRow>().ToTable(WellKnownTableNames.UniqueConstraintEncodingKey).HasKey(_ => _.Id);
        modelBuilder.Entity<UniqueConstraintEncodingKeyRow>().Property(_ => _.Id).ValueGeneratedNever();
        modelBuilder.Entity<UniqueConstraintEncodingKeyRow>().Property(_ => _.KeyId).HasMaxLength(16).IsFixedLength().IsRequired();
        modelBuilder.Entity<UniqueConstraintEncodingKeyRow>().Property(_ => _.Material).HasMaxLength(32).IsFixedLength().IsRequired();
        modelBuilder.Entity<Generations.GenerationFloorHistoryEntry>().ToTable(WellKnownTableNames.GenerationFloorHistory).HasKey(_ => _.Revision);
        modelBuilder.Entity<Generations.GenerationFloorHistoryEntry>().Property(_ => _.Revision).ValueGeneratedNever();

        base.OnModelCreating(modelBuilder);
        if (Database.IsSqlServer())
        {
            ExactIdentifiers.RegisterByteLength(modelBuilder);
        }

        Occurrences.OccurrenceModel.Configure(modelBuilder);
        modelBuilder.Entity<Occurrences.LifecycleFanOutEntry>(entity =>
        {
            entity.ToTable(WellKnownTableNames.LifecycleFanOutIntents);
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).HasMaxLength(64);
        }).Entity<Occurrences.TriggerDefinitionEntry>(entity =>
        {
            entity.ToTable(WellKnownTableNames.TriggerDefinitions);
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).HasMaxLength(64);
        });

        // Match the column mappings to the provider-native JSON type the migrations create
        // (jsonb on Npgsql). PostgreSQL is the only provider that requires this because its
        // jsonb type rejects implicit casts from text; SQLite and MSSQL accept the string as-is.
        // Mirrors NamespaceDbContext for entity columns whose values are pre-serialized JSON
        // strings stored in a provider-native JSON column rather than via [Json] conversion.
        if (Database.IsNpgsql())
        {
            modelBuilder.Entity<EventSeedsEntity>().Property(e => e.ByEventTypeJson).HasColumnType("jsonb");
            modelBuilder.Entity<EventSeedsEntity>().Property(e => e.ByEventSourceJson).HasColumnType("jsonb");
        }
    }
}
