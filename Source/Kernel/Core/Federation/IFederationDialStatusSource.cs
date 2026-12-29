// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Defines where the state of the kernel's dialer session is read from, wherever in the cluster the session is kept.
/// </summary>
public interface IFederationDialStatusSource
{
    /// <summary>
    /// Gets the state of the dialer session.
    /// </summary>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="FederationDialStatus"/>.</returns>
    Task<FederationDialStatus> Get(CancellationToken cancellationToken = default);
}
