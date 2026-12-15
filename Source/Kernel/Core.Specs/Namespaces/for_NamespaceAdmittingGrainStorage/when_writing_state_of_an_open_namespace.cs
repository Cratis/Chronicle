// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces.for_NamespaceAdmittingGrainStorage;

public class when_writing_state_of_an_open_namespace : given.namespace_grain_storage
{
    async Task Establish()
    {
        _admission.Require(_store, _name).Returns(NamespaceIncarnationId.New());
        await _storage.ReadStateAsync("state", _grain, _state);
    }

    Task Because() => _storage.WriteStateAsync("state", _grain, _state);

    [Fact] async Task should_write_the_state() => await _inner.Received(1).WriteStateAsync("state", _grain, _state);
}
