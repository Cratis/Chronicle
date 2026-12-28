// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationStatus.when_exchanging_after_a_pull_denial;

public class and_the_pull_direction_recovers : Specification
{
    readonly FederationStatus _status = new();

    void Establish()
    {
        _status.RecordDialDenied(FederationDialDirection.Pull);
        _status.RecordDialExchange(FederationDialDirection.Serve);
    }

    void Because() => _status.RecordDialExchange(FederationDialDirection.Pull);

    [Fact] void should_clear_the_denial() => _status.GetDial().Denied.ShouldBeFalse();
    [Fact] void should_clear_the_denial_error() => _status.GetDial().LastError.ShouldBeNull();
}
