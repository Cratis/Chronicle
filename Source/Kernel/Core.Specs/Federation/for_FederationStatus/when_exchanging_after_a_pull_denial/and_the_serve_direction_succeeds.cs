// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationStatus.when_exchanging_after_a_pull_denial;

public class and_the_serve_direction_succeeds : Specification
{
    readonly FederationStatus _status = new();

    void Establish() => _status.RecordDialDenied(FederationDialDirection.Pull);

    void Because() => _status.RecordDialExchange(FederationDialDirection.Serve);

    [Fact] void should_still_be_denied() => _status.GetDial().Denied.ShouldBeTrue();
    [Fact] void should_be_connected() => _status.GetDial().Connected.ShouldBeTrue();
    [Fact] void should_keep_the_denial_error() => _status.GetDial().LastError.ShouldEqual("The producer denied the link");
}
