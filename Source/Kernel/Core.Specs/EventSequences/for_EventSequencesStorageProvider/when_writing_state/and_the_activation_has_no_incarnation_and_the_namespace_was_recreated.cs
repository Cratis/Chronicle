// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.when_writing_state;

public class and_the_activation_has_no_incarnation_and_the_namespace_was_recreated : given.a_provider_with_fenced_storage
{
    void Establish() => lifecycle = lifecycle! with { PreviousIncarnation = new NamespaceIncarnationId(Guid.NewGuid()) };

    Task Because() => Write();

    [Fact] void should_refuse_the_write() => _error.ShouldBeOfExactType<NamespaceCommitRejected>();
    [Fact] void should_adopt_nothing() => state.State.ActivationIncarnation.ShouldBeNull();
    [Fact] void should_not_save_outside_the_fence() => eventSequenceStorage.DidNotReceive().SaveState(Arg.Any<EventSequenceState>());
    [Fact] void should_not_save_under_a_fence() => _contexts.ShouldBeEmpty();
    [Fact] void should_log_the_refusal() => logger.Received(1).Log(LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), null, Arg.Any<Func<Arg.AnyType, Exception?, string>>());
}
