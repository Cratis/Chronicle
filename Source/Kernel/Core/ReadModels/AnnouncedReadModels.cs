// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IAnnouncedReadModels"/>.
/// </summary>
[Singleton]
public class AnnouncedReadModels : IAnnouncedReadModels
{
    readonly ConcurrentDictionary<EventStoreName, Announcement> _announcements = new();
    long _lastTicket;

    /// <inheritdoc/>
    public long Begin() => Interlocked.Increment(ref _lastTicket);

    /// <inheritdoc/>
    public void Set(long ticket, EventStoreName eventStore, IEnumerable<ReadModelDefinition> definitions)
    {
        var announcement = new Announcement(ticket, definitions.ToDictionary(_ => _.Identifier));
        _announcements.AddOrUpdate(
            eventStore,
            static (_, next) => next,
            static (_, current, next) => current.Ticket > next.Ticket ? current : next,
            announcement);
    }

    /// <inheritdoc/>
    public bool TryGet(EventStoreName eventStore, ReadModelIdentifier readModel, out long ticket, [NotNullWhen(true)] out ReadModelDefinition? definition)
    {
        if (_announcements.TryGetValue(eventStore, out var announcement) && announcement.Definitions.TryGetValue(readModel, out definition))
        {
            ticket = announcement.Ticket;
            return true;
        }

        ticket = 0;
        definition = null;
        return false;
    }

    sealed record Announcement(long Ticket, IReadOnlyDictionary<ReadModelIdentifier, ReadModelDefinition> Definitions);
}
