// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel.given;

public class a_channel_over_a_kernel_not_reading_writes : a_channel_over_a_scripted_kernel
{
    protected override bool ReadWrites => false;
}
