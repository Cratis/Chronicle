// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_deactivating;

/// <summary>
/// Orleans surfaces a storage failure wrapped in an <see cref="OrleansException"/>; the refusal must still be recognised
/// as the fence, so it is dropped rather than failing the deactivation.
/// </summary>
public class and_the_fence_refuses_the_flush_and_orleans_wrapped_the_refusal : and_the_fence_refuses_the_flush
{
    protected override Exception Refusal => new OrleansException("Error from storage provider", new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch));
}
