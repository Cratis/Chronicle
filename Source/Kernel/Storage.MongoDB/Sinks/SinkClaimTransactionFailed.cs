// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Exposes the failure kind of a claimed operation without retaining provider details that may contain row keys.
/// </summary>
#pragma warning disable CA1064 // Kernel-only diagnostic; the write path handles it, no public client contract is introduced.
internal sealed class SinkClaimTransactionFailed : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SinkClaimTransactionFailed"/> class.
    /// </summary>
    /// <param name="failure">The original failure, used only to capture safe diagnostics and retry classification.</param>
    internal SinkClaimTransactionFailed(Exception failure)
        : base(Describe(failure), HasTimeout(failure) ? new TimeoutException() : null)
    {
        IsTransient = new MongoDBStorageErrorClassifier().IsTransient(failure);
    }

    /// <summary>
    /// Gets whether the original failure was transient.
    /// </summary>
    internal bool IsTransient { get; }

    static string Describe(Exception failure)
    {
        var provider = FailureChain(failure).OfType<MongoException>().FirstOrDefault();
        var type = (provider ?? failure).GetType().Name;
        var code = provider switch
        {
            MongoWriteConcernException concern when concern.Result?.GetValue("writeConcernError", BsonNull.Value) is BsonDocument details => ReadCode(details),
            MongoCommandException command => ReadCode(command.Result),
            MongoExecutionTimeoutException timeout => timeout.Code,
            MongoWriteException write => write.WriteError?.Code ?? write.WriteConcernError?.Code,
            MongoBulkWriteException { WriteErrors: [var first, ..] } => first.Code,
            MongoBulkWriteException bulk => bulk.WriteConcernError?.Code,
            _ => default(int?)
        };
        return code is { } numberCode && numberCode >= 0
            ? string.Create(CultureInfo.InvariantCulture, $"The read model claim operation failed ({type}, error {numberCode}).")
            : $"The read model claim operation failed ({type}).";
    }

    static int? ReadCode(BsonDocument? result) => result?.GetValue("code", BsonNull.Value) is BsonInt32 code ? code.Value : null;

    static bool HasTimeout(Exception failure) => FailureChain(failure).Any(error => error is TimeoutException or MongoExecutionTimeoutException);

    static IEnumerable<Exception> FailureChain(Exception failure)
    {
        yield return failure;
        IEnumerable<Exception> causes = failure switch
        {
            AggregateException aggregate => aggregate.InnerExceptions,
            { InnerException: { } inner } => [inner],
            _ => []
        };
        foreach (var cause in causes.SelectMany(FailureChain))
        {
            yield return cause;
        }
    }
}
