// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class and_registration_was_deployed : given.a_client_with_a_controlled_kernel
{
    EventStoreStartupStatus _status;

    async Task Because()
    {
        await OpenConnected(RegistrationMode.AtDeployment);
        _status = Read(RegistrationMode.AtDeployment);
    }

    [Fact] void should_complete_without_registering_artifacts() => _status.State.ShouldEqual(EventStoreStartupState.Completed);
    [Fact] void should_not_list_pending_artifacts() => _status.PendingArtifacts.ShouldBeEmpty();
    [Fact] void should_not_report_projection_evidence() => _status.LastSuccessfulProjectionInteraction.ShouldBeNull();
    [Fact] void should_not_ensure_the_store() => _services.EventStores.DidNotReceive().EnsureEventStore(Arg.Any<EnsureEventStoreRequest>());
    [Fact] void should_not_register_event_types() => _services.EventTypes.DidNotReceive().RegisterEventTypes(Arg.Any<RegisterEventTypesRequest>());
    [Fact] void should_not_register_projections() => _services.Projections.DidNotReceive().Register(Arg.Any<RegisterRequest>());
}
