// <copyright file="SyncTeamsActivity.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.PreparingToSend
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Microsoft.Azure.Functions.Worker;
    using Microsoft.Extensions.Localization;
    using Microsoft.Extensions.Logging;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.NotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.SentNotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.TeamData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Resources;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Recipients;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Utilities;

    /// <summary>
    /// Sync teams data to Sent notification table.
    /// </summary>
    public class SyncTeamsActivity
    {
        private readonly ITeamDataRepository teamDataRepository;
        private readonly ISentNotificationDataRepository sentNotificationDataRepository;
        private readonly IStringLocalizer<Strings> localizer;
        private readonly INotificationDataRepository notificationDataRepository;
        private readonly IRecipientsService recipientsService;
        private readonly ILogger<SyncTeamsActivity> logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="SyncTeamsActivity"/> class.
        /// </summary>
        /// <param name="teamDataRepository">Team Data repository.</param>
        /// <param name="sentNotificationDataRepository">Sent notification data repository.</param>
        /// <param name="localizer">Localization service.</param>
        /// <param name="notificationDataRepository">Notification data entity repository.</param>
        /// <param name="recipientsService">Recipients service.</param>
        /// <param name="logger">Logger. Isolated worker functions do not reliably support binding
        /// ILogger as an ActivityTrigger method parameter, so it is obtained via constructor
        /// injection instead (see SendFunction for the same pattern).</param>
        public SyncTeamsActivity(
            ITeamDataRepository teamDataRepository,
            ISentNotificationDataRepository sentNotificationDataRepository,
            IStringLocalizer<Strings> localizer,
            INotificationDataRepository notificationDataRepository,
            IRecipientsService recipientsService,
            ILogger<SyncTeamsActivity> logger)
        {
            this.teamDataRepository = teamDataRepository ?? throw new ArgumentNullException(nameof(teamDataRepository));
            this.sentNotificationDataRepository = sentNotificationDataRepository ?? throw new ArgumentNullException(nameof(sentNotificationDataRepository));
            this.localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
            this.notificationDataRepository = notificationDataRepository ?? throw new ArgumentNullException(nameof(notificationDataRepository));
            this.recipientsService = recipientsService ?? throw new ArgumentNullException(nameof(recipientsService));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Sync teams data to Sent notification table.
        /// </summary>
        /// <param name="notification">Notification.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        [Function(FunctionNames.SyncTeamsActivity)]
        public async Task<RecipientsInfo> RunAsync([ActivityTrigger] NotificationDataEntity notification)
        {
            if (notification == null)
            {
                throw new ArgumentNullException(nameof(notification));
            }

            // Get teams data.
            var teamsData = await this.GetTeamDataEntities(notification.Id, notification.Teams);

            // Convert to recipients.
            var recipients = teamsData.Select(teamData => this.ConvertToRecipient(notification.Id, teamData));

            // Store.
            await this.sentNotificationDataRepository.BatchInsertOrMergeAsync(recipients);

            // Store in batches and return batch info.
            return await this.recipientsService.BatchRecipients(recipients);
        }

        /// <summary>
        /// Reads team data entity for every teamId from Storage.
        /// </summary>
        /// <param name="notificationId">Notification Id.</param>
        /// <param name="teamIds">Team Ids.</param>
        /// <returns>Team Data Entities.</returns>
        private async Task<IEnumerable<TeamDataEntity>> GetTeamDataEntities(string notificationId, IEnumerable<string> teamIds)
        {
            var teamDataEntities = await this.teamDataRepository.GetTeamDataEntitiesByIdsAsync(teamIds);

            // Analyzes the team id list used by a notification as recipients.
            // Find the teams in the list that do not exist in DB.
            // Log a warning message for each team that is absent in DB.
            foreach (var teamId in teamIds)
            {
                if (!teamDataEntities.Any(p => p.TeamId == teamId))
                {
                    var errorMessage = this.localizer.GetString("FailedToFindTeamInDbFormat", teamId);
                    this.logger.LogWarning($"Notification {notificationId}: {errorMessage}");
                    await this.notificationDataRepository.SaveWarningInNotificationDataEntityAsync(notificationId, errorMessage);
                }
            }

            return teamDataEntities;
        }

        /// <summary>
        /// Creates recipient from TeamDataEntity.
        /// </summary>
        /// <param name="notificationId">Notification Id.</param>
        /// <param name="team">Team entity.</param>
        /// <returns><see cref="SentNotificationDataEntity"/> object.</returns>
        private SentNotificationDataEntity ConvertToRecipient(string notificationId, TeamDataEntity team)
        {
            return new SentNotificationDataEntity
            {
                PartitionKey = notificationId,
                RowKey = team.TeamId,
                RecipientType = SentNotificationDataEntity.TeamRecipientType,
                RecipientId = team.TeamId,
                StatusCode = SentNotificationDataEntity.InitializationStatusCode,
                ConversationId = team.TeamId,
                TenantId = team.TenantId,
                ServiceUrl = team.ServiceUrl,
            };
        }
    }
}
