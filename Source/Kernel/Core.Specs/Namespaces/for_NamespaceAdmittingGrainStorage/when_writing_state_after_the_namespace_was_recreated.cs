// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceAdmittingGrainStorage;

public class when_writing_state_after_the_namespace_was_recreated : given.namespace_grain_storage
{
    Exception _error;

    async Task Establish()
    {
        _admission.Require(_store, _name).Returns(NamespaceIncarnationId.New(), NamespaceIncarnationId.New());
        await _storage.ReadStateAsync("state", _grain, _state);
    }

    async Task Because() => _error = await Catch.Exception(() => _storage.WriteStateAsync("state", _grain, _state));

    [Fact] void should_require_a_fresh_activation() => _error.ShouldBeOfExactType<NamespaceIncarnationRequiresReactivation>();
    [Fact] async Task should_not_write_into_the_new_incarnation() => await _inner.DidNotReceive().WriteStateAsync("state", _grain, _state);
}
