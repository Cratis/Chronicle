// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import strings from 'Strings';
import { AllSecrets, RemoveGlobalSecret, RemoveSecret, type SecretInformation } from 'Features/Secrets';
import { SecretScope } from 'Features/Secrets';
import { type EventStoreAndNamespaceParams } from 'Shared';
import { useParams } from 'react-router-dom';
import { useConfirmationDialog, DialogResult, DialogButtons, useDialog } from '@cratis/arc.react/dialogs';
import { Column, DataPage, MenuItem } from '@cratis/components/DataPage';
import { Page } from 'Components/Common/Page';
import * as faIcons from 'react-icons/fa6';
import { useState } from 'react';
import { SetSecretDialog } from './Add/SetSecretDialog';
import { SetGlobalSecretDialog } from './Add/SetGlobalSecretDialog';
import { SecretDetails } from './SecretDetails';
import { getSecretScopeString } from './getSecretScopeString';

export const Secrets = () => {
    const params = useParams<EventStoreAndNamespaceParams>();
    const [selectedSecret, setSelectedSecret] = useState<SecretInformation | null>(null);
    const [showConfirmation] = useConfirmationDialog();
    const [SetSecretDialogWrapper, showSetSecretDialog] = useDialog(SetSecretDialog);
    const [SetGlobalSecretDialogWrapper, showSetGlobalSecretDialog] = useDialog(SetGlobalSecretDialog);
    const [removeSecret] = RemoveSecret.use();
    const [removeGlobalSecret] = RemoveGlobalSecret.use();
    const [refreshTrigger, setRefreshTrigger] = useState(0);

    const refresh = () => setTimeout(() => setRefreshTrigger(previous => previous + 1), 200);

    const handleSet = async () => {
        const [result] = await showSetSecretDialog();
        if (result === DialogResult.Ok) refresh();
    };

    const handleSetGlobal = async () => {
        const [result] = await showSetGlobalSecretDialog();
        if (result === DialogResult.Ok) refresh();
    };

    const handleRemove = async () => {
        if (!selectedSecret) return;
        const result = await showConfirmation(
            strings.eventStore.general.secrets.dialogs.removeSecret.title,
            strings.eventStore.general.secrets.dialogs.removeSecret.message.replace('{name}', selectedSecret.name),
            DialogButtons.YesNo);
        if (result !== DialogResult.Yes) return;

        if (selectedSecret.scope === SecretScope.global) {
            removeGlobalSecret.name = selectedSecret.name;
            await removeGlobalSecret.execute();
        } else {
            removeSecret.eventStore = selectedSecret.eventStore;
            removeSecret.namespace = selectedSecret.namespace;
            removeSecret.name = selectedSecret.name;
            await removeSecret.execute();
        }

        setSelectedSecret(null);
        refresh();
    };

    return (
        <Page title={strings.eventStore.general.secrets.title}>
            <DataPage
                key={refreshTrigger}
                title={strings.eventStore.general.secrets.title}
                query={AllSecrets}
                queryArguments={{ eventStore: params.eventStore! }}
                dataKey='id'
                emptyMessage={strings.eventStore.general.secrets.empty}
                detailsComponent={SecretDetails}
                selection={selectedSecret}
                onSelectionChange={(e) => setSelectedSecret(e.value as SecretInformation)}>

                <DataPage.MenuItems>
                    <MenuItem
                        label={strings.eventStore.general.secrets.actions.set}
                        icon={faIcons.FaPlus}
                        command={handleSet} />
                    <MenuItem
                        label={strings.eventStore.general.secrets.actions.setGlobal}
                        icon={faIcons.FaGlobe}
                        command={handleSetGlobal} />
                    <MenuItem
                        label={strings.eventStore.general.secrets.actions.remove}
                        icon={faIcons.FaTrash}
                        disableOnUnselected
                        command={handleRemove} />
                </DataPage.MenuItems>

                <DataPage.Columns>
                    <Column
                        style={{ width: '300px' }}
                        field='name'
                        header={strings.eventStore.general.secrets.columns.name} />
                    <Column
                        style={{ width: '160px' }}
                        field='scope'
                        header={strings.eventStore.general.secrets.columns.scope}
                        body={(secret: SecretInformation) => getSecretScopeString(secret.scope)} />
                    <Column
                        field='namespace'
                        header={strings.eventStore.general.secrets.columns.namespace} />
                </DataPage.Columns>
            </DataPage>
            <SetSecretDialogWrapper />
            <SetGlobalSecretDialogWrapper />
        </Page>
    );
};
