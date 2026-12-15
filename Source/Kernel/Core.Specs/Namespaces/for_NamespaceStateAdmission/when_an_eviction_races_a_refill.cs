// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceStateAdmission;

public class when_an_eviction_races_a_refill : given.namespace_lifecycles
{
    readonly TaskCompletionSource<NamespaceLifecycle?> _firstRead = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish() => _lifecycles.Get(_name).Returns(_firstRead.Task, Task.FromResult<NamespaceLifecycle?>(_open));

    async Task Because()
    {
        var refill = _admission.Require(_store, _name).AsTask();
        _admission.Evict(_store, _name);
        _firstRead.SetResult(_open);
        await refill;
        await _admission.Require(_store, _name);
    }

    [Fact] async Task should_read_again_after_the_eviction() => await _lifecycles.Received(2).Get(_name);
}
