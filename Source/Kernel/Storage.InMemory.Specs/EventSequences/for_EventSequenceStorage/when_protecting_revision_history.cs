// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Sequences.for_AppendedEvent;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.InMemory.Compliance;
using Cratis.Chronicle.Storage.InMemory.Identities;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.for_EventSequenceStorage;

[PerFactSpecificationLifecycle]
public class when_protecting_revision_history : when_reading_protected_revision_history
{
    protected override Task<(IEventSequenceStorage Sequence, IEncryptionKeyStorage Keys)> CreateStorage(IEventTypesStorage eventTypes) =>
        Task.FromResult<(IEventSequenceStorage, IEncryptionKeyStorage)>((new EventSequenceStorage(_store, _namespace, EventSequenceId.Log, new IdentityStorage()), new EncryptionKeyStorage()));
}
