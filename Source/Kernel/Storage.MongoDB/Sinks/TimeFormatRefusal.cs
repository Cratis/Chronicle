// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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

    static bool HasError(Exception exception, Func<int, string, bool> matches) => exception switch
    {
        MongoWriteException { WriteError: { } error } => matches(error.Code, error.Message),
        MongoBulkWriteException bulk => bulk.WriteErrors.Any(error => matches(error.Code, error.Message)),
        MongoCommandException command => matches(command.Code, command.Message),
        _ => false
    };
}
