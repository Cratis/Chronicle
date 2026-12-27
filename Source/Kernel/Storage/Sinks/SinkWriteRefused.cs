// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The exception that is thrown when a sink refuses the writes of an event because an earlier queued write was rejected.
/// </summary>
/// <param name="partition">The partition of the refused event.</param>
/// <param name="position">The sequence number of the refused event.</param>
/// <remarks>It only leaves the write that was started; callers of the sink get <see cref="SinkWriteResult.IsRefused"/> instead.</remarks>
public class SinkWriteRefused(Key partition, EventSequenceNumber position)
    : Exception($"The event {position.Value} of partition '{partition}' was refused, as an earlier queued write was rejected");
