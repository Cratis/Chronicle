// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// The response from an HTTP capture source exceeds its byte budget.
/// </summary>
/// <param name="service">The name of the external service.</param>
/// <param name="limit">The configured byte budget.</param>
public class CaptureResponseTooLarge(ExternalServiceName service, int limit)
    : Exception($"The capture response from external service '{service}' exceeds Captures.MaximumResponseBytes ({limit} bytes).");
