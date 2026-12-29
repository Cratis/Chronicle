// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using MongoDB.Bson;
using MongoDB.Driver;
using ChildrenSortDirection = Cratis.Chronicle.Changes.SortDirection;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

public partial class ChangesetConverter
{
    static void ApplyChildPush(UpdateAccumulator updates, string property, BsonValue bsonValue, ChildrenOrdering? ordering, PropertyPath identifiedBy)
    {
        // The default append keeps the plain $push it has always been.
        if (ordering?.IsAppend() != false)
        {
            updates.Push(property, bsonValue);
            return;
        }

        // Prepend: $push with $each and $position 0. Sorted: $push with $each and $sort, ordering the whole array the
        // same way the engine does - MongoDB orders missing and null values first ascending and last descending, and
        // equal sort values are ordered by the child's identifier ascending so the order is total and stable.
        int? position = ordering.Placement == ChildrenPlacement.Prepend ? 0 : null;
        var sort = ordering.Placement == ChildrenPlacement.Sorted
            ? new BsonDocumentSortDefinition<BsonValue>(SortDocumentFor(ordering, identifiedBy))
            : null;

        updates.PushEach(property, bsonValue, position, sort);
    }

    static BsonDocument SortDocumentFor(ChildrenOrdering ordering, PropertyPath identifiedBy)
    {
        var sortBy = ordering.SortBy.ToMongoDB();
        var sort = new BsonDocument(sortBy, ordering.Direction == ChildrenSortDirection.Descending ? -1 : 1);
        if (identifiedBy.IsSet && !identifiedBy.IsRoot)
        {
            var identifier = identifiedBy.ToMongoDB();
            if (identifier != sortBy)
            {
                sort.Add(identifier, 1);
            }
        }

        return sort;
    }

    void ApplyChildAdded(UpdateAccumulator updates, ChildAdded childAdded)
    {
        var bsonValue = ToChildBsonValue(childAdded.State, childAdded.ChildrenProperty, writing: true);

        var childrenProperty = childAdded.ChildrenProperty.GetChildrenProperty();
        var arrayIndexers = new ArrayIndexers(childAdded.ArrayIndexers.All.Where(_ => !_.ArrayProperty.Equals(childAdded.ChildrenProperty)));
        var property = updates.AddArrayFilters(converter.ToMongoDBProperty(childrenProperty, arrayIndexers));

        ApplyChildPush(updates, property.Property, bsonValue, childAdded.Ordering, childAdded.IdentifiedByProperty);
    }

    void ApplyNestedCleared(UpdateAccumulator updates, NestedCleared nestedCleared)
    {
        var property = updates.AddArrayFilters(converter.ToMongoDBProperty(nestedCleared.NestedProperty, nestedCleared.ArrayIndexers));
        updates.Unset(property.Property);
    }

    void ApplyChildRemoved(Key key, UpdateAccumulator updates, ChildRemoved childRemoved)
    {
        var childrenProperty = childRemoved.ChildrenProperty.GetChildrenProperty();
        var arrayIndexers = new ArrayIndexers(key.ArrayIndexers.All.Where(_ => !_.ArrayProperty.Equals(childRemoved.ChildrenProperty)));
        var property = updates.AddArrayFilters(converter.ToMongoDBProperty(childrenProperty, arrayIndexers));

        var isPrimitive = ChildStateTypes.IsPrimitive(childRemoved.State);
        var identifiedByProperty = childRemoved.IdentifiedByProperty.ToMongoDB();

        if (!isPrimitive && !string.IsNullOrEmpty(identifiedByProperty))
        {
            // Pull an object child by its identifier rather than by whole-document equality. A child that
            // carries a [PII] member is stored with that member encrypted at rest, so a full-document match
            // against the plaintext removal state never matches and nothing is pulled — the in-memory sink
            // removes by key, so the two sinks would otherwise silently diverge. The identifier is not PII.
            //
            // A scalar value is used unconverted, and unlike the join filter that is not a latent type mismatch. The
            // key here is the array indexer's identifier, which ResolveKey has already coerced to the type the
            // child's identified-by property declares (EnsureCorrectTypeForArrayIndexersOnKey, against the same
            // ITypeFormats this converter would use), and RemoveChild only raises a ChildRemoved once that value
            // has matched the child in the materialized state. Converting again would produce the same BSON, and
            // the unconverted call cannot throw because it is given no target type to coerce to.
            // ChildIdentifierFilter converts composites to their stored shape and matches them order-tolerantly (#6329); scalars stay raw.
            var identifierPath = childRemoved.ChildrenProperty + childRemoved.IdentifiedByProperty;
            updates.PullFilter(property.Property, ChildIdentifierFilter.Matching(identifiedByProperty, childRemoved.Key, converter, identifierPath));
            return;
        }

        updates.Pull(property.Property, ToChildBsonValue(childRemoved.State, childRemoved.ChildrenProperty));
    }

    BsonValue ToChildBsonValue(object state, PropertyPath childrenProperty, bool writing = false)
    {
        if (ChildStateTypes.IsPrimitive(state))
        {
            return state.ToBsonValue(converter.TimeOfDayFormat);
        }

        var root = readModel.GetSchemaForLatestGeneration();
        var schema = root.GetSchemaForPropertyPath(childrenProperty);
        try
        {
            return writing && expandoObjectConverter is ExpandoObjectConverter typed
                ? typed.ToBsonDocumentForWrite((ExpandoObject)state, schema)
                : expandoObjectConverter.ToBsonDocument((state as ExpandoObject)!, schema);
        }
        catch (Exception) when (ReferencedChildPaths.GoesThroughReference(root, childrenProperty, includingLast: true))
        {
            // Before the items of a referenced collection were typed a child was stored untyped, so a member its schema
            // cannot represent (see #3844) was written as it came. Keep doing so rather than failing the write and
            // freezing the partition, as converting a whole list does. The schema is deliberately empty: the shared path
            // helper now also resolves through referenced collections (#6788), so asking it would convert typed again.
            logger.ChildNotConvertible(readModel.Identifier, childrenProperty);
            return expandoObjectConverter.ToBsonDocument((state as ExpandoObject)!, new JsonSchema());
        }
    }
}
