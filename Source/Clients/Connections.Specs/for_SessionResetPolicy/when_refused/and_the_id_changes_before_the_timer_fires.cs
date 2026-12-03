// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_refused;

public class and_the_id_changes_before_the_timer_fires : and_a_paced_reset_becomes_obsolete
{
    protected override Task InvalidateReset() => _lifecycle.Disconnected();
}
