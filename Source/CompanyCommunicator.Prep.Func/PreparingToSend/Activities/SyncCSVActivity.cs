// <copyright file="SyncCSVActivity.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.PreparingToSend
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using Microsoft.Azure.Functions.Worker;
    using Microsoft.Extensions.Localization;
    using Microsoft.Extensions.Logging;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Extensions;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.NotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.SentNotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.UserData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Resources;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MicrosoftGraph;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Recipients;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.User;
    using Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.PreparingToSend.Extensions;
    using Newtonsoft.Json;
    using GraphUser = Microsoft.Graph.Models.User;

    /// <summary>
    /// Syncs users of the CSV file to Sent notification table.
    /// </summary>
    public class SyncCSVActivity
    {
        private readonly IUserDataRepository userDataRepository;
        private readonly ISentNotificationDataRepository sentNotificationDataRepository;
        private readonly IUsersService usersService;
        private readonly INotificationDataRepository notificationDataRepository;
        private readonly IUserTypeService userTypeService;
        private readonly IRecipientsService recipientsService;
        private readonly IStringLocalizer<Strings> localizer;
        private readonly ILogger<SyncCSVActivity> logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="SyncCSVActivity"/> class.
        /// </summary>
        /// <param name="userDataRepository">User Data repository.</param>
        /// <param name="sentNotificationDataRepository">Sent notification data repository.</param>
        /// <param name="usersService">Users service.</param>
        /// <param name="notificationDataRepository">Notification data entity repository.</param>
        /// <param name="userTypeService">User type service.</param>
        /// <param name="recipientsService">The recipients service.</param>
        /// <param name="localizer">Localization service.</param>
        /// <param name="logger">Logger. Isolated worker functions do not reliably support binding
        /// ILogger as an ActivityTrigger method parameter, so it is obtained via constructor
        /// injection instead (see SendFunction for the same pattern).</param>
        public SyncCSVActivity(
            IUserDataRepository userDataRepository,
            ISentNotificationDataRepository sentNotificationDataRepository,
            IUsersService usersService,
            INotificationDataRepository notificationDataRepository,
            IUserTypeService userTypeService,
            IRecipientsService recipientsService,
            IStringLocalizer<Strings> localizer,
            ILogger<SyncCSVActivity> logger)
        {
            this.userDataRepository = userDataRepository ?? throw new ArgumentNullException(nameof(userDataRepository));
            this.sentNotificationDataRepository = sentNotificationDataRepository ?? throw new ArgumentNullException(nameof(sentNotificationDataRepository));
            this.usersService = usersService ?? throw new ArgumentNullException(nameof(usersService));
            this.notificationDataRepository = notificationDataRepository ?? throw new ArgumentNullException(nameof(notificationDataRepository));
            this.userTypeService = userTypeService ?? throw new ArgumentNullException(nameof(userTypeService));
            this.recipientsService = recipientsService ?? throw new ArgumentNullException(nameof(recipientsService));
            this.localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Syncs CSV users to Sent notification table.
        /// </summary>
        /// <param name="notification">Input.</param>
        /// <returns>It returns the group transitive members first page and next page url.</returns>
        [Function(FunctionNames.SyncCSVActivity)]
        public async Task<RecipientsInfo> RunAsync([ActivityTrigger] NotificationDataEntity notification)
        {
            if (notification == null)
            {
                throw new ArgumentNullException(nameof(notification));
            }

            this.logger.LogInformation("About to process the list of CSV users.");
            this.logger.LogInformation("notification.CsvUsers: " + notification.CsvUsers);

            // sync users from the csv file
            List<GraphUser> users = new List<GraphUser>();
            // string strtp = notification.CsvUsers.Substring(2, notification.CsvUsers.Length - 4);

            string strtp = Regex.Replace(notification.CsvUsers, @"\[|\]|\""|\s+", string.Empty);

            var csvUsersArray = strtp.Split(",");

            string usertp;
            GraphUser usr;
            foreach (string userst in csvUsersArray)
            {
                if (!userst.IsNullOrEmpty())
                {
                    // usertp = userst.Substring(1, userst.Length - 2).Trim();
                    this.logger.LogInformation("Processing: " + userst);

                    try
                    {
                        usr = await this.usersService.GetUserAsync(userst);
                        users.Add(usr);
                        this.logger.LogInformation("User " + userst + " added to the collection.");
                    }
                    catch (Exception ex)
                    {
                        this.logger.LogError("User not added to the collection.");
                        this.logger.LogError("User " + userst + " is invalid. " + ex.Message);
                    }
                }
            }

            this.logger.LogDebug("About to convert to recipients.");

            // Convert to Recipients
            var recipients = await this.GetRecipientsAsync(notification.Id, users);
            this.logger.LogDebug("CSV Users converted to recipients.");

            this.logger.LogDebug("About to store the list of recipients on the database.");

            // Store.
            await this.sentNotificationDataRepository.BatchInsertOrMergeAsync(recipients);
            this.logger.LogDebug("Sent messages stored on the database for future updates.");

            this.logger.LogDebug("Finished. Batching recipients and moving to the next pipeline step.");

            // Store in batches and return batch info.
            return await this.recipientsService.BatchRecipients(recipients);
        }

        /// <summary>
        /// Reads corresponding user entity from User table and creates a recipient for every user.
        /// </summary>
        /// <param name="notificationId">Notification Id.</param>
        /// <param name="users">Users.</param>
        /// <returns>List of recipients.</returns>
        private async Task<IEnumerable<SentNotificationDataEntity>> GetRecipientsAsync(string notificationId, IEnumerable<GraphUser> users)
        {
            var recipients = new ConcurrentBag<SentNotificationDataEntity>();

            // Get User Entities.
            var maxParallelism = Math.Min(100, users.Count());
            await Task.WhenAll(users.ForEachAsync(maxParallelism, async user =>
            {
                var userEntity = await this.userDataRepository.GetAsync(UserDataTableNames.UserDataPartition, user.Id);

                // This is to set the type of user(existing only, new ones will be skipped) to identify later if it is member or guest.
                var userType = user.UserPrincipalName.GetUserType();
                if (userEntity == null && userType.Equals(UserType.Guest, StringComparison.OrdinalIgnoreCase))
                {
                    // Skip processing new Guest users.
                    return;
                }

                await this.userTypeService.UpdateUserTypeForExistingUserAsync(userEntity, userType);
                if (userEntity == null)
                {
                    userEntity = new UserDataEntity()
                    {
                        AadId = user.Id,
                        UserType = userType,
                    };
                }

                recipients.Add(userEntity.CreateInitialSentNotificationDataEntity(partitionKey: notificationId));
            }));

            return recipients;
        }
    }
}