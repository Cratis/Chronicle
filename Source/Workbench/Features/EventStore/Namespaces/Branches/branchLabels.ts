// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import strings from 'Strings';
import { BranchKind, BranchStatus } from 'Features/Concepts/Branches';
import { BranchInformation } from 'Features/Branches';

const branchStrings = strings.eventStore.namespaces.branches;

/**
 * The origin a branch of production names, as the kernel reports it.
 */
const mainOrigin = 'main';

/**
 * The largest sequence number a browser can tell apart from its neighbours. The kernel reports a rehearsal's
 * fork point as the largest unsigned 64-bit number, which only arrives as a rounded value above this.
 */
const largestExactSequenceNumber = Number.MAX_SAFE_INTEGER;

/**
 * Gets the label of the kind of a rehearsal or branch.
 * @param kind The {@link BranchKind}.
 * @returns The label.
 */
export const getBranchKindLabel = (kind: BranchKind): string =>
    kind === BranchKind.rehearsal ? branchStrings.kinds.rehearsal : branchStrings.kinds.branch;

/**
 * Gets the label of the status of a rehearsal or branch.
 * @param status The {@link BranchStatus}.
 * @returns The label.
 */
export const getBranchStatusLabel = (status: BranchStatus): string => {
    switch (status) {
        case BranchStatus.active: return branchStrings.statuses.active;
        case BranchStatus.expiring: return branchStrings.statuses.expiring;
        case BranchStatus.expired: return branchStrings.statuses.expired;
        case BranchStatus.merged: return branchStrings.statuses.merged;
        case BranchStatus.discarded: return branchStrings.statuses.discarded;
        case BranchStatus.purged: return branchStrings.statuses.purged;
        default: return branchStrings.statuses.unknown;
    }
};

/**
 * Gets what a rehearsal or branch was forked from: production, or the name of the rehearsal a branch was started from.
 * @param branch The {@link BranchInformation}.
 * @returns The label.
 */
export const getOriginLabel = (branch: BranchInformation): string =>
    branch.origin.toLowerCase() === mainOrigin ? branchStrings.main : branch.origin;

/**
 * Gets the fork point of a rehearsal or branch. A rehearsal sees production live and has none.
 * @param branch The {@link BranchInformation}.
 * @returns The fork point, or a label saying it is not available.
 */
export const getForkPointLabel = (branch: BranchInformation): string =>
    branch.kind === BranchKind.rehearsal || !Number.isInteger(branch.forkPoint) || branch.forkPoint < 0 || branch.forkPoint > largestExactSequenceNumber
        ? branchStrings.notAvailable
        : branch.forkPoint.toString();

/**
 * Gets when the lease of a rehearsal or branch runs out. A rehearsal has no lease.
 * @param branch The {@link BranchInformation}.
 * @returns The time the lease runs out, or a label saying there is none.
 */
export const getLeaseLabel = (branch: BranchInformation): string =>
    hasLease(branch) ? branch.leaseExpires.toLocaleString() : branchStrings.noLease;

/**
 * Gets when the grace period of a branch ends, after which it is purged. A rehearsal has no lease and no grace period.
 * @param branch The {@link BranchInformation}.
 * @returns The time the grace period ends, or a label saying there is no lease.
 */
export const getGraceEndsLabel = (branch: BranchInformation): string =>
    hasLease(branch)
        ? new Date(branch.leaseExpires.getTime() + (branch.gracePeriod?.totalMilliseconds ?? 0)).toLocaleString()
        : branchStrings.noLease;

/**
 * Tells whether a rehearsal or branch has a lease. The kernel reports the largest date it has for a rehearsal.
 * @param branch The {@link BranchInformation}.
 * @returns True if it has a lease.
 */
export const hasLease = (branch: BranchInformation): boolean =>
    branch.kind !== BranchKind.rehearsal &&
    branch.leaseExpires instanceof Date &&
    !Number.isNaN(branch.leaseExpires.getTime()) &&
    branch.leaseExpires.getUTCFullYear() < 9999;

/**
 * Gets the label of a lifecycle event of a rehearsal or branch.
 * @param eventType The event type, such as BranchMerged.
 * @returns The label, or the event type itself when it is not one this version knows.
 */
export const getLifecycleEventLabel = (eventType: string): string =>
    (branchStrings.events as Record<string, string>)[eventType] ?? eventType;
