// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks;

/// <summary>
/// A call an in-process external service received.
/// </summary>
/// <param name="Operation">The verb of an HTTP call, or the method of a gRPC call.</param>
/// <param name="Key">The key of the instance the call is about.</param>
/// <param name="IdempotencyKey">The idempotency key the call carried, if any.</param>
/// <param name="CorrelationId">The correlation id the call carried, if any.</param>
/// <param name="Body">The JSON body or message of the call, if any.</param>
/// <param name="Authorization">The authorization header the call carried, if any.</param>
/// <param name="ApiKey">The <c language="csharp">X-Api-Key</c> header the call carried, if any.</param>
/// <param name="Headers">Every header the call carried, by name.</param>
public record RecordedCall(string Operation, string Key, string? IdempotencyKey, string? CorrelationId, string? Body, string? Authorization = null, string? ApiKey = null, IReadOnlyDictionary<string, string>? Headers = null);
