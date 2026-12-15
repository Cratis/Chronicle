// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceStateAdmission.given;

public class namespace_lifecycles : Specification
{
    protected readonly EventStoreName _store = "store";
    protected readonly EventStoreNamespaceName _name = "Tenant";
    protected INamespaceIncarnations _incarnations;
    protected INamespaceLifecycleStorage _lifecycles;
    protected NamespaceLifecycle _open;
    protected INamespaceStateAdmission _admission;

    void Establish()
    {
        _incarnations = Substitute.For<INamespaceIncarnations>();
        _incarnations.SupportsLifecycle(_store).Returns(true);
        var capability = Substitute.For<IHaveNamespaceIncarnations>();
        _lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        capability.NamespaceLifecycles.Returns(_lifecycles);
        _incarnations.GetStorage(_store).Returns(capability);
        _open = NamespaceLifecycle.Open(_name, NamespaceIncarnationId.New(), DateTimeOffset.UtcNow);
        _admission = new NamespaceStateAdmission(_incarnations);
    }
}
