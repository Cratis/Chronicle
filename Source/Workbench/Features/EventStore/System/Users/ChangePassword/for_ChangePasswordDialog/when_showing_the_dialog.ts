// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createElement, type ReactNode } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { vi } from 'vitest';
import { Guid } from '@cratis/fundamentals';
import type { ChangeUserPassword, IChangeUserPassword } from 'Features/Security';

interface CommandDialogProps {
    initialValues: IChangeUserPassword;
    children: ReactNode;
}

interface InputTextFieldProps {
    value: (command: ChangeUserPassword) => unknown;
    type?: string;
}

describe('when showing the dialog', () => {
    const userId = Guid.parse('3f0c1f5e-6c0f-4b8e-9a56-0d6f5b1f7a11');
    let initialValues: IChangeUserPassword;
    let fields: { property: string; type?: string }[];

    beforeEach(async () => {
        fields = [];
        vi.resetModules();
        vi.doMock('@cratis/arc.react/dialogs', () => ({
            DialogResult: {},
            useDialogContext: () => ({ request: { userId }, closeDialog: vi.fn() }),
        }));
        vi.doMock('@cratis/arc.react/commands', () => ({
            useCommandFormContext: () => ({ setCommandValues: vi.fn() }),
        }));
        vi.doMock('@cratis/components/Common', () => ({ Button: () => null }));
        vi.doMock('@cratis/components/CommandDialog', () => ({
            CommandDialog: (props: CommandDialogProps) => {
                initialValues = props.initialValues;
                return props.children;
            },
        }));
        vi.doMock('@cratis/components/CommandForm', () => ({
            InputTextField: ({ value, type }: InputTextFieldProps) => {
                const propertyNames = new Proxy({}, { get: (_, property) => property }) as ChangeUserPassword;
                fields.push({ property: value(propertyNames) as string, type });
                return null;
            },
        }));
        vi.doMock('Features/Security', () => ({ ChangeUserPassword: class {} }));

        const { ChangePasswordDialog } = await import('../ChangePasswordDialog');
        renderToStaticMarkup(createElement(ChangePasswordDialog));
    });

    afterEach(() => {
        vi.doUnmock('@cratis/arc.react/dialogs');
        vi.doUnmock('@cratis/arc.react/commands');
        vi.doUnmock('@cratis/components/Common');
        vi.doUnmock('@cratis/components/CommandDialog');
        vi.doUnmock('@cratis/components/CommandForm');
        vi.doUnmock('Features/Security');
        vi.resetModules();
    });

    it('should ask for the current password first', () => fields[0].property.should.equal('oldPassword'));
    it('should hide the current password', () => fields[0].type!.should.equal('password'));
    it('should not fill in the current password', () => (initialValues.oldPassword === undefined).should.be.true);
    it('should be for the requested user', () => initialValues.userId!.should.equal(userId));
});
