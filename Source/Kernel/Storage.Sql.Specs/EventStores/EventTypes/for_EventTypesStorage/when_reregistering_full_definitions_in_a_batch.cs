// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_EventTypesStorage;

public class when_reregistering_full_definitions_in_a_batch : given.a_populated_migration_chain
{
    (EventTypeDefinition Definition, EventTypeVisibility Stored, EventTypeVisibility Requested, EventTypeVisibility Expected)[] _cases;
    IEnumerable<EventTypeId> _changed;
    Dictionary<EventTypeId, EventTypeSchema> _stored;

    async Task Establish()
    {
        _cases =
        [
            (_chain, EventTypeVisibility.Public, EventTypeVisibility.Private, EventTypeVisibility.Private),
            (_chain with { Id = "private-to-public" }, EventTypeVisibility.Private, EventTypeVisibility.Public, EventTypeVisibility.Public),
            (_chain with { Id = "kept-private" }, EventTypeVisibility.Private, EventTypeVisibility.Unspecified, EventTypeVisibility.Private)
        ];
        await _storage.Register(_cases.Select(_ => new EventTypeToRegister(_.Definition, EventTypeSource.Code, _.Stored, "previous-store")));
    }

    async Task Because()
    {
        _changed = await _storage.Register(_cases.Select(_ => new EventTypeToRegister(
            _.Definition with { Owner = EventTypeOwner.Server, Tombstone = true },
            EventTypeSource.User,
            _.Requested,
            "current-store")));
        _stored = (await _storage.GetFor(_cases.Select(_ => _.Definition.Id))).ToDictionary(_ => _.Type.Id);
    }

    [Fact]
    public void should_report_and_persist_the_metadata_changes()
    {
        _changed.ShouldContainOnly(_cases.Select(_ => _.Definition.Id).ToArray());
        foreach (var (definition, _, _, expected) in _cases)
        {
            var stored = _stored[definition.Id];
            (stored.Owner, stored.Source, stored.Visibility, stored.Origin, stored.Type.Tombstone)
                .ShouldEqual((EventTypeOwner.Server, EventTypeSource.User, expected, "current-store", true));
        }
    }
}
