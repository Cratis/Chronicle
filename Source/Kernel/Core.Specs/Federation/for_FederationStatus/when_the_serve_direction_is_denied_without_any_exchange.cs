// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationStatus;

public class when_the_serve_direction_is_denied_without_any_exchange : Specification
{
    readonly FederationStatus _status = new();

    void Because() => _status.RecordDialDenied(FederationDialDirection.Serve);

    [Fact] void should_be_denied() => _status.GetDial().Denied.ShouldBeTrue();
    [Fact] void should_not_be_connected() => _status.GetDial().Connected.ShouldBeFalse();
}
