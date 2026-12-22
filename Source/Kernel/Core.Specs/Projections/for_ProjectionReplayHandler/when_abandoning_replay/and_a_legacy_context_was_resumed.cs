// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Projections.for_ProjectionReplayHandler.when_abandoning_replay;

public class and_a_legacy_context_was_resumed : given.a_projection_replay_handler_with_projection
{
    IReplayContexts _contexts;

    async Task Establish()
    {
        _contexts = new Storage.InMemory.ReadModels.ReplayContexts();
        _eventStoreNamespaceStorage.ReplayContexts.Returns(_contexts);
        await _contexts.Establish(_readModelType, _readModelName);
        _observerDetails = _observerDetails with { ReplayJobId = Guid.NewGuid() };
        (await _handler.ResumeReplayFor(_observerDetails)).TryGetError(out _).ShouldBeFalse();
    }

    Task Because() => _handler.AbandonReplayFor(_observerDetails, mayCloseLocalReplay: true);

    [Fact] async Task should_evict_the_legacy_context()
    {
        (await _contexts.TryGet(_readModelType.Identifier)).TryGetError(out var error).ShouldBeTrue();
        error.ShouldEqual(GetContextError.NotFound);
    }
}
