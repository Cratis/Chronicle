// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Setup;

/// <summary>
/// Defines grain storage that bounds and classifies its own write retries, so the generic resilience pipeline must not replay its writes.
/// </summary>
internal interface IOwnWriteRetries
{
    /// <summary>
    /// Gets whether writes for the grain are retried by the storage itself.
    /// </summary>
    /// <param name="grainId">The <see cref="GrainId"/> being written.</param>
    /// <returns>True when the storage owns the retries; false otherwise.</returns>
    bool OwnsWriteRetries(GrainId grainId);
}
