// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { TimeSpan } from '@cratis/fundamentals';
import { BranchInformation } from 'Features/Branches';
import { BranchKind, BranchStatus } from 'Features/Concepts/Branches';

/**
 * The largest unsigned 64-bit number, as a browser receives the fork point the kernel reports for a rehearsal: rounded
 * to the nearest number it can hold.
 */
export const unavailableForkPoint = 2 ** 64;

/**
 * A rehearsal of the namespace, as the kernel reports it: no fork point and no lease.
 * @returns The {@link BranchInformation}.
 */
export const aRehearsal = (): BranchInformation => Object.assign(new BranchInformation(), {
    name: 'Staging',
    id: 'staging',
    kind: BranchKind.rehearsal,
    origin: 'Main',
    forkPoint: unavailableForkPoint,
    tags: [],
    leaseDuration: TimeSpan.parse('00:00:00'),
    gracePeriod: TimeSpan.parse('00:00:00'),
    status: BranchStatus.active,
    suffix: 'staging',
    started: new Date('2026-01-01T00:00:00Z'),
    leaseExpires: new Date('9999-12-31T23:59:59.999Z'),
    lastChanged: new Date('2026-01-01T00:00:00Z'),
    allowMerge: true,
    namespace: 'tenant-a~staging'
});

/**
 * A branch started from a rehearsal, with a lease of ten hours and a grace period of five.
 * @returns The {@link BranchInformation}.
 */
export const aBranchOfTheRehearsal = (): BranchInformation => Object.assign(new BranchInformation(), {
    name: 'Simulation',
    id: 'run-1',
    kind: BranchKind.branch,
    origin: 'Staging',
    forkPoint: 41,
    tags: ['what-if'],
    leaseDuration: TimeSpan.parse('10:00:00'),
    gracePeriod: TimeSpan.parse('05:00:00'),
    status: BranchStatus.expiring,
    suffix: 'staging~abcdefghij',
    started: new Date('2026-01-01T00:00:00Z'),
    leaseExpires: new Date('2026-01-01T10:00:00Z'),
    lastChanged: new Date('2026-01-01T09:00:00Z'),
    allowMerge: true,
    namespace: 'tenant-a~staging~abcdefghij'
});
