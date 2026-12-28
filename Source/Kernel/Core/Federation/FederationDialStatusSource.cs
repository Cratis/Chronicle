// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents an implementation of <see cref="IFederationDialStatusSource"/> that asks the consumer that keeps the session.
/// </summary>
/// <remarks>
/// The session is kept by one grain on one silo, and what it exchanged is recorded in the memory of that silo. A kernel of several silos answers a
/// status request on any of them, so reading the memory of the silo that answered would show a session that works as one that never exchanged.
/// </remarks>
/// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
/// <param name="local">The <see cref="IFederationStatus"/> of this silo, used when the consumer cannot be asked.</param>
/// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
[Singleton]
public sealed class FederationDialStatusSource(IGrainFactory grainFactory, IFederationStatus local, ILogger<FederationDialStatusSource> logger) : IFederationDialStatusSource
{
    static readonly TimeSpan _patience = TimeSpan.FromSeconds(5);

    /// <inheritdoc/>
    public async Task<FederationDialStatus> Get(CancellationToken cancellationToken = default)
    {
        try
        {
            return await grainFactory.GetGrain<IFederationConsumer>(FederationDial.BindingId).GetDialStatus().WaitAsync(_patience, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.ConsumerNotAsked(exception.GetType().Name);
            return local.GetDial();
        }
    }
}
