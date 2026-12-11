// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// The exception that is thrown when a shape profile cannot describe a valid workload.
/// </summary>
/// <param name="message">The reason the profile is invalid.</param>
/// <param name="innerException">The optional cause of the error.</param>
public sealed class InvalidShapeProfile(string message, Exception? innerException = null) : Exception(message, innerException);
