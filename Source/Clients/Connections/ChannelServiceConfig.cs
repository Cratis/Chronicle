// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Sequences;
using Grpc.Core;
using Grpc.Net.Client.Configuration;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Defines the retry policy for the Chronicle gRPC channel.
/// </summary>
/// <remarks>
/// Unkeyed appends and compensation have no deduplication key: the correlation id is not a key, so retrying
/// after a lost reply could store the same event twice. Keyed appends settle against stored receipts and keep the
/// default retry policy, which also honours the kernel's grpc-retry-pushback-ms header.
/// </remarks>
internal static class ChannelServiceConfig
{
    const string EventSequencesService = "Cratis.Chronicle.Contracts.Sequences.EventSequences";

    /// <summary>
    /// Creates a service configuration without retries for unkeyed appends or compensation.
    /// </summary>
    /// <returns>The configuration for a new channel.</returns>
    internal static ServiceConfig Create() => new()
    {
        MethodConfigs =
        {
            new MethodConfig
            {
                Names = { MethodName.Default },
                RetryPolicy = new RetryPolicy
                {
                    MaxAttempts = 5,
                    InitialBackoff = TimeSpan.FromSeconds(1),
                    MaxBackoff = TimeSpan.FromSeconds(10),
                    BackoffMultiplier = 1.5,
                    RetryableStatusCodes = { StatusCode.Unavailable }
                }
            },
            new MethodConfig
            {
                Names =
                {
                    EventSequenceMethod(nameof(IEventSequences.Append)),
                    EventSequenceMethod(nameof(IEventSequences.AppendWithNamedTags)),
                    EventSequenceMethod(nameof(IEventSequences.AppendMany)),
                    EventSequenceMethod(nameof(IEventSequences.AppendManyWithNamedTags)),
                    EventSequenceMethod(nameof(IEventSequences.AppendManyForEventSources)),
                    EventSequenceMethod(nameof(IEventSequences.AppendManyForEventSourcesWithNamedTags)),
                    EventSequenceMethod(nameof(IEventSequences.Compensate))
                }
            }
        }
    };

    static MethodName EventSequenceMethod(string name) => new() { Service = EventSequencesService, Method = name };
}
