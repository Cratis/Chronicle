// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_removing_a_namespace_before_raced_grains_acknowledge_deactivation : given.a_namespace_remover
{
    readonly TaskCompletionSource _acknowledged = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _completedBeforeAcknowledgement;
    bool _requested;

    void Establish() => _grainDeactivation.DeactivateGrainsOf(_eventStore, _namespace, waitUntilDeactivated: false).Returns(_acknowledged.Task);

    async Task Because()
    {
        // Every other dependency completes synchronously, so removal runs until it awaits the acknowledgements.
        var removal = _remover.Remove(_eventStore, _namespace);
        _requested = _grainDeactivation.ReceivedCalls().Any(call => call.GetArguments() is [_, _, false]);
        _completedBeforeAcknowledgement = removal.IsCompleted;
        _acknowledged.SetResult();
        await removal.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_request_deactivation_without_waiting() => _requested.ShouldBeTrue();
    [Fact] void should_not_complete_until_the_deactivation_requests_are_acknowledged() => _completedBeforeAcknowledgement.ShouldBeFalse();
}
