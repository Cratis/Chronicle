// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Sequences.for_AppendToNamespace;

public class when_the_fresh_activation_must_also_be_reloaded : given.a_protected_append_endpoint
{
    void Establish() => _eventSequence.AppendToNamespace(
        Arg.Any<NamespaceIncarnationId>(),
        Arg.Any<EventSequences.EventToAppend>(),
        Arg.Any<CorrelationId>(),
        Arg.Any<IEnumerable<Concepts.Auditing.Causation>>(),
        Arg.Any<Concepts.Identities.Identity>(),
        Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScope>()).Returns(_ => Task.FromException<EventSequences.AppendResult>(new NamespaceIncarnationRequiresReactivation()));

    Task Because() => Append();

    [Fact] void should_report_the_refusal() => _error.ShouldBeOfExactType<NamespaceIncarnationRequiresReactivation>();
    [Fact] void should_dispatch_once_more_and_then_stop() => _eventSequence.ReceivedCalls().Count().ShouldEqual(2);
}
