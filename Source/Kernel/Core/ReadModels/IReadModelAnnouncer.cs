// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Defines how every server in the cluster is told that the definition of a read model changed.
/// </summary>
public interface IReadModelAnnouncer
{
    /// <summary>
    /// Tells every active server that the definitions of some read models changed, so nothing on it keeps using the former ones.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the read models belong to.</param>
    /// <param name="readModels">The <see cref="ReadModelIdentifier">read models</see> whose definitions changed.</param>
    /// <returns>The servers that did not answer. Empty when all of them did.</returns>
    /// <remarks>The definitions must be stored first: each server reads them itself.</remarks>
    Task<IEnumerable<UnansweredAnnouncement>> Announce(EventStoreName eventStore, IEnumerable<ReadModelIdentifier> readModels);
}
