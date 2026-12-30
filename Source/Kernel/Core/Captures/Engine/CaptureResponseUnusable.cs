// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// The exception that is thrown when a response of a capture does not have the shape the capture declares.
/// </summary>
/// <param name="service">The name of the external service.</param>
/// <param name="reason">Why the response could not be used.</param>
public class CaptureResponseUnusable(ExternalServiceName service, string reason)
    : Exception($"The capture response from external service '{service}' could not be used: {reason}");
