// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceStateAdmission;

public class when_requiring_a_namespace_recreated_after_a_refusal : given.namespace_lifecycles
{
    NamespaceLifecycle _recreated;
    Exception _error;
    NamespaceIncarnationId? _admitted;

    async Task Establish()
    {
        _lifecycles.Get(_name).Returns(_open with { Status = NamespaceLifecycleStatus.Removed, Stage = NamespaceRemovalStage.Complete });
        _error = await Catch.Exception(async () => await _admission.Require(_store, _name));
        _recreated = NamespaceLifecycle.Open(_name, NamespaceIncarnationId.New(), DateTimeOffset.UtcNow);
        _lifecycles.Get(_name).Returns(_recreated);
    }

    async Task Because() => _admitted = await _admission.Require(_store, _name);

    [Fact] void should_have_refused_the_removed_name() => _error.ShouldBeOfExactType<NamespaceClosing>();
    [Fact] void should_admit_the_new_incarnation() => _admitted.ShouldEqual(_recreated.Incarnation);
}
