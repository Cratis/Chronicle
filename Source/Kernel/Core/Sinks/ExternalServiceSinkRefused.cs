// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// The exception that is thrown when a read model cannot be stored in the external service it names.
/// </summary>
/// <param name="readModel">The identifier of the read model.</param>
/// <param name="reason">Why it is refused.</param>
public class ExternalServiceSinkRefused(string readModel, string reason)
    : Exception($"The read model '{readModel}' cannot be stored in an external service: {reason}");
