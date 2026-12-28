// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationStatus;

public class when_the_session_fails_after_a_denial : Specification
{
    readonly FederationStatus _status = new();

    void Establish() => _status.RecordDialDenied(FederationDialDirection.Pull);

    void Because() => _status.RecordDialFailed("The session closed unexpectedly");

    [Fact] void should_still_be_denied() => _status.GetDial().Denied.ShouldBeTrue();
}
