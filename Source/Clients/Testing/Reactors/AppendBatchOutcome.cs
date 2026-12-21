// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Reactors;

namespace Cratis.Chronicle.Testing.Reactors;

/// <summary>
/// An observed batch from an <see cref="AppendBatches"/> return value.
/// </summary>
/// <param name="Delivery">The triggering delivery, with the same identity on redelivery.</param>
/// <param name="BatchIndex">The zero-based position of the batch, including empty batches.</param>
/// <param name="Events">The events in the batch as returned by the reactor, including any explicit destinations.</param>
/// <param name="Result">The append result, including whether the events were already appended or rejected. Null for empty batches or when only recording.</param>
public sealed record AppendBatchOutcome(ReactorDelivery Delivery, int BatchIndex, IReadOnlyList<object> Events, AppendManyResult? Result);
