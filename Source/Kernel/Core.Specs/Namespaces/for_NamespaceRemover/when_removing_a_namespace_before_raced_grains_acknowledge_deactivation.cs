// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_removing_a_namespace_before_raced_grains_acknowledge_deactivation : given.a_namespace_remover
{
    readonly TaskCompletionSource _requested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _acknowledged = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _completedBeforeAcknowledgement;

    void Establish() => _grainDeactivation.DeactivateGrainsOf(_eventStore, _namespace, waitUntilDeactivated: false).Returns(_ =>
    {
        _requested.SetResult();
        return _acknowledged.Task;
    });

    async Task Because()
    {
        var removal = _remover.Remove(_eventStore, _namespace);
        await _requested.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _completedBeforeAcknowledgement = removal.IsCompleted;
        _acknowledged.SetResult();
        await removal.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_not_complete_until_the_deactivation_requests_are_acknowledged() => _completedBeforeAcknowledgement.ShouldBeFalse();
}
