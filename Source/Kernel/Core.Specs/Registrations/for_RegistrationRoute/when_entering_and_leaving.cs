// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Registrations.Telemetry;

namespace Cratis.Chronicle.Registrations.for_RegistrationRoute;

public class when_entering_and_leaving : Specification
{
    RegistrationRoute.Origin _inner;
    RegistrationRoute.Origin _restored;

    void Because()
    {
        using var outer = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.Projections);
        using (RegistrationRoute.Enter(RegistrationRoute.Origin.Deferred, RegistrationKind.Projections))
        {
            _inner = RegistrationRoute.For(RegistrationKind.Projections);
        }

        _restored = RegistrationRoute.For(RegistrationKind.Projections);
    }

    [Fact] void should_use_the_inner_route_during_the_call() => _inner.ShouldEqual(RegistrationRoute.Origin.Deferred);
    [Fact] void should_restore_the_previous_route() => _restored.ShouldEqual(RegistrationRoute.Origin.Client);
}
