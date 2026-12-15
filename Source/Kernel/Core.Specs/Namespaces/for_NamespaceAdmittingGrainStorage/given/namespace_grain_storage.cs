// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Orleans.Storage;

namespace Cratis.Chronicle.Namespaces.for_NamespaceAdmittingGrainStorage.given;

public class namespace_grain_storage : Specification
{
    protected readonly EventStoreName _store = "store";
    protected readonly EventStoreNamespaceName _name = "tenant";
    protected readonly GrainId _grain = GrainId.Create("observer", "observer#store#tenant#log");
    protected readonly GrainState<string> _state = new();
    protected IGrainStorage _inner;
    protected INamespaceStateAdmission _admission;
    protected IGrainStorage _storage;

    void Establish()
    {
        _inner = Substitute.For<IGrainStorage>();
        _admission = Substitute.For<INamespaceStateAdmission>();
        _storage = new NamespaceAdmittingGrainStorage(_inner, _admission, _ => (_store, _name));
    }
}
