// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Defines the read model definitions this server was last told about.
/// </summary>
/// <remarks>
/// Whatever keeps something built from a read model's definition - a pipeline, and the sink bound to it - can compare it with
/// the announced definition without asking another server.
/// </remarks>
public interface IAnnouncedReadModels
{
    /// <summary>
    /// Begins an announcement. Must be called before the definitions are read.
    /// </summary>
    /// <returns>The ticket to give to <see cref="Set"/>. A later announcement has a higher ticket.</returns>
    long Begin();

    /// <summary>
    /// Sets the definitions of an event store, unless an announcement that began later has already set them.
    /// </summary>
    /// <param name="ticket">The ticket from <see cref="Begin"/>.</param>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the definitions belong to.</param>
    /// <param name="definitions">All the <see cref="ReadModelDefinition">definitions</see> of the event store.</param>
    void Set(long ticket, EventStoreName eventStore, IEnumerable<ReadModelDefinition> definitions);

    /// <summary>
    /// Gets the announced definition of a read model.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the read model belongs to.</param>
    /// <param name="readModel">The <see cref="ReadModelIdentifier"/>.</param>
    /// <param name="ticket">The ticket of the announcement. It changes with every announcement, also when the definition did not.</param>
    /// <param name="definition">The announced <see cref="ReadModelDefinition"/>.</param>
    /// <returns>True when the read model has been announced on this server, false if not.</returns>
    bool TryGet(EventStoreName eventStore, ReadModelIdentifier readModel, out long ticket, [NotNullWhen(true)] out ReadModelDefinition? definition);
}
