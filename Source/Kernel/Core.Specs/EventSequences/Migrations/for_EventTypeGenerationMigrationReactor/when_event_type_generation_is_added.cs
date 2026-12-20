// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor;

public class when_event_type_generation_is_added : given.a_reactor
{
    void Establish() => _namespaces = [EventStoreNamespaceName.Default, OtherNamespace, OtherNamespace];

    async Task Because() => await _reactor.EventTypeGenerationAdded(_event, _context);

    [Fact] async Task should_start_a_backfill_in_the_default_namespace() =>
        await _jobsManager.Received(1).Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(
            new BackfillEventTypeGenerationsRequest(_event.EventTypeId));

    [Fact] async Task should_start_a_backfill_in_the_other_namespace() =>
        await _jobs[OtherNamespace].Manager.Received(1).Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(
            new BackfillEventTypeGenerationsRequest(_event.EventTypeId));
}
