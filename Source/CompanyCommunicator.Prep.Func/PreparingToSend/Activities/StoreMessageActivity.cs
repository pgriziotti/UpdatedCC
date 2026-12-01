// <copyright file="StoreMessageActivity.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.PreparingToSend
{
    using System;
    using System.Threading.Tasks;
    using Microsoft.Azure.Functions.Worker;
    using Microsoft.Extensions.Caching.Memory;
    using Microsoft.Extensions.Logging;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.NotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.AdaptiveCard;

    /// <summary>
    /// Stores the message in sending notification data table.
    /// </summary>
    public class StoreMessageActivity
    {
        private static readonly string CachePrefixImage = "image_";
        private readonly ISendingNotificationDataRepository sendingNotificationDataRepository;
        private readonly AdaptiveCardCreator adaptiveCardCreator;
        private readonly IMemoryCache memoryCache;
        private readonly ILogger<StoreMessageActivity> logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="StoreMessageActivity"/> class.
        /// </summary>
        /// <param name="notificationRepo">Sending notification data repository.</param>
        /// <param name="cardCreator">The adaptive card creator.</param>
        /// <param name="memoryCache">The memory cache.</param>
        /// <param name="logger">Logger. Isolated worker functions do not reliably support binding
        /// ILogger as an ActivityTrigger method parameter, so it is obtained via constructor
        /// injection instead (see SendFunction for the same pattern).</param>
        public StoreMessageActivity(
            ISendingNotificationDataRepository notificationRepo,
            AdaptiveCardCreator cardCreator,
            IMemoryCache memoryCache,
            ILogger<StoreMessageActivity> logger)
        {
            this.sendingNotificationDataRepository = notificationRepo ?? throw new ArgumentNullException(nameof(notificationRepo));
            this.adaptiveCardCreator = cardCreator ?? throw new ArgumentNullException(nameof(cardCreator));
            this.memoryCache = memoryCache ?? throw new ArgumentNullException(nameof(memoryCache));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Stores the message in sending notification data table.
        /// </summary>
        /// <param name="notification">A notification to be sent to recipients.</param>
        /// <returns>A task that represents the work queued to execute.</returns>
        [Function(FunctionNames.StoreMessageActivity)]
        public async Task RunAsync(
            [ActivityTrigger] NotificationDataEntity notification)
        {
            if (notification == null)
            {
                throw new ArgumentNullException(nameof(notification));
            }

            // In case we have blob name instead of URL to public image.
            if (!string.IsNullOrEmpty(notification.ImageBase64BlobName)
                && notification.ImageLink.StartsWith(Constants.ImageBase64Format))
            {
                var cacheKeySentImage = CachePrefixImage + notification.Id;
                bool isCacheEntryExists = this.memoryCache.TryGetValue(cacheKeySentImage, out string imageLink);

                if (!isCacheEntryExists)
                {
                    imageLink = await this.sendingNotificationDataRepository.GetImageAsync(notification.ImageBase64BlobName);
                    this.memoryCache.Set(cacheKeySentImage, imageLink, TimeSpan.FromHours(Constants.CacheDurationInHours));

                    this.logger.LogInformation($"Successfully cached the image." +
                                    $"\nNotificationId Id: {notification.Id}");
                }

                notification.ImageLink += imageLink;

            }

            var serializedContent = this.adaptiveCardCreator.CreateAdaptiveCard(notification).ToJson();

            // Save Adaptive Card with data uri into blob storage. Blob name = notification.Id.
            await this.sendingNotificationDataRepository.SaveAdaptiveCardAsync(notification.Id, serializedContent);

            var sendingNotification = new SendingNotificationDataEntity
            {
                PartitionKey = NotificationDataTableNames.SendingNotificationsPartition,
                RowKey = notification.RowKey,
                NotificationId = notification.Id,
                Content = notification.Id,
            };

            await this.sendingNotificationDataRepository.CreateOrUpdateAsync(sendingNotification);
        }
    }
}
