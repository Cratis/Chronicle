// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_the_next_attempt_follows_a_failed_one : given.a_skipping_provider
{
    Exception _firstFailure;

    void Establish()
    {
        StoredIs(_firstDefinition with { });
        _history.Record(Arg.Any<ProjectionDefinitionHistoryEntry>()).Returns(Task.FromException(new TimeoutException()), Task.CompletedTask);
    }

    async Task Because()
    {
        _firstFailure = await Catch.Exception(Write);
        await Write();
    }

    [Fact] void should_have_failed_the_first_attempt() => _firstFailure.ShouldBeOfExactType<TimeoutException>();
    [Fact] Task should_not_skip_the_retry_even_though_the_stored_definition_is_equal() => _eventStoreStorage.Projections.Received(1).Save(_firstDefinition);
}
