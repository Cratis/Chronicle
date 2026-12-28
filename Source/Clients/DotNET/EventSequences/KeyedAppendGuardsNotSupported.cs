// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// The exception that is thrown when a batch with caller-supplied keys needs concurrency guards on sources it does not write and kernel support cannot be established.
/// The batch was not sent and nothing was appended.
/// </summary>
public class KeyedAppendGuardsNotSupported : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="KeyedAppendGuardsNotSupported"/> class.
    /// </summary>
    public KeyedAppendGuardsNotSupported()
        : base("The Chronicle kernel cannot be confirmed to support concurrency guards on sources a keyed batch does not write. The batch was not sent and nothing was appended.")
    {
    }
}
