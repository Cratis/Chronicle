// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManager.when_applying_retention_policy;

public class and_the_newest_has_no_container : given.a_read_model_replay_manager
{
    protected override IEnumerable<ReadModelOccurrence> OccurrencesToSeed => [OccurrenceStartedAt(0), OccurrenceStartedAt(1), OccurrenceStartedAt(2)];

    void Establish()
    {
        ContainerIs(0, ContainerPresence.Present);
        ContainerIs(1, ContainerPresence.Present);
        ContainerIs(2, ContainerPresence.Missing);
    }

    Task Because() => _manager.ApplyRetentionPolicy(1);

    [Fact] async Task should_keep_the_newest_one_that_has_a_container() => (await _manager.GetOccurrences()).ShouldContainOnly(OccurrenceStartedAt(1));
    [Fact] void should_remove_the_one_without_a_container_and_the_older_one() => _stateStorage.State.RemovedOccurrences.ShouldContainOnly(OccurrenceStartedAt(0), OccurrenceStartedAt(2));
}
