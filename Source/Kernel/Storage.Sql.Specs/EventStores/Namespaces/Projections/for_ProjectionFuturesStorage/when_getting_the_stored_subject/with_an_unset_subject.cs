// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.when_getting_the_stored_subject;

public class with_an_unset_subject : given.a_storage_with_a_personal_future
{
    StoredFutureSubject? _subject;

    async Task Establish() => await _storage.Save(
        _projectionId,
        _future with { Event = _future.Event with { Context = _future.Event.Context with { Subject = Subject.NotSet } } });

    async Task Because() => _subject = await _storage.GetStoredSubject(_projectionId, _future.Id);

    [Fact] void should_return_no_subject() => _subject.ShouldEqual(new StoredFutureSubject(null, Source, true));
}
