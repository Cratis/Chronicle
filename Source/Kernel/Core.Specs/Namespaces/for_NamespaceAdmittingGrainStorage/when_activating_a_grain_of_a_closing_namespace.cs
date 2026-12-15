// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceAdmittingGrainStorage;

public class when_activating_a_grain_of_a_closing_namespace : given.a_closing_namespace
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _storage.ReadStateAsync("state", _grain, _state));

    [Fact] void should_refuse_the_grain_access() => _error.ShouldBeOfExactType<NamespaceClosing>();
    [Fact] async Task should_not_access_the_underlying_storage() => await _inner.DidNotReceive().ReadStateAsync("state", _grain, _state);
}
