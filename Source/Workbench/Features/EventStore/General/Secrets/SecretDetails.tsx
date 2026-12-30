// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { IDetailsComponentProps } from '@cratis/components/DataPage';
import { type SecretInformation } from 'Features/Secrets';
import strings from 'Strings';
import { getSecretScopeString } from './getSecretScopeString';

export const SecretDetails = (props: IDetailsComponentProps<SecretInformation>) => (
    <div className="secret-details p-4" style={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
        <h3 className="mb-4">{props.item.name}</h3>

        <div className="field mb-3">
            <label className="font-bold block mb-2">{strings.eventStore.general.secrets.columns.scope}</label>
            <div className="text-sm">{getSecretScopeString(props.item.scope)}</div>
        </div>

        {props.item.namespace && (
            <div className="field mb-3">
                <label className="font-bold block mb-2">{strings.eventStore.general.secrets.columns.namespace}</label>
                <div className="text-sm">{props.item.namespace}</div>
            </div>
        )}

        <div className="field mb-3">
            <label className="font-bold block mb-2">{strings.eventStore.general.secrets.columns.modified}</label>
            <div className="text-sm">{new Date(props.item.modified).toLocaleString()}</div>
        </div>

        <div className="text-sm">{strings.eventStore.general.secrets.neverShown}</div>
    </div>
);
