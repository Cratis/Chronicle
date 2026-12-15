// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Execution;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_idempotency_key;

public class and_a_forwarded_key_shares_the_value_of_a_caller_key : given.an_event_sequence_with_idempotency_keys
{
    string _forwardedIdentity = null!;
    string _callerIdentity = null!;

    async Task Because()
    {
        await _eventSequence.AppendForwardedFromSubscription(_request, _key, CorrelationId.New(), [], Concepts.Identities.Identity.System, _scope);
        _forwardedIdentity = _written.Last().Identity!.Id;
        _written.Clear();
        _callerIdentity = (await AppendKeyedAndIdentity());
    }

    async Task<string> AppendKeyedAndIdentity()
    {
        await AppendKeyed();
        return _written.Last().Identity!.Id;
    }

    [Fact] void should_store_the_forwarded_identity_in_its_own_domain() => _forwardedIdentity.ShouldEqual("kernel-forward:one");
    [Fact] void should_store_the_caller_identity_in_the_caller_domain() => _callerIdentity.ShouldEqual("append-key:one");
}
