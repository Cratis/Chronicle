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
/// An unkeyed append has no deduplication key: the correlation id is not a key, so retrying after a lost reply
/// could store the same event twice. Keyed appends settle against stored receipts and keep the default retry policy,
/// which also honours the kernel's grpc-retry-pushback-ms header.
/// </remarks>
internal static class ChannelServiceConfig
{
    static readonly string _eventSequencesService = "Cratis.Chronicle.Contracts.Sequences.EventSequences";

    /// <summary>
    /// Creates a service configuration without retries for unkeyed appends.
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
                    AppendMethod(nameof(IEventSequences.Append)),
                    AppendMethod(nameof(IEventSequences.AppendWithNamedTags)),
                    AppendMethod(nameof(IEventSequences.AppendMany)),
                    AppendMethod(nameof(IEventSequences.AppendManyWithNamedTags)),
                    AppendMethod(nameof(IEventSequences.AppendManyForEventSources)),
                    AppendMethod(nameof(IEventSequences.AppendManyForEventSourcesWithNamedTags))
                }
            }
        }
    };

    static MethodName AppendMethod(string name) => new() { Service = _eventSequencesService, Method = name };
}
