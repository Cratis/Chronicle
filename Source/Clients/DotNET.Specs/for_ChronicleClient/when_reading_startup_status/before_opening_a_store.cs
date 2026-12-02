// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class before_opening_a_store : given.a_client_with_a_controlled_kernel
{
    EventStoreStartupStatus _first;
    EventStoreStartupStatus _second;

    void Establish() => _connection.ClearReceivedCalls();

    void Because()
    {
        _first = Read();
        _second = Read();
    }

    [Fact] void should_be_not_started() => _first.State.ShouldEqual(EventStoreStartupState.NotStarted);
    [Fact] void should_leave_no_pending_artifacts() => _first.PendingArtifacts.ShouldBeEmpty();
    [Fact] void should_have_no_projection_evidence() => _first.LastSuccessfulProjectionInteraction.ShouldBeNull();
    [Fact] void should_have_no_calls_in_flight() => _first.OldestOutstandingProjectionCallAge.ShouldBeNull();
    [Fact] void should_return_the_same_status_on_repeated_reads() => _second.ShouldEqual(_first);
    [Fact] void should_not_connect() => _connection.DidNotReceive().Connect();
    [Fact] void should_not_resolve_the_namespace() => _resolver.DidNotReceive().Resolve();
    [Fact] void should_not_read_services() => _ = ((IChronicleServicesAccessor)_connection).DidNotReceive().Services;
    [Fact] void should_not_read_or_install_store_lifecycle_callbacks() => _ = _connection.DidNotReceive().Lifecycle;
}
