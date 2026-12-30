// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { IDetailsComponentProps } from '@cratis/components/DataPage';
import { ExternalService } from 'Features/ExternalServices';
import { ExternalServiceEndpointType, ExternalServiceOperationRole } from 'Features/Contracts/ExternalServices';
import { getEndpointTypeString } from './getEndpointTypeString';
import { getAuthorizationTypeString } from './getAuthorizationTypeString';
import { describeOperationIdempotency, isIdempotent, OperationIdempotencyDescription } from './getOperationIdempotency';
import strings from 'Strings';
import { HeaderSummary } from 'Components/Headers/HeaderSummary';

export const ExternalServiceDetails = (props: IDetailsComponentProps<ExternalService>) => {
    const endpointTypeName = getEndpointTypeString(props.item.endpointType);
    const isHttp = props.item.endpointType === ExternalServiceEndpointType.http || props.item.endpointType === ExternalServiceEndpointType.grpc;

    const operations = Object.entries(props.item.operations || {});
    const idempotencyStrings = strings.eventStore.general.externalServices.idempotency;
    const idempotencyOf = (operation: (typeof operations)[number][1]): OperationIdempotencyDescription =>
        describeOperationIdempotency(props.item.endpointType, operation.role, operation.method, operation.idempotency);
    const nonIdempotentWrites = operations.filter(([, operation]) => !isIdempotent(idempotencyOf(operation)));

    return (
        <div className="external-service-details p-4" style={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
            <h3 className="mb-4">{props.item.name}</h3>

            <div className="field mb-3">
                <label className="font-bold block mb-2">{strings.eventStore.general.externalServices.columns.endpointType}</label>
                <div className="text-sm">{endpointTypeName}</div>
            </div>

            {isHttp && (
                <>
                    <div className="field mb-3">
                        <label className="font-bold block mb-2">{strings.eventStore.general.externalServices.columns.url}</label>
                        <div className="text-sm">{props.item.url}</div>
                    </div>

                    <div className="field mb-3">
                        <label className="font-bold block mb-2">{strings.eventStore.general.externalServices.columns.authorization}</label>
                        <div className="text-sm">{getAuthorizationTypeString(props.item.authorizationType)}</div>
                    </div>

                    <div className="field mb-3">
                        <label className="font-bold block mb-2">{strings.eventStore.general.externalServices.columns.writes}</label>
                        <div className="text-sm">
                            {props.item.allowWrites
                                ? strings.eventStore.general.externalServices.columns.writesAllowed
                                : strings.eventStore.general.externalServices.columns.writesReadOnly}
                        </div>
                    </div>

                    {operations.length > 0 && (
                        <div className="field mb-3">
                            <label className="font-bold block mb-2">{strings.eventStore.general.externalServices.columns.operations}</label>
                            <div className="text-sm">
                                <table className="external-service-operations" style={{ borderCollapse: 'collapse' }}>
                                    <thead>
                                        <tr>
                                            <th className="text-left pr-3">{strings.eventStore.general.externalServices.columns.name}</th>
                                            <th className="text-left pr-3">{idempotencyStrings.role}</th>
                                            <th className="text-left pr-3">{idempotencyStrings.method}</th>
                                            <th className="text-left pr-3">{idempotencyStrings.route}</th>
                                            <th className="text-left">{idempotencyStrings.column}</th>
                                        </tr>
                                    </thead>
                                    <tbody>
                                        {operations.map(([name, operation]) => (
                                            <tr key={name}>
                                                <td className="pr-3"><strong>{name}</strong></td>
                                                <td className="pr-3">{ExternalServiceOperationRole[operation.role]}</td>
                                                <td className="pr-3">{operation.method}</td>
                                                <td className="pr-3">{operation.route}</td>
                                                <td data-testid={`idempotency-${name}`}>{idempotencyStrings.descriptions[idempotencyOf(operation)]}</td>
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                            </div>
                        </div>
                    )}

                    {props.item.allowWrites && operations.length > 0 && (
                        <div className="field mb-3">
                            <label className="font-bold block mb-2">{idempotencyStrings.replayability}</label>
                            <div className="text-sm" data-testid="replayability">
                                {nonIdempotentWrites.length === 0
                                    ? idempotencyStrings.replayable
                                    : idempotencyStrings.notReplayable.replace('{operations}', nonIdempotentWrites.map(([name]) => name).join(', '))}
                            </div>
                        </div>
                    )}

                    {Object.keys(props.item.headers || {}).length > 0 && (
                        <div className="field mb-3">
                            <label className="font-bold block mb-2">Headers</label>
                            <div className="text-sm">
                                <HeaderSummary headers={props.item.headers} headerValuesSet={props.item.headerValuesSet} />
                            </div>
                        </div>
                    )}
                </>
            )}

            {!isHttp && (
                <>
                    <div className="field mb-3">
                        <label className="font-bold block mb-2">{strings.eventStore.general.externalServices.columns.host}</label>
                        <div className="text-sm">{props.item.host}</div>
                    </div>

                    <div className="field mb-3">
                        <label className="font-bold block mb-2">{strings.eventStore.general.externalServices.columns.port}</label>
                        <div className="text-sm">{props.item.port}</div>
                    </div>

                    <div className="field mb-3">
                        <label className="font-bold block mb-2">{strings.eventStore.general.externalServices.columns.database}</label>
                        <div className="text-sm">{props.item.database}</div>
                    </div>

                    <div className="field mb-3">
                        <label className="font-bold block mb-2">{strings.eventStore.general.externalServices.columns.username}</label>
                        <div className="text-sm">{props.item.username}</div>
                    </div>

                    {Object.keys(props.item.options || {}).length > 0 && (
                        <div className="field mb-3">
                            <label className="font-bold block mb-2">Options</label>
                            <div className="text-sm">
                                <ul>
                                    {Object.entries(props.item.options).map(([key, value]) => (
                                        <li key={key}><strong>{key}:</strong> {String(value)}</li>
                                    ))}
                                </ul>
                            </div>
                        </div>
                    )}
                </>
            )}
        </div>
    );
};
