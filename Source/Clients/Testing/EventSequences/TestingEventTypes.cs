// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Migrations;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Testing.Events;
using Cratis.Serialization;
using KernelEvents = KernelConcepts::Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Testing.EventSequences;

/// <summary>
/// Seeds discovered generations and migrations without running the system-sequence registrar.
/// </summary>
/// <remarks>
/// Each event type is seeded with the visibility the client registers it with, so the in-process kernel refuses a
/// public event type on the event log and a private one on the outbox exactly like a deployed kernel does.
/// </remarks>
internal static class TestingEventTypes
{
    /// <summary>
    /// Seeds every discovered generation and its immutable migration version.
    /// </summary>
    /// <param name="storage">The event type storage.</param>
    /// <param name="eventTypes">The discovered types.</param>
    /// <param name="schemas">The schema generator.</param>
    /// <param name="migrators">The client migrators.</param>
    /// <param name="metadata">The shared application metadata that remembers the definitions, or <see langword="null"/> to compute them.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// When a shared template is available, a store registers its own definition copies as it needs them.
    /// </remarks>
    internal static async Task Seed(IEventTypesStorage storage, IEventTypes eventTypes, IJsonSchemaGenerator schemas, IEventTypeMigrators migrators, TestingArtifactCatalog? metadata = null)
    {
        if (metadata is not null && storage is DiscoveredEventTypesStorage discovered)
        {
            var seed = metadata.GetSeed(() => new EventTypeSeed(CreateRegistrations(eventTypes, schemas)));
            var migrations = new Dictionary<KernelEvents::EventTypeId, KernelEvents::EventTypeMigrationDefinition[]>();
            foreach (var group in eventTypes.All.GroupBy(type => type.Id))
            {
                var definitions = CreateMigrations(group, eventTypes, migrators);
                if (definitions.Length > 0)
                {
                    migrations.Add(new(group.Key.Value), definitions);
                }
            }
            discovered.Seed(seed, migrations);
            return;
        }

        var registrations = CreateRegistrations(eventTypes, schemas, migrators).ToArray();
        await storage.Register(registrations);
        foreach (var definition in registrations.Select(item => item.Definition))
        {
            await storage.RecordMigrationsVersion(definition.Id, KernelEvents::EventTypeMigrationsVersion.For(definition.Migrations), definition.Migrations);
        }
    }

    /// <summary>
    /// Attaches store-local migrations and fills in any generations that have no CLR event type.
    /// </summary>
    /// <param name="definition">The schema-only definition.</param>
    /// <param name="migrations">The store-local migrations.</param>
    /// <returns>The complete definition.</returns>
    internal static KernelEvents::EventTypeDefinition WithMigrations(KernelEvents::EventTypeDefinition definition, KernelEvents::EventTypeMigrationDefinition[] migrations)
    {
        var generations = definition.Generations.ToList();
        foreach (var generation in migrations.SelectMany(migration => new[] { migration.FromGeneration, migration.ToGeneration }).Distinct()
            .Where(generation => generations.TrueForAll(existing => existing.Generation != generation)))
        {
            generations.Add(new(generation, new JsonSchema()));
        }

        return definition with { Generations = generations, Migrations = migrations };
    }

    static IEnumerable<KernelEvents::EventTypeToRegister> CreateRegistrations(IEventTypes eventTypes, IJsonSchemaGenerator schemas, IEventTypeMigrators? migrators = null)
    {
        var latestById = eventTypes.All.GroupBy(type => type.Id.Value).ToDictionary(group => group.Key, group => group.MaxBy(type => type.Generation.Value)!);
        return CreateDefinitions(eventTypes, schemas, migrators)
            .Select(Copy)
            .Select(definition => WithVisibility(eventTypes, definition, latestById[definition.Id.Value]));
    }

    static KernelEvents::EventTypeToRegister WithVisibility(IEventTypes eventTypes, KernelEvents::EventTypeDefinition definition, EventType latest) =>
        new(definition with { Tombstone = latest.Tombstone }, KernelEvents::EventTypeSource.Code, RegistrationVisibilityFor(eventTypes, latest));

    static KernelEvents::EventTypeVisibility RegistrationVisibilityFor(IEventTypes eventTypes, EventType type) =>
        eventTypes is EventTypes registry
            ? (KernelEvents::EventTypeVisibility)(int)registry.GetDescriptorFor(eventTypes.GetClrTypeFor(type.Id, type.Generation)).RegistrationVisibility
            : KernelEvents::EventTypeVisibility.Unspecified;

    static List<KernelEvents::EventTypeDefinition> CreateDefinitions(IEventTypes eventTypes, IJsonSchemaGenerator schemas, IEventTypeMigrators? migrators)
    {
        var definitions = new List<KernelEvents::EventTypeDefinition>();
        foreach (var group in eventTypes.All.GroupBy(type => type.Id))
        {
            var generations = group.Select(type => new KernelEvents::EventTypeGenerationDefinition(
                new KernelEvents::EventTypeGeneration(type.Generation.Value),
                schemas.Generate(eventTypes.GetClrTypeFor(type.Id, type.Generation), eventTypes))).ToArray();
            var definition = new KernelEvents::EventTypeDefinition(new(group.Key.Value), KernelEvents::EventTypeOwner.Client, false, generations, []);
            definitions.Add(migrators is null ? definition : WithMigrations(definition, CreateMigrations(group, eventTypes, migrators)));
        }

        return definitions;
    }

    static KernelEvents::EventTypeDefinition Copy(KernelEvents::EventTypeDefinition definition) => definition with
    {
        Generations = definition.Generations
            .Select(generation => generation with { Schema = new JsonSchema(generation.Schema.Node.DeepClone().AsObject()) })
            .ToArray(),
        Migrations = definition.Migrations.Select(migration => migration with
        {
            Operations = migration.Operations.ToArray(),
            UpcastJmesPath = migration.UpcastJmesPath.DeepClone().AsObject(),
            DowncastJmesPath = migration.DowncastJmesPath.DeepClone().AsObject()
        }).ToArray()
    };

    static KernelEvents::EventTypeMigrationDefinition[] CreateMigrations(IEnumerable<EventType> types, IEventTypes eventTypes, IEventTypeMigrators migrators) =>
        types.SelectMany(type => migrators.GetMigratorsFor(eventTypes.GetClrTypeFor(type.Id, type.Generation)))
            .Select(CreateMigration).ToArray();

    static KernelEvents::EventTypeMigrationDefinition CreateMigration(IEventTypeMigration migration)
    {
        var upcast = new EventMigrationBuilder(new CamelCaseNamingPolicy());
        migration.Upcast(upcast);
        var downcast = new EventMigrationBuilder(new CamelCaseNamingPolicy());
        migration.Downcast(downcast);
        return new(new(migration.From.Value), new(migration.To.Value), [], upcast.ToJson(), downcast.ToJson());
    }
}
