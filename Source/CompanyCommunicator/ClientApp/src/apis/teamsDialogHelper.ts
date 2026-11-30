// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

// Helper to bridge the legacy (TeamsJS v1) task module shape used throughout this
// codebase to the TeamsJS v2 dialog.url API, without having to rewrite every call site.
import * as microsoftTeams from "@microsoft/teams-js";

export interface ILegacyTaskInfo {
    title?: string;
    height?: number;
    width?: number;
    url?: string;
    card?: string;
    fallbackUrl?: string;
    completionBotId?: string;
}

export type LegacySubmitHandler = (err?: string, result?: string | object) => void;

/**
 * Opens a dialog (replaces the deprecated microsoftTeams.tasks.startTask API).
 */
export function openDialog(taskInfo: ILegacyTaskInfo, submitHandler?: LegacySubmitHandler): void {
    const urlDialogInfo: microsoftTeams.UrlDialogInfo = {
        url: taskInfo.url || "",
        title: taskInfo.title,
        fallbackUrl: taskInfo.fallbackUrl,
        size: {
            height: taskInfo.height || 530,
            width: taskInfo.width || 600,
        },
    };

    microsoftTeams.dialog.url.open(urlDialogInfo, (response: microsoftTeams.dialog.ISdkResponse) => {
        if (submitHandler) {
            submitHandler(response.err, response.result);
        }
    });
}

/**
 * Submits and closes the current dialog (replaces the deprecated microsoftTeams.tasks.submitTask API).
 */
export function submitDialog(result?: string | object, appIds?: string | string[]): void {
    microsoftTeams.dialog.url.submit(result, appIds);
}
