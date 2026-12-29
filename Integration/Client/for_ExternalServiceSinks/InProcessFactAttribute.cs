// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks;

/// <summary>
/// Marks a fact that needs the kernel in the test process, because the external service is a server of the test process that a
/// kernel in a container cannot reach through its loopback address.
/// </summary>
public sealed class InProcessFactAttribute : FactAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="InProcessFactAttribute"/> class.
    /// </summary>
    /// <param name="sourceFilePath">The path of the source file the fact is in.</param>
    /// <param name="sourceLineNumber">The line of the fact.</param>
    public InProcessFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        if (ChronicleRuntimeOptions.Parse().Mode != ChronicleRuntimeMode.InProcess)
        {
            Skip = "The in-process external service is only reachable when the kernel runs in the test process.";
        }
    }
}
