// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager;

public class when_a_queued_flight_is_started_by_another_caller : given.a_projections_manager_grain
{
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<RegistrationRoute.Origin> _routes = [];

    protected override Configuration.ChronicleOptions CreateOptions() => new() { Registration = new() { MaxConcurrentRegistrations = 1 } };

    void Establish()
    {
        var self = Substitute.For<IProjectionsManager>();
        self.Register(default!, default, default, default).ReturnsForAnyArgs(_ =>
        {
            _routes.Add(RegistrationRoute.For(RegistrationKind.Projections));
            return _routes.Count == 1 ? _release.Task : Task.CompletedTask;
        });
        _silo.AddProbe(_ => self);
    }

    async Task Because()
    {
        using var internalRoute = RegistrationRoute.Enter(RegistrationRoute.Origin.Deferred, RegistrationKind.Projections);
        var first = _grain.RegisterShared("first", [CreateDefinition("first", "read-model")]);
        Task second;
        using (RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.Projections))
        {
            second = _grain.RegisterShared("second", [CreateDefinition("second", "read-model")]);
        }

        _release.SetResult();
        await Task.WhenAll(first, second);
    }

    [Fact] void should_use_each_leaders_route() => _routes.ShouldEqual(new[] { RegistrationRoute.Origin.Deferred, RegistrationRoute.Origin.Client });
}
