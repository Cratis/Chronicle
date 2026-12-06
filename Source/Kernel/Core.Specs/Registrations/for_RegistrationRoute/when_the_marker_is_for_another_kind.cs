// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Registrations.Telemetry;

namespace Cratis.Chronicle.Registrations.for_RegistrationRoute;

public class when_the_marker_is_for_another_kind : Specification
{
    RegistrationRoute.Origin _route;

    void Because()
    {
        using var marker = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.Projections);
        _route = RegistrationRoute.For(RegistrationKind.ReadModels);
    }

    [Fact] void should_not_attribute_the_nested_call_to_a_client() => _route.ShouldEqual(RegistrationRoute.Origin.None);
}
