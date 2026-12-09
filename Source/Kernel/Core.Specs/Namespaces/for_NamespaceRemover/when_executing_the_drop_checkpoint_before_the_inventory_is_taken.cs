// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_executing_the_drop_checkpoint_before_the_inventory_is_taken : given.a_namespace_remover
{
    readonly TaskCompletionSource<Task> _requestsSent = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _acknowledged = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _completedBeforeRequestsWereSent;
    bool _droppedBeforeRequestsWereSent;
    bool _requested;

    void Establish() => _grainDeactivation.RequestDeactivationOf(_eventStore, _namespace, Arg.Any<TimeSpan>()).Returns(_requestsSent.Task);

    async Task Because()
    {
        // Every other dependency completes synchronously, so the checkpoint runs until it awaits the pending requests.
        var drop = _remover.Execute(_eventStore, _namespace, NamespaceRemovalStage.Drop);
        _requested = _grainDeactivation.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(INamespaceGrainDeactivation.RequestDeactivationOf));
        _completedBeforeRequestsWereSent = drop.IsCompleted;
        _droppedBeforeRequestsWereSent = _eventStoreStorage.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IEventStoreStorage.DropNamespace));
        _requestsSent.SetResult(_acknowledged.Task);
        await drop.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_request_deactivation() => _requested.ShouldBeTrue();
    [Fact] void should_not_complete_until_the_requests_are_sent() => _completedBeforeRequestsWereSent.ShouldBeFalse();
    [Fact] void should_not_drop_the_data_until_the_requests_are_sent() => _droppedBeforeRequestsWereSent.ShouldBeFalse();
    [Fact] async Task should_drop_the_data_without_waiting_for_acknowledgements() => await _eventStoreStorage.Received(1).DropNamespace(_namespace);
}
