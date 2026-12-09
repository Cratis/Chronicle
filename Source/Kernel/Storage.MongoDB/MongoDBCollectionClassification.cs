// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Classifies command targets without publishing user-defined names. Dynamic collection roles are registered by storage.
/// </summary>
internal static class MongoDBCollectionClassification
{
    /// <summary>Storage-owned event sequence collection class.</summary>
    internal const string EventSequence = "event-sequence";

    /// <summary>Storage-owned read model collection class.</summary>
    internal const string ReadModel = "read-model";

    /// <summary>Unknown target class.</summary>
    internal const string Other = "other";

    static readonly HashSet<string> _wellKnownNames = typeof(WellKnownCollectionNames)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.IsLiteral && field.FieldType == typeof(string))
        .Select(field => (string)field.GetRawConstantValue()!)
        .ToHashSet(StringComparer.Ordinal);

    /// <summary>Maps collection roles by cluster so identical names on separate deployments cannot alias.</summary>
    static readonly ConditionalWeakTable<ClusterId, ConcurrentDictionary<(string Database, string Collection), string>> _roles = new();

    /// <summary>Tracks roles for a cluster that has the telemetry subscriber.</summary>
    /// <param name="opened">The opening cluster event.</param>
    internal static void TrackCluster(ClusterOpeningEvent opened) => _roles.GetOrCreateValue(opened.ClusterId);

    /// <summary>Registers a collection role for an instrumented database.</summary>
    /// <param name="database">The database owning the collection.</param>
    /// <param name="collection">The collection name.</param>
    /// <param name="role">The bounded storage role.</param>
    internal static void Register(IMongoDatabase database, string collection, string role)
    {
        if (_wellKnownNames.Contains(collection))
        {
            return;
        }

        if (database.GetNativeClient()?.Cluster?.ClusterId is { } cluster && _roles.TryGetValue(cluster, out var roles))
        {
            roles.TryAdd((database.DatabaseNamespace.DatabaseName, collection), role);
        }
    }

    /// <summary>Classifies the target of a recognized driver command.</summary>
    /// <param name="started">The command start.</param>
    /// <param name="command">The bounded command name.</param>
    /// <returns>A fixed collection name or storage class, never a dynamic name.</returns>
    internal static string Classify(CommandStartedEvent started, string command)
    {
        if (command == Other || started.Command.ElementCount == 0)
        {
            return Other;
        }

        var value = command == "getMore"
            ? started.Command.GetValue("collection", BsonNull.Value)
            : started.Command.GetElement(0).Value;
        if (value is not { IsString: true })
        {
            return Other;
        }

        var collection = value.AsString;
        if (_wellKnownNames.Contains(collection))
        {
            return collection;
        }

        if (_roles.TryGetValue(started.ConnectionId.ServerId.ClusterId, out var roles) &&
            roles.TryGetValue((started.DatabaseNamespace.DatabaseName, collection), out var role))
        {
            return role;
        }

        return Other;
    }
}
