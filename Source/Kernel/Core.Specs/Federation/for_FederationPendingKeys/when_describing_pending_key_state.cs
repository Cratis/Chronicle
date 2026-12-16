// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation.for_FederationPendingKeys;

public class when_describing_pending_key_state : Specification
{
    const string WrappedKey = "wrapped-key-marker";
    readonly FederationPendingKeyState _pending = new(FederationIssuanceReasons.Enrollment, default, "attempt", WrappedKey, null);
    string _description;
    string _json;

    void Because()
    {
        _description = _pending.ToString();
        _json = JsonSerializer.Serialize(_pending);
    }

    [Fact] void should_not_include_the_wrapped_key_in_the_description() => _description.ShouldNotContain(WrappedKey);
    [Fact] void should_not_include_the_wrapped_key_in_json() => _json.ShouldNotContain(WrappedKey);
}
