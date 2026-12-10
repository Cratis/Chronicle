// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnations;

public class when_incarnation_tokens_are_disabled : given.incarnation_routing
{
    void Establish() => _routing = new(_storage, _grains, Options.Create(new ChronicleOptions()));

    Task Because() => _routing.Ensure(_eventStore, _namespace);

    [Fact] void should_not_advertise_token_issuance() => _routing.Enabled.ShouldBeFalse();

    [Fact] async Task should_still_admit_through_the_lifecycle_owner() => await _owner.Received(1).Ensure(_namespace);
}
