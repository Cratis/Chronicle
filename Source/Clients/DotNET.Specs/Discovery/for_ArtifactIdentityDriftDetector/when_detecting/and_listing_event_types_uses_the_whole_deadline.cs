// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Observation.for_ObserverStartPacer.given;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting;

public class and_listing_event_types_uses_the_whole_deadline : given.a_detector
{
    static readonly TimeSpan _specTimeout = TimeSpan.FromSeconds(10);

    readonly StartClock _clock = new();
    readonly TaskCompletionSource _listing = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish()
    {
        _services.Services.EventTypes.AllEventTypes(Arg.Any<AllEventTypesRequest>(), Arg.Any<CallContext>())
            .Returns(ListUntilCancelled);
        _detector = new(_services, "Testing", "default", Substitute.For<Events.IEventTypes>(), _logger, _clock);
    }

    async Task Because()
    {
        var detecting = _detector.Detect(_current);
        await _listing.Task.WaitAsync(_specTimeout, TimeProvider.System);
        _clock.Advance(TimeSpan.FromSeconds(5));
        _result = await detecting.WaitAsync(_specTimeout, TimeProvider.System);
    }

    [Fact] void should_keep_the_observer_finding() => _result.ShouldContainOnly(new ArtifactIdentityDrift(ArtifactKind.Reactor, "Original.SendEmail", "Renamed.SendEmail"));

    async Task<QueryResult<IEnumerable<EventTypeDetailsResponse>>> ListUntilCancelled(CallInfo call)
    {
        _listing.TrySetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, TimeProvider.System, call.Arg<CallContext>().CancellationToken);
        return QueryResult<IEnumerable<EventTypeDetailsResponse>>.Success(Guid.NewGuid(), []);
    }
}
