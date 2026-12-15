// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces.for_NamespaceStateAdmission;

public class when_requiring_the_default_namespace : given.namespace_lifecycles
{
    NamespaceIncarnationId? _admitted;

    async Task Because() => _admitted = await _admission.Require(_store, "dEfAuLt");

    [Fact] void should_admit_without_an_incarnation() => _admitted.ShouldBeNull();
    [Fact] void should_not_probe_the_store() => _incarnations.DidNotReceive().SupportsLifecycle(_store);
    [Fact] async Task should_not_read_a_lifecycle() => await _lifecycles.DidNotReceive().Get(Arg.Any<EventStoreNamespaceName>());
}
