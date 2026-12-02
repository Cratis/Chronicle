// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class and_only_event_types_are_registered : given.a_client_with_a_controlled_kernel
{
    readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<CommandResult> _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    EventStoreStartupStatus _during;
    EventStoreStartupStatus _after;

    void Establish() => _services.EventTypes.RegisterEventTypes(Arg.Any<RegisterEventTypesRequest>()).Returns(_ =>
    {
        _started.TrySetResult();
        return _release.Task;
    });

    async Task Because()
    {
        var opening = OpenConnected(RegistrationMode.EventTypesOnly);
        await _started.Task.WaitAsync(_deadline, TimeProvider.System);
        _during = Read(RegistrationMode.EventTypesOnly);
        _release.SetResult(CommandResult.Success(Guid.Empty));
        await opening.WaitAsync(_deadline, TimeProvider.System);
        _after = Read(RegistrationMode.EventTypesOnly);
    }

    void Destroy() => _release.TrySetResult(CommandResult.Success(Guid.Empty));

    [Fact] void should_only_report_event_types_as_pending() => _during.PendingArtifacts.SetEquals([RegistrationArtifactKind.EventType]).ShouldBeTrue();
    [Fact] void should_complete_after_event_type_registration() => _after.State.ShouldEqual(EventStoreStartupState.Completed);
    [Fact] void should_not_register_projections() => _services.Projections.DidNotReceive().Register(Arg.Any<RegisterRequest>());
}
