// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// The exception that is thrown when the kernel does not advertise support for concurrency guards on sources a keyed batch does not write.
/// The batch was not sent and nothing was appended.
/// </summary>
public class KeyedAppendGuardsNotSupported : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="KeyedAppendGuardsNotSupported"/> class.
    /// </summary>
    public KeyedAppendGuardsNotSupported()
        : base("The Chronicle kernel does not advertise support for concurrency guards on sources a keyed batch does not write. The batch was not sent and nothing was appended.")
    {
    }
}
