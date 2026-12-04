// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager;

public class when_registering_shared_joins_a_flight : given.a_projections_manager_grain
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IProjectionsManager _self;

    protected override ISubscriptionAdmission CreateThrottle()
    {
        _silo.AddService(_telemetry);
        return base.CreateThrottle();
    }

    void Establish()
    {
        _self = Substitute.For<IProjectionsManager>();
        _self.Register(default!, default, default, default).ReturnsForAnyArgs(_ => _release.Task);
        _silo.AddProbe(_ => _self);
    }

    async Task Because()
    {
        var definitions = new[] { CreateDefinition("projection", "read-model") };
        var signature = ProjectionRegistrationSignature.For(definitions, null, null, null);
        using var marker = RegistrationRoute.Enter(RegistrationRoute.Origin.Client, RegistrationKind.Projections);
        var leader = _grain.RegisterShared(signature, definitions);
        var follower = _grain.RegisterShared(signature, definitions);
        _release.SetResult();
        await Task.WhenAll(leader, follower);
    }

    [Fact] void should_count_the_joiner_once() => _telemetry.Received(1).Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Joined);
    [Fact] void should_only_send_one_registration_to_apply() => _self.ReceivedWithAnyArgs(1).Register(default!, default, default, default);
}
