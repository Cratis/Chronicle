// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_EventTypesStorage;

public class when_registering_a_migration_extension : given.a_populated_migration_chain
{
    readonly EventTypeMigrationDefinition _extension = Bridge(3, 4, "'four'", "'three'");
    EventTypeDefinition _cold;
    bool _changed;

    protected virtual Task<bool> Register(EventTypeDefinition definition) => _storage.Register(definition);

    async Task Because()
    {
        _changed = await Register(_chain with { Generations = [new(4, new JsonSchema())], Migrations = [_extension] });
        _cold = await ReadCold();
    }

    [Fact] public void should_report_a_change() => _changed.ShouldBeTrue();
    [Fact] public void should_keep_all_four_generations() => _cold.Generations.Select(_ => _.Generation.Value).ShouldContainOnly(1u, 2u, 3u, 4u);
    [Fact] public void should_keep_all_three_bridges() => _cold.Migrations.Select(_ => _.FromGeneration.Value).ShouldContainOnly(1u, 2u, 3u);
    [Fact] public void should_store_the_extended_chain() => EventTypeMigrationsVersion.For(_cold.Migrations).ShouldEqual(EventTypeMigrationsVersion.For([.. _chain.Migrations, _extension]));
}
