// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting;

public class and_reconnecting_to_list_event_types_uses_the_whole_deadline : given.a_detector_losing_its_connection
{
    async Task Because()
    {
        _lostOnAcquisition = 2;
        await DetectUntilTheDeadline();
    }

    [Fact] void should_keep_the_observer_finding() => _result.ShouldContainOnly(new ArtifactIdentityDrift(ArtifactKind.Reactor, "Original.SendEmail", "Renamed.SendEmail"));
    [Fact] void should_not_connect_synchronously() => _ = _connection.DidNotReceive().Services;
}
