// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces.for_NamespaceStateAdmission;

public class when_requiring_an_admitted_namespace_twice : given.namespace_lifecycles
{
    void Establish() => _lifecycles.Get(_name).Returns(_open);

    async Task Because()
    {
        await _admission.Require(_store, _name);
        await _admission.Require(_store, "tENANT");
    }

    [Fact] async Task should_read_the_lifecycle_once() => await _lifecycles.Received(1).Get(Arg.Any<EventStoreNamespaceName>());
}
