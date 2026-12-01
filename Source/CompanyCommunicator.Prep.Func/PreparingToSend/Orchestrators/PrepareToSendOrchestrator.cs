// <copyright file="PrepareToSendOrchestrator.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.PreparingToSend
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Microsoft.Azure.Functions.Worker;
    using Microsoft.DurableTask;
    using Microsoft.Extensions.Logging;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.NotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Recipients;

    /// <summary>
    /// Prepare to Send orchestrator.
    ///
    /// This function prepares to send a notification to the target audience.
    ///
    /// Performs following:
    /// 1. Stores the message in sending notification table.
    /// 2. Syncs recipients information to sent notification table.
    /// 3. Creates teams conversation with recipients if required.
    /// 4. Starts Data aggregation.
    /// 5. Starts Send Queue orchestration.
    /// </summary>
    public static class PrepareToSendOrchestrator
    {
        /// <summary>
        /// This is the durable orchestration method,
        /// which kicks off the preparing to send process.
        /// </summary>
        /// <param name="context">Durable orchestration context.</param>
        /// <param name="log">Logger.</param>
        /// <returns>A task that represents the work queued to execute.</returns>
        [Function(FunctionNames.PrepareToSendOrchestrator)]
        public static async Task RunOrchestrator(
            [OrchestrationTrigger] TaskOrchestrationContext context)
        {
            var log = context.CreateReplaySafeLogger(nameof(PrepareToSendOrchestrator));
            var notificationDataEntity = context.GetInput<NotificationDataEntity>();

            if (!context.IsReplaying)
            {
                log.LogInformation($"Start to prepare to send the notification {notificationDataEntity.Id}!");
            }

            try
            {
                if (!context.IsReplaying)
                {
                    log.LogInformation("About to store message content.");
                }

                await context.CallActivityAsync(
                    FunctionNames.StoreMessageActivity,
                    notificationDataEntity,
                    FunctionSettings.DefaultRetryOptions);

                if (!context.IsReplaying)
                {
                    log.LogInformation("About to sync recipients.");
                }

                var recipientsInfo = await context.CallSubOrchestratorAsync<RecipientsInfo>(
                    FunctionNames.SyncRecipientsOrchestrator,
                    notificationDataEntity,
                    FunctionSettings.DefaultRetryOptions);

                // Proactive Installation
                if (recipientsInfo.HasRecipientsPendingInstallation)
                {
                    if (!context.IsReplaying)
                    {
                        log.LogInformation("About to create 1:1 conversations for recipients if required.");
                    }

                    // Update notification status.
                    await context.CallActivityAsync(
                        FunctionNames.UpdateNotificationStatusActivity,
                        (recipientsInfo.NotificationId, NotificationStatus.InstallingApp),
                        FunctionSettings.DefaultRetryOptions);

                    // Fan Out/Fan In Conversation orchestrator.
                    await FanOutFanInSubOrchestratorAsync(context, FunctionNames.TeamsConversationOrchestrator, recipientsInfo);
                }

                if (!context.IsReplaying)
                {
                    log.LogInformation("About to send messages to send queue.");
                }

                // Update notification status.
                await context.CallActivityAsync(
                    FunctionNames.UpdateNotificationStatusActivity,
                    (notificationDataEntity.Id, NotificationStatus.Sending),
                    FunctionSettings.DefaultRetryOptions);

                // Update Total recipient count.
                await context.CallActivityAsync(
                    FunctionNames.DataAggregationTriggerActivity,
                    (notificationDataEntity.Id, recipientsInfo.TotalRecipientCount),
                    FunctionSettings.DefaultRetryOptions);

                // Fan-out/ Fan-in send queue orchestrator.
                await FanOutFanInSubOrchestratorAsync(context, FunctionNames.SendQueueOrchestrator, recipientsInfo);

                log.LogInformation($"PrepareToSendOrchestrator successfully completed for notification: {notificationDataEntity.Id}!");
            }
            catch (Exception ex)
            {
                var errorMessage = $"PrepareToSendOrchestrator failed for notification: {notificationDataEntity.Id}. Exception Message: {ex.Message}";
                log.LogError(ex, errorMessage);

                await context.CallActivityAsync(
                    FunctionNames.HandleFailureActivity,
                    (notificationDataEntity, ex.Message),
                    FunctionSettings.DefaultRetryOptions);
            }
        }

        private static async Task FanOutFanInSubOrchestratorAsync(TaskOrchestrationContext context, string functionName, RecipientsInfo recipientsInfo)
        {
            var tasks = new List<Task>();

            // Fan-out
            foreach (var batchKey in recipientsInfo.BatchKeys)
            {
                var task = context.CallSubOrchestratorAsync(
                    functionName,
                    batchKey,
                    FunctionSettings.DefaultRetryOptions);
                tasks.Add(task);
            }

            // Fan-in
            await Task.WhenAll(tasks);
        }
    }
}
