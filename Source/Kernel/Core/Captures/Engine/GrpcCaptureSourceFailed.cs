// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// The exception that is thrown when a gRPC external service cannot be read for a capture.
/// </summary>
/// <param name="externalService">The name of the external service.</param>
/// <param name="reason">What went wrong.</param>
/// <param name="inner">The optional exception behind it.</param>
public class GrpcCaptureSourceFailed(string externalService, string reason, Exception? inner = default)
    : Exception($"The gRPC external service '{externalService}' could not be read for a capture: {reason}", inner);
