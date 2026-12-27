// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Queries;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting;

public class and_listing_event_types_fails : given.a_detector
{
    void Establish() => _services.Services.EventTypes.AllEventTypes(Arg.Any<AllEventTypesRequest>(), Arg.Any<CallContext>()).Returns(QueryResult<IEnumerable<EventTypeDetailsResponse>>.Error(Guid.NewGuid(), new KernelUnavailable()));

    async Task Because() => _result = await _detector.Detect(_current);

    [Fact] void should_keep_only_the_observer_finding() => _result.ShouldContainOnly(new ArtifactIdentityDrift(ArtifactKind.Reactor, "Original.SendEmail", "Renamed.SendEmail"));
    [Fact] void should_warn_that_the_event_type_check_was_skipped() => _logger.ReceivedCalls().Any(_ =>
        _.GetMethodInfo().Name == nameof(ILogger.Log) &&
        Equals(_.GetArguments()[0], LogLevel.Warning) &&
        _.GetArguments()[1] is EventId id && id.Name == nameof(DiscoveryLogMessages.EventTypeIdentityDriftCheckSkipped)).ShouldBeTrue();
}
