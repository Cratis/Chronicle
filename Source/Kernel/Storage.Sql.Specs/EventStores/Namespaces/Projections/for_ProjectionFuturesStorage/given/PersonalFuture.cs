// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.given;

public static class PersonalFuture
{
    public static ProjectionFuture Create(ProjectionId projectionId, ulong sequenceNumber, string person, string source, DateTimeOffset created)
    {
        dynamic content = new ExpandoObject();
        content.name = person;
        content.expression = "$created";
        var context = EventContext.Empty with
        {
            SequenceNumber = sequenceNumber,
            EventType = new("ChildCreated", 1),
            EventSourceId = source,
            Subject = person
        };
        return new(
            ProjectionFutureId.New(),
            projectionId,
            new AppendedEvent(context, content),
            "parents",
            "children",
            "id",
            "id",
            new Key(person, ArrayIndexers.NoIndexers),
            created)
        {
            CanonicalParentKey = person
        };
    }

    public static ProjectionFuture ReferenceTo(ProjectionFuture future, EventSequenceId eventSequenceId, DateTimeOffset created) =>

        // Still carries the content of the future, so that only the storage can be what leaves it out.
        future with
        {
            IsReference = true,
            EventSequenceId = eventSequenceId,
            Created = created
        };
}
