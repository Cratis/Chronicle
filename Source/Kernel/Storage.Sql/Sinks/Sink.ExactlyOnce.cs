// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// The <see cref="SinkWriteMode.ExactlyOnce"/> part of the <see cref="Sink"/>.
/// </content>
public partial class Sink
{
    /// <inheritdoc/>
    /// <remarks>
    /// The SQL sink does not yet keep applied positions, so a counter on a projection that collapses event sources onto one
    /// row is written as <see cref="SinkWriteMode.Always"/> and can be applied twice when an event is delivered again. The kernel
    /// reports every such projection. Tracked in Cratis/Chronicle#6952.
    /// </remarks>
    public Task<bool> CanGuaranteeExactlyOnceWrites() => Task.FromResult(false);
}
