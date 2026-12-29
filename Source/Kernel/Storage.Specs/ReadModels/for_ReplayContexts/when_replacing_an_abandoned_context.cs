// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.ReadModels.for_ReplayContexts;

public class when_replacing_an_abandoned_context : Specification
{
    readonly ReadModelType _type = new("SomeModelId", ReadModelGeneration.First);
    readonly Guid _earlierJob = Guid.NewGuid();
    readonly Guid _replacementJob = Guid.NewGuid();
    ReplayContext _earlier;
    ReplayContext _replacement;
    ReplayContext? _stored;
    Result<ReplayContext, GetContextError> _current;

    async Task Because()
    {
        var storage = Substitute.For<IReplayContextsStorage>();
        storage.Save(Arg.Any<ReplayContext>()).Returns(call =>
        {
            _stored = call.Arg<ReplayContext>();
            return Task.CompletedTask;
        });
        var contexts = new ReplayContexts(storage);
        _earlier = await contexts.Establish(_type, "some-container", _earlierJob);
        _replacement = await contexts.Establish(_type, "some-container", _replacementJob);
        await contexts.Evict(_type.Identifier, _earlierJob);
        _current = await contexts.TryGet(_type.Identifier);
    }

    [Fact] void should_save_the_replacement_as_the_active_context() => _stored!.ReplayJobId.ShouldEqual((Guid?)_replacementJob);
    [Fact] void should_not_reuse_the_abandoned_revert_container() => _replacement.RevertContainerName.ShouldNotEqual(_earlier.RevertContainerName);
    [Fact] void should_keep_the_new_context_after_the_earlier_job_is_evicted() => _current.AsT0.ShouldEqual(_replacement);
}
