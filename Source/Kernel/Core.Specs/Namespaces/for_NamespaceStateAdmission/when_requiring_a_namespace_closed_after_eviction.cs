// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceStateAdmission;

public class when_requiring_a_namespace_closed_after_eviction : given.namespace_lifecycles
{
    Exception _error;

    async Task Establish()
    {
        _lifecycles.Get(_name).Returns(_open);
        await _admission.Require(_store, _name);
        _lifecycles.Get(_name).Returns(_open with { Status = NamespaceLifecycleStatus.Closing, Stage = NamespaceRemovalStage.Deactivate });
        _admission.Evict(_store, "tENANT");
    }

    async Task Because() => _error = await Catch.Exception(async () => await _admission.Require(_store, _name));

    [Fact] void should_refuse_the_evicted_name_after_it_closed() => _error.ShouldBeOfExactType<NamespaceClosing>();
}
