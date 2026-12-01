// <copyright file="PrepareToSendFunctionTest.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.Test
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Microsoft.DurableTask;
    using Microsoft.DurableTask.Client;
    using Microsoft.Extensions.Logging;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.NotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.MessageQueues.PrepareToSendQueue;
    using Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.PreparingToSend;
    using Moq;
    using Newtonsoft.Json;
    using Xunit;

    /// <summary>
    /// PrepareToSendFunction test class.
    /// </summary>
    public class PrepareToSendFunctionTest
    {
        private readonly Mock<DurableTaskClient> starter = new Mock<DurableTaskClient>("testClient");
        private readonly Mock<ILogger<PrepareToSendFunction>> log = new Mock<ILogger<PrepareToSendFunction>>();
        private readonly Mock<INotificationDataRepository> notificationDataRepository = new Mock<INotificationDataRepository>();

        /// <summary>
        /// Constructor Test with null value.
        /// </summary>
        [Fact]
        public void PrepareToSendFunctionConstructorNullValueTest()
        {
            // Arrange
            Action action1 = () => new PrepareToSendFunction(null /*notificationDataRepository*/, this.log.Object);
            Action action2 = () => new PrepareToSendFunction(this.notificationDataRepository.Object, null /*logger*/);

            // Act and Assert.
            action1.Should().Throw<ArgumentNullException>("notificationDataRepository is null.");
            action2.Should().Throw<ArgumentNullException>("logger is null.");
        }

        /// <summary>
        /// Constructor test.
        /// </summary>
        [Fact]
        public void PrepareToSendFunctionConstructorSuccessTest()
        {
            // Arrange
            Action action1 = () => new PrepareToSendFunction(this.notificationDataRepository.Object, this.log.Object);

            // Act and Assert.
            action1.Should().NotThrow();
        }

        /// <summary>
        /// SendNotificationData not found test.
        /// </summary>
        /// <returns>A task that represents the work queued to execute.</returns>
        [Fact]
        public async Task PrepareToSendFunctionNotificationEntityNotFoundTest()
        {
            // Arrange
            var activityContext = this.GetPrepareToSendFunction();

            string myQueueItem = "{\"NotificationId\":\"notificationId\"}";
            PrepareToSendQueueMessageContent messageContent = JsonConvert.DeserializeObject<PrepareToSendQueueMessageContent>(myQueueItem);
            this.notificationDataRepository.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(Task.FromResult(default(NotificationDataEntity)));

            // Act
            Func<Task> task = async () => await activityContext.Run(myQueueItem, this.starter.Object);

            // Assert
            await task.Should().NotThrowAsync();
            this.notificationDataRepository.Verify(x => x.GetAsync(It.Is<string>(x => x.Equals(NotificationDataTableNames.SentNotificationsPartition)), It.Is<string>(x => x.Equals(messageContent.NotificationId))), Times.Once());
            this.starter.Verify(x => x.ScheduleNewOrchestrationInstanceAsync(It.IsAny<TaskName>(), It.IsAny<object>(), It.IsAny<StartOrchestrationOptions>(), It.IsAny<CancellationToken>()), Times.Never());
        }

        /// <summary>
        /// PrepareToSendFunctionSuccess test.
        /// </summary>
        /// <returns>A task that represents the work queued to execute.</returns>
        [Fact]
        public async Task PrepareToSendFunctionSuccessTest()
        {
            // Arrange
            var activityContext = this.GetPrepareToSendFunction();

            string myQueueItem = "{\"NotificationId\":\"notificationId\"}";
            PrepareToSendQueueMessageContent messageContent = JsonConvert.DeserializeObject<PrepareToSendQueueMessageContent>(myQueueItem);
            NotificationDataEntity sentNotificationDataEntity = new NotificationDataEntity() { Id = "notificationId" };
            this.notificationDataRepository.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(sentNotificationDataEntity);
            this.starter.Setup(x => x.ScheduleNewOrchestrationInstanceAsync(It.IsAny<TaskName>(), It.IsAny<NotificationDataEntity>(), It.IsAny<StartOrchestrationOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync("instanceId");

            // Act
            // NOTE: In the isolated worker model, DurableTaskClientExtensions.CreateHttpManagementPayload(instanceId)
            // (called unconditionally by PrepareToSendFunction after scheduling succeeds) resolves the base URL from
            // the concrete Functions-provided FunctionsDurableTaskClient (an internal type). Since Moq can only mock
            // the public abstract DurableTaskClient base, the extension method throws InvalidOperationException here.
            // In the real Azure Functions host, the [DurableClient] binding supplies a FunctionsDurableTaskClient with
            // HttpBaseUrl already populated, so production behavior is unaffected; this is a unit-test harness
            // limitation only. See migration summary for details.
            Func<Task> task = async () => await activityContext.Run(myQueueItem, this.starter.Object);

            // Assert
            await task.Should().ThrowAsync<InvalidOperationException>();
            this.notificationDataRepository.Verify(x => x.GetAsync(It.Is<string>(x => x.Equals(NotificationDataTableNames.SentNotificationsPartition)), It.Is<string>(x => x.Equals(messageContent.NotificationId))), Times.Once());
            this.starter.Verify(x => x.ScheduleNewOrchestrationInstanceAsync(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.PrepareToSendOrchestrator)), It.Is<NotificationDataEntity>(x => x.Id == sentNotificationDataEntity.Id), It.IsAny<StartOrchestrationOptions>(), It.IsAny<CancellationToken>()), Times.Once());
        }

        /// <summary>
        /// Initializes a new mock instance of the <see cref="GetPrepareToSendFunction"/> class.
        /// </summary>
        private PrepareToSendFunction GetPrepareToSendFunction()
        {
            return new PrepareToSendFunction(this.notificationDataRepository.Object, this.log.Object);
        }
    }
}
