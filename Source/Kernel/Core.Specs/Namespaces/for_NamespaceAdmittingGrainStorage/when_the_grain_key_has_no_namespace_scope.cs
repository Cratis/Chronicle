// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces.for_NamespaceAdmittingGrainStorage;

public class when_the_grain_key_has_no_namespace_scope : given.namespace_grain_storage
{
    void Establish() => _storage = new NamespaceAdmittingGrainStorage(_inner, _admission, _ => null);

    Task Because() => _storage.WriteStateAsync("state", _grain, _state);

    [Fact] async Task should_leave_the_key_to_the_underlying_provider() => await _inner.Received(1).WriteStateAsync("state", _grain, _state);
    [Fact] async Task should_not_check_admission() => await _admission.DidNotReceive().Require(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>());
}
