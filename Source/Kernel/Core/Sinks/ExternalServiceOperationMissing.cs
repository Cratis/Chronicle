// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// The exception that is thrown when a sink names an operation the external service does not have, or that has another role than the sink uses it for.
/// </summary>
/// <param name="service">The name of the external service.</param>
/// <param name="operation">The name of the operation.</param>
/// <param name="reason">Why the operation cannot be used.</param>
public class ExternalServiceOperationMissing(string service, string operation, string reason)
    : Exception($"The operation '{operation}' cannot be used on the external service '{service}': {reason}");
