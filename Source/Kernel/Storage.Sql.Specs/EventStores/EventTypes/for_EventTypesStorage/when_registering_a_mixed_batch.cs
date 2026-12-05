// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_EventTypesStorage;

public class when_registering_a_mixed_batch : given.a_populated_migration_chain
{
    const string UnchangedTypeId = "unchanged-batch-type";

    readonly RegistrationReads _reads = new();
    readonly EventTypeId _newType = UnchangedTypeId + " ";
    readonly EventTypeId _unchangedType = UnchangedTypeId;
    readonly EventTypeId _annotatedType = "annotated-batch-type";
    IEnumerable<EventTypeId> _changed;
    EventTypeSchema _newSchema;
    EventTypeSchema _annotatedSchema;
    EventTypeSchema _evolvedSchema;
    EventTypeDefinition _evolvedDefinition;

    async Task Establish()
    {
        await _storage.Register(new(_unchangedType, 1), Schema("stable"));
        await _storage.Register(new(_annotatedType, 1), Schema("original"), visibility: EventTypeVisibility.Private);
    }

    async Task Because()
    {
        var options = new DbContextOptionsBuilder<EventStoreDbContext>(_options).AddInterceptors(_reads).Options;
        var database = Substitute.For<IDatabase>();
        database.EventStore(Arg.Any<EventStoreName>()).Returns(_ => Task.FromResult(new DbContextScope<EventStoreDbContext>(new(options), () => { })));
        var batchStorage = new EventTypesStorage(EventStoreName.NotSet, database);
        _changed = await batchStorage.Register([
            Registration(_newType, "new") with { Visibility = EventTypeVisibility.Private, Origin = "other-store" },
            Registration(_unchangedType, "stable"),
            Registration(_annotatedType, "different annotation"),
            Registration(_chain.Id, "fourth generation", 4),
            Registration(_chain.Id, "fifth generation", 5)
        ]);

        _newSchema = await _storage.GetFor(_newType);
        _annotatedSchema = await _storage.GetFor(_annotatedType);
        _evolvedSchema = await _storage.GetFor(_chain.Id, 5);
        _evolvedDefinition = await ReadCold();
    }

    [Fact] void should_read_the_batch_once() => _reads.Count.ShouldEqual(1);
    [Fact] void should_report_only_changed_ids_once() => _changed.OrderBy(_ => _.Value).SequenceEqual([_chain.Id, _newType]).ShouldBeTrue();
    [Fact] void should_store_the_new_schema_under_the_distinct_identifier() => _newSchema.Schema.Node["title"]!.GetValue<string>().ShouldEqual("new");
    [Fact] void should_store_the_supplied_visibility() => _newSchema.Visibility.ShouldEqual(EventTypeVisibility.Private);
    [Fact] void should_store_the_supplied_origin() => _newSchema.Origin.ShouldEqual("other-store");
    [Fact] void should_keep_the_stored_annotation() => _annotatedSchema.Schema.Node["title"]!.GetValue<string>().ShouldEqual("original");
    [Fact] void should_keep_the_stored_visibility_when_no_visibility_is_supplied() => _annotatedSchema.Visibility.ShouldEqual(EventTypeVisibility.Private);
    [Fact] void should_keep_the_stored_visibility_when_a_generation_is_added() => _evolvedSchema.Visibility.ShouldEqual(EventTypeVisibility.Public);
    [Fact] void should_keep_all_generations() => _evolvedDefinition.Generations.Select(_ => _.Generation.Value).Order().SequenceEqual([1u, 2u, 3u, 4u, 5u]).ShouldBeTrue();
    [Fact] void should_keep_all_bridges() => ShouldRetainBridges(_evolvedDefinition);

    static EventTypeToRegister Registration(EventTypeId id, string title, uint generation = 1) =>
        new(new(id, EventTypeOwner.Client, false, [new(generation, Schema(title))], []), EventTypeSource.Code);

    static JsonSchema Schema(string title) => JsonSchema.FromJson($$"""{"type":"object","title":"{{title}}"}""");

    sealed class RegistrationReads : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
            {
                Count++;
            }

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
