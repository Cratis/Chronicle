// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_EventTypesStorage;

public abstract class when_registering_an_alias_of_a_stored_identifier : given.a_populated_migration_chain
{
    protected EventType _after;
    protected bool _refused;
    protected bool _aliasStoredSeparately;

    protected abstract string Alias { get; }

    protected virtual Task RegisterAlias(EventTypeId alias) =>
        _storage.Register(new(alias, 1), _chain.Generations.First().Schema, owner: EventTypeOwner.Server);

    async Task Because()
    {
        var alias = new EventTypeId(_chain.Id.Value + Alias);
        try
        {
            await RegisterAlias(alias);
        }
        catch (DbUpdateException)
        {
            _refused = true;
        }

        _after = await ReadRow();
        await using var context = CreateContext();
        _aliasStoredSeparately = await context.EventTypes.CountAsync() == 2;
    }

    [Fact] public void should_not_succeed_silently() => (_refused || _aliasStoredSeparately).ShouldBeTrue();
    [Fact] public void should_keep_the_owner_of_the_stored_row() => _after.Owner.ShouldEqual(_before.Owner);
    [Fact] public void should_keep_the_schemas_of_the_stored_row() => _after.Schemas.SequenceEqual(_before.Schemas).ShouldBeTrue();
}
