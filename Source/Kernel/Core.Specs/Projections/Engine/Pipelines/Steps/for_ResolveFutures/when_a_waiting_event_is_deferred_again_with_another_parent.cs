// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_waiting_event_is_deferred_again_with_another_parent : given.a_reference_waiting_for_its_parent
{
    StoreFutures _storeFutures;

    void Establish()
    {
        _storedParentId = "previous-parent-key";
        _storeFutures = new StoreFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), Substitute.For<ILogger<StoreFutures>>())
        {
            ClusterReleases = _releases
        };
    }

    async Task Because()
    {
        await HandleEventFor("another-document");
        _storedParentId = "parent-key";
        var deferred = ContextFor("another-document");
        deferred.AddDeferredFuture(_original);
        await _storeFutures.Perform(_projection, deferred);
        await HandleEventFor("parent-key");
    }

    [Fact] void should_read_the_event_again() => _eventReads.ShouldEqual(2);
    [Fact] void should_apply_the_future_to_the_new_parent() => _applied.ShouldEqual(1);
    [Fact] async Task should_remove_the_future() => (await _grain.GetFuturesWithReferences()).ShouldBeEmpty();
}
