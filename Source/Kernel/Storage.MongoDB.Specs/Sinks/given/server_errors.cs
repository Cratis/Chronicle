// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Reflection;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.given;

/// <summary>
/// Creates the failures the server reports; the driver keeps the constructors of their parts internal.
/// </summary>
public static class server_errors
{
    public const int BadValue = 2;
    public const int ValidationFailed = 121;
    public const string MissingHint = "error processing query: planner returned error :: caused by :: hint provided does not correspond to an existing index";

    static readonly ConnectionId _connection = new(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));

    public static MongoWriteException Write(int code, string message = "refused") =>
        new(_connection, Create<WriteError>(ServerErrorCategory.Uncategorized, code, message, new BsonDocument()), null, null);

    public static MongoCommandException Command(int code, string message = "refused") =>
        new(_connection, message, new BsonDocument("update", "things"), new BsonDocument("code", code));

    public static MongoBulkWriteException<BsonDocument> Bulk(int index, ServerErrorCategory category, int code, string message, IReadOnlyList<WriteModel<BsonDocument>> requests) =>
        new(
            _connection,
            new BulkWriteResult<BsonDocument>.Acknowledged(requests.Count, 0, 0, 0, 0, requests.Take(index + 1).ToArray(), []),
            [Create<BulkWriteError>(index, category, code, message, new BsonDocument())],
            null,
            requests.Skip(index + 1).ToArray());

    static T Create<T>(params object[] arguments) =>
        (T)Activator.CreateInstance(typeof(T), BindingFlags.Instance | BindingFlags.NonPublic, null, arguments, null)!;
}
