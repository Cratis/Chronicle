// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManagerStorageProvider.when_writing_state;

public class and_removing_a_later_occurrence_fails : given.a_removed_occurrence
{
    ReadModelOccurrence _failingOccurrence;
    Exception _error;

    void Establish()
    {
        _failingOccurrence = _removedOccurrence with { RevertContainerName = "TheReadModel-20260517110000" };
        _state.State!.RemovedOccurrences = [_removedOccurrence, _failingOccurrence];
        _readModelDefinitionsStorage.GetAll().Returns([Definition(_key.ReadModel, _removedOccurrence.RevertContainerName)]);
        _sink.Remove(_failingOccurrence.RevertContainerName).Returns(Task.FromException(new TimeoutException()));
    }

    async Task Because() => _error = await Catch.Exception(() => _provider.WriteStateAsync("name", GrainId.Create("type", (string)_key), _state));

    [Fact] void should_report_the_failure() => _error.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_only_come_back_for_the_one_that_failed() => _state.State!.RemovedOccurrences.ShouldContainOnly(_failingOccurrence);
}
