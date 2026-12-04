// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_redacting;

/// <summary>
/// Orleans wraps the storage failure; the caller must still see the typed refusal, not the wrapper.
/// </summary>
public class and_the_fence_refuses_the_epoch_write_and_orleans_wrapped_the_refusal : and_the_fence_refuses_the_epoch_write
{
    protected override Exception Refusal => new OrleansException("Error from storage provider", new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch));
}
