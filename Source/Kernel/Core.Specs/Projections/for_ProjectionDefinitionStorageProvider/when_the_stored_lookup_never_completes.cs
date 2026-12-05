// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_the_stored_lookup_never_completes : given.a_skipping_provider
{
    TaskCompletionSource<ProjectionDefinition?> _never;
    TimeSpan _elapsed;

    void Establish()
    {
        _never = new();
        _eventStoreStorage.Projections.FindOrDefault(Arg.Any<ProjectionId>()).Returns(_never.Task);
    }

    async Task Because()
    {
        var started = DateTimeOffset.UtcNow;
        await Write().WaitAsync(ProjectionDefinitionStorageProvider.LookupBudget + TimeSpan.FromSeconds(30));
        _elapsed = DateTimeOffset.UtcNow - started;
        _never.SetException(new TimeoutException());
    }

    [Fact] Task should_have_asked_storage() => _eventStoreStorage.Projections.Received(1).FindOrDefault(Arg.Any<ProjectionId>());
    [Fact] void should_write_within_the_budget() => (_elapsed < ProjectionDefinitionStorageProvider.LookupBudget + TimeSpan.FromSeconds(3)).ShouldBeTrue();
    [Fact] Task should_preserve_and_save_on_the_normal_path() => _eventStoreStorage.Projections.Received(1).Save(_firstDefinition);
    [Fact] Task should_preserve_provenance() => _provenance.Received(1).Preserve(Arg.Any<EventStoreName>());
}
