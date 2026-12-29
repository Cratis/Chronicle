// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Recognizes the server refusing a write because the container may hold times of day in another format.
/// </summary>
internal static class TimeFormatRefusal
{
    const int BadValue = 2;
    const int DocumentValidationFailure = 121;
    const string MissingHintMessage = "hint provided does not correspond to an existing index";

    /// <summary>
    /// Determines whether a failure is a refusal by a validator or because a hinted index is missing.
    /// </summary>
    /// <param name="exception">The failure.</param>
    /// <returns>True if it is; otherwise false.</returns>
    /// <remarks>A validator a user added refuses with the same code, so this does not prove that the format differs.</remarks>
    internal static bool IsRefusal(Exception exception) =>
        HasError(exception, static (code, _) => code == DocumentValidationFailure) || IsMissingHint(exception);

    /// <summary>
    /// Determines whether a failure is because a hinted index is missing.
    /// </summary>
    /// <param name="exception">The failure.</param>
    /// <returns>True if it is; otherwise false.</returns>
    internal static bool IsMissingHint(Exception exception) =>
        HasError(exception, static (code, message) => code == BadValue && message.Contains(MissingHintMessage, StringComparison.Ordinal));

    /// <summary>
    /// Keeps the refusal recognizable on a claimed path without including a key, command or provider detail.
    /// </summary>
    /// <param name="exception">The server refusal, already recognized by <see cref="IsRefusal"/>.</param>
    /// <returns>The redacted refusal with the same driver exception type.</returns>
    /// <exception cref="InvalidOperationException">The refusal has an unknown driver exception type.</exception>
    internal static Exception WithoutProviderDetails(MongoServerException exception)
    {
        var code = IsMissingHint(exception) ? BadValue : DocumentValidationFailure;
        const string message = "MongoDB refused the read model write.";
        MongoServerException redacted = exception switch
        {
            MongoCommandException => new MongoCommandException(exception.ConnectionId, message, new BsonDocument(), new BsonDocument("code", code)),
            MongoWriteException => new MongoWriteException(exception.ConnectionId, null, null, null),
            MongoBulkWriteException<BsonDocument> => new MongoBulkWriteException<BsonDocument>(exception.ConnectionId, new BulkWriteResult<BsonDocument>.Unacknowledged(0, []), [], null, []),
            _ => throw new InvalidOperationException("MongoDB refused the read model write.")
        };

        // The driver does not expose constructors for write-error details. Keep only the recognized code, not those details.
        redacted.Data[typeof(TimeFormatRefusal)] = code;
        return redacted;
    }

    static bool HasError(Exception exception, Func<int, string, bool> matches) => exception switch
    {
        MongoServerException when exception.Data[typeof(TimeFormatRefusal)] is int code => matches(code, code == BadValue ? MissingHintMessage : string.Empty),
        MongoWriteException { WriteError: { } error } => matches(error.Code, error.Message),
        MongoBulkWriteException bulk => bulk.WriteErrors.Any(error => matches(error.Code, error.Message)),
        MongoCommandException command => matches(command.Code, command.Message),
        _ => false
    };
}
