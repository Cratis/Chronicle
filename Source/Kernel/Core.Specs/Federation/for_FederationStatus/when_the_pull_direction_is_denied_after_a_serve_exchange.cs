// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationStatus;

public class when_the_pull_direction_is_denied_after_a_serve_exchange : Specification
{
    readonly FederationStatus _status = new();

    void Establish() => _status.RecordDialExchange(FederationDialDirection.Serve);

    void Because() => _status.RecordDialDenied(FederationDialDirection.Pull);

    [Fact] void should_be_denied() => _status.GetDial().Denied.ShouldBeTrue();
    [Fact] void should_stay_connected() => _status.GetDial().Connected.ShouldBeTrue();
}
