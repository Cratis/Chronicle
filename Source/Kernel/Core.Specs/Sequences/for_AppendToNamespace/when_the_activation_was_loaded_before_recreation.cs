// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Sequences.for_AppendToNamespace;

public class when_the_activation_was_loaded_before_recreation : given.a_protected_append_endpoint
{
    readonly List<NamespaceIncarnationId> _presented = [];

    void Establish() => _eventSequence.AppendToNamespace(
        Arg.Do<NamespaceIncarnationId>(_presented.Add),
        Arg.Any<EventSequences.EventToAppend>(),
        Arg.Any<CorrelationId>(),
        Arg.Any<IEnumerable<Concepts.Auditing.Causation>>(),
        Arg.Any<Concepts.Identities.Identity>(),
        Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScope>()).Returns(
            _ => Task.FromException<EventSequences.AppendResult>(new NamespaceIncarnationRequiresReactivation()),
            _ => Task.FromResult(new EventSequences.AppendResult()));

    Task Because() => Append();

    [Fact] void should_accept_the_append_on_the_fresh_activation() => _error.ShouldBeNull();
    [Fact] void should_present_the_captured_identity_to_both_activations() => _presented.ShouldContainOnly(_captured, _captured);
    [Fact] void should_not_ensure_the_namespace() => _incarnations.DidNotReceiveWithAnyArgs().Ensure(default!, default!);
}
