// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting;

public class and_connecting_uses_the_whole_deadline : given.a_detector_losing_its_connection
{
    async Task Because() => await DetectUntilTheDeadline();

    [Fact] void should_not_block_registration() => _result.ShouldBeEmpty();
    [Fact] void should_explain_that_the_check_was_skipped() => LoggedAt(_logger, LogLevel.Warning).ShouldBeTrue();
    [Fact] void should_not_connect_synchronously() => _ = _connection.DidNotReceive().Services;
}
