// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { inject, injectable } from 'tsyringe';
import { GetFailedPartitionDetail, type FailedPartitionDetail, type FailedPartitionListItem, RetryPartition as TryRecoverFailedPartition } from 'Features/Observation';
import { runInAction } from 'mobx';
import { Guid } from '@cratis/fundamentals';
import { type QueryResult } from '@cratis/arc/queries';
import { type EventStoreAndNamespaceParams } from 'Shared';

export type FailedPartitionSelection = Pick<FailedPartitionListItem, 'id' | 'observerId' | 'partition'>;
type LookupState = 'idle' | 'loading' | 'ready' | 'missing' | 'denied' | 'failed';

@injectable()
export class FailedPartitionsViewModel {
    private _origin?: string;
    private _restoreKey = '';
    private _generation = 0;
    restorationState: LookupState = 'idle';
    detailState: LookupState = 'idle';
    selectedFailedPartition?: FailedPartitionSelection;
    details?: FailedPartitionDetail;

    constructor(
        @inject('params') private _params: EventStoreAndNamespaceParams,
        @inject(GetFailedPartitionDetail) private readonly _failures: GetFailedPartitionDetail
    ) {}

    handleParams(params: EventStoreAndNamespaceParams) {
        const changed = params.eventStore !== this._params.eventStore || params.namespace !== this._params.namespace;
        this._params = { ...params };
        if (changed) return this.restoreFromOrigin();
    }

    handleQueryParams(query: { failedPartitionId?: string }) {
        this._origin = typeof query.failedPartitionId === 'string' && query.failedPartitionId.length > 0 ? query.failedPartitionId : undefined;
        return this.restoreFromOrigin();
    }

    selectFailedPartition(item: FailedPartitionSelection | null | undefined) {
        this.restorationState = 'idle';
        return this.loadDetail(item?.id, item ?? undefined);
    }

    async retryRestoration() {
        if (this.restorationState !== 'failed' && this.restorationState !== 'denied') return;
        this._restoreKey = '';
        await this.restoreFromOrigin();
    }

    detached() {
        this._generation++;
    }

    private restoreFromOrigin() {
        const { eventStore, namespace } = this._params;
        const origin = this._origin;
        const key = JSON.stringify([eventStore, namespace, origin]);
        if (key === this._restoreKey) return;
        this._restoreKey = key;
        this.restorationState = origin ? 'missing' : 'idle';
        return this.loadDetail(origin && Guid.isGuid(origin) ? Guid.parse(origin) : undefined);
    }

    private async loadDetail(id?: Guid, selection?: FailedPartitionSelection) {
        const { eventStore, namespace } = this._params;
        const generation = ++this._generation;
        this.selectedFailedPartition = selection;
        this.details = undefined;
        this.detailState = 'idle';
        if (!id || !eventStore || !namespace) return;
        const state = selection ? 'detailState' : 'restorationState';
        this[state] = 'loading';
        try {
            const result = await this._failures.perform({ eventStore, namespace, id });
            runInAction(() => {
                if (generation === this._generation) this.applyDetailResult(result, state, selection);
            });
        } catch {
            runInAction(() => {
                if (generation === this._generation) this[state] = 'failed';
            });
        }
    }

    private applyDetailResult(
        result: QueryResult<FailedPartitionDetail>,
        state: 'detailState' | 'restorationState',
        selection?: FailedPartitionSelection
    ) {
        if (!result.isSuccess) {
            this[state] = result.isAuthorized === false ? 'denied' : 'failed';
        } else if (!result.data?.found) {
            this[state] = 'missing';
        } else {
            this.selectedFailedPartition = selection ?? result.data;
            this.details = result.data;
            this[state] = 'ready';
        }
    }

    async retry() {
        if (this.selectedFailedPartition) {
            const command = new TryRecoverFailedPartition();
            command.eventStore = this._params.eventStore!;
            command.namespace = this._params.namespace!;
            command.observerId = this.selectedFailedPartition.observerId;
            command.eventSequenceId = '';
            command.partition = this.selectedFailedPartition.partition;
            await command.execute();
        }
    }
}
