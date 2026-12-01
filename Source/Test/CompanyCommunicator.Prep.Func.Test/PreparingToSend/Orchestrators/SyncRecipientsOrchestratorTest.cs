// <copyright file="SyncRecipientsOrchestratorTest.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.Test.PreparingToSend.Orchestrators
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Microsoft.DurableTask;
    using Microsoft.Extensions.Logging;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories.NotificationData;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.Recipients;
    using Microsoft.Teams.Apps.CompanyCommunicator.Prep.Func.PreparingToSend;
    using Moq;
    using Xunit;

    /// <summary>
    /// SyncRecipientsOrchestrator test class.
    /// </summary>
    public class SyncRecipientsOrchestratorTest
    {
        private readonly Mock<TaskOrchestrationContext> mockContext = new Mock<TaskOrchestrationContext>();
        private readonly Mock<ILogger> mockLogger = new Mock<ILogger>();

        /// <summary>
        /// Initializes a new instance of the <see cref="SyncRecipientsOrchestratorTest"/> class.
        /// </summary>
        public SyncRecipientsOrchestratorTest()
        {
            this.mockContext
                .Setup(x => x.CreateReplaySafeLogger(It.IsAny<string>()))
                .Returns(this.mockLogger.Object);
        }

        /// <summary>
        /// Syncs all set of recipients to repository.
        /// </summary>
        /// <returns><see cref="Task"/> representing the asynchronous operation.</returns>
        [Fact]
        public async Task SyncRecipientsOrchestratorGetAllUsersTest()
        {
            // Arrange
            NotificationDataEntity notificationDataEntity = new NotificationDataEntity()
            {
                Id = "notificationId",
                AllUsers = true,
            };
            var recipientsInfo = new RecipientsInfo(notificationDataEntity.Id)
            {
                HasRecipientsPendingInstallation = true,
            };
            recipientsInfo.BatchKeys.Add("batchKey");

            this.mockContext
                .Setup(x => x.GetInput<NotificationDataEntity>())
                .Returns(notificationDataEntity);
            this.mockContext
                .Setup(x => x.CallActivityAsync(It.IsAny<TaskName>(), It.IsAny<object>(), It.IsAny<TaskOptions>()))
                .Returns(Task.CompletedTask);
            this.mockContext
                .Setup(x => x.CallActivityAsync<RecipientsInfo>(It.IsAny<TaskName>(), It.IsAny<NotificationDataEntity>(), It.IsAny<TaskOptions>()))
                .ReturnsAsync(recipientsInfo);

            // Act
            Func<Task> task = async () => await SyncRecipientsOrchestrator.RunOrchestrator(this.mockContext.Object);

            // Assert
            await task.Should().NotThrowAsync<ArgumentException>();
            this.mockContext.Verify(x => x.CallActivityAsync<RecipientsInfo>(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.SyncAllUsersActivity)), It.Is<NotificationDataEntity>(x => x.AllUsers), It.IsAny<TaskOptions>()), Times.Once); // All Users flag is true
            this.mockContext.Verify(x => x.CallActivityAsync(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.UpdateNotificationStatusActivity)), It.IsAny<object>(), It.IsAny<TaskOptions>()), Times.Once);
        }

        /// <summary>
        /// Syncs Members of specific teams to repository.
        /// </summary>
        /// <returns><see cref="Task"/> representing the asynchronous operation.</returns>
        [Fact]
        public async Task SyncRecipientsOrchestratorGetMembersOfSpecifictTeamTest()
        {
            // Arrange
            NotificationDataEntity notificationDataEntity = new NotificationDataEntity()
            {
                Id = "notificationId",
                AllUsers = false,
                Rosters = new List<string>() { "roaster", "roaster1" },
            };
            var recipientsInfo = new RecipientsInfo(notificationDataEntity.Id)
            {
                HasRecipientsPendingInstallation = false,
            };
            recipientsInfo.BatchKeys.Add("batchKey");

            this.mockContext
                .Setup(x => x.GetInput<NotificationDataEntity>())
                .Returns(notificationDataEntity);
            this.mockContext
                .Setup(x => x.CallActivityAsync(It.IsAny<TaskName>(), It.IsAny<object>(), It.IsAny<TaskOptions>()))
                .Returns(Task.CompletedTask);
            this.mockContext
                .Setup(x => x.CallActivityAsync<RecipientsInfo>(It.IsAny<TaskName>(), It.IsAny<string>(), It.IsAny<TaskOptions>()))
                .ReturnsAsync(recipientsInfo);

            // Act
            Func<Task> task = async () => await SyncRecipientsOrchestrator.RunOrchestrator(this.mockContext.Object);

            // Assert
            await task.Should().NotThrowAsync<ArgumentException>();
            this.mockContext
                .Verify(x => x.CallActivityAsync(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.SyncTeamMembersActivity)), It.IsAny<object>(), It.IsAny<TaskOptions>()), Times.Exactly(notificationDataEntity.Rosters.Count()));
            this.mockContext
                .Verify(x => x.CallActivityAsync<RecipientsInfo>(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.BatchRecipientsActivity)), It.IsAny<string>(), It.IsAny<TaskOptions>()), Times.Once);
            this.mockContext.Verify(x => x.CallActivityAsync(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.UpdateNotificationStatusActivity)), It.IsAny<object>(), It.IsAny<TaskOptions>()), Times.Once);
        }

        /// <summary>
        /// Syncs Members of M365 groups, DG or SG to repository.
        /// </summary>
        /// <returns><see cref="Task"/> representing the asynchronous operation.</returns>
        [Fact]
        public async Task SyncRecipientsOrchestratorGetMembersOfGroupsTest()
        {
            // Arrange
            NotificationDataEntity notificationDataEntity = new NotificationDataEntity()
            {
                Id = "notificationId",
                AllUsers = false,
                Rosters = new List<string>(),
                Groups = new List<string>() { "Group1", "Group2" },
            };
            var recipientsInfo = new RecipientsInfo(notificationDataEntity.Id)
            {
                HasRecipientsPendingInstallation = false,
            };
            recipientsInfo.BatchKeys.Add("batchKey");

            this.mockContext
                .Setup(x => x.GetInput<NotificationDataEntity>())
                .Returns(notificationDataEntity);
            this.mockContext
                .Setup(x => x.CallActivityAsync(It.IsAny<TaskName>(), It.IsAny<object>(), It.IsAny<TaskOptions>()))
                .Returns(Task.CompletedTask);
            this.mockContext
                .Setup(x => x.CallActivityAsync<RecipientsInfo>(It.IsAny<TaskName>(), It.IsAny<string>(), It.IsAny<TaskOptions>()))
                .ReturnsAsync(recipientsInfo);

            // Act
            Func<Task> task = async () => await SyncRecipientsOrchestrator.RunOrchestrator(this.mockContext.Object);

            // Assert
            await task.Should().NotThrowAsync<ArgumentException>();
            this.mockContext
                .Verify(x => x.CallActivityAsync(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.SyncGroupMembersActivity)), It.IsAny<object>(), It.IsAny<TaskOptions>()), Times.Exactly(notificationDataEntity.Groups.Count()));
            this.mockContext
               .Verify(x => x.CallActivityAsync<RecipientsInfo>(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.BatchRecipientsActivity)), It.IsAny<string>(), It.IsAny<TaskOptions>()), Times.Once);
            this.mockContext.Verify(x => x.CallActivityAsync(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.UpdateNotificationStatusActivity)), It.IsAny<object>(), It.IsAny<TaskOptions>()), Times.Once);
        }

        /// <summary>
        /// Syncs Members of general channel to repository.
        /// </summary>
        /// <returns><see cref="Task"/> representing the asynchronous operation.</returns>
        [Fact]
        public async Task SyncRecipientsOrchestratorGetMembersOfGeneralChannelTest()
        {
            // Arrange
            NotificationDataEntity notificationDataEntity = new NotificationDataEntity()
            {
                Id = "notificationId",
                AllUsers = false,
                Rosters = new List<string>(),
                Groups = new List<string>(),
                Teams = new List<string>() { "TestTeamChannel" },
            };

            this.mockContext
                .Setup(x => x.GetInput<NotificationDataEntity>())
                .Returns(notificationDataEntity);
            this.mockContext
                .Setup(x => x.CallActivityAsync(It.IsAny<TaskName>(), It.IsAny<object>(), It.IsAny<TaskOptions>()))
                .Returns(Task.CompletedTask);

            // Act
            Func<Task> task = async () => await SyncRecipientsOrchestrator.RunOrchestrator(this.mockContext.Object);

            // Assert
            await task.Should().NotThrowAsync<ArgumentException>();
            this.mockContext
                .Verify(x => x.CallActivityAsync<RecipientsInfo>(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.SyncTeamsActivity)), It.IsAny<object>(), It.IsAny<TaskOptions>()), Times.Exactly(1));
            this.mockContext.Verify(x => x.CallActivityAsync(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.UpdateNotificationStatusActivity)), It.IsAny<object>(), It.IsAny<TaskOptions>()), Times.Once);
        }

        /// <summary>
        /// Sync recipients for invalid Audience.
        /// </summary>
        /// <returns><see cref="Task"/> representing the asynchronous operation.</returns>
        [Fact]
        public async Task SyncRecipientsOrchestratorForInvalidAudienceSelectionTest()
        {
            // Arrange
            NotificationDataEntity notificationDataEntity = new NotificationDataEntity()
            {
                Id = "notificationId",
                AllUsers = false,
                Rosters = new List<string>(),
                Groups = new List<string>(),
                Teams = new List<string>(),
                CsvUsers = string.Empty,
            };

            this.mockContext.Setup(x => x.GetInput<NotificationDataEntity>()).Returns(notificationDataEntity);
            this.mockContext.Setup(x => x.CallActivityAsync(It.IsAny<TaskName>(), It.IsAny<object>(), It.IsAny<TaskOptions>()))
                .Returns(Task.CompletedTask);

            // Act
            Func<Task> task = async () => await SyncRecipientsOrchestrator.RunOrchestrator(this.mockContext.Object);

            // Assert
            await task.Should().ThrowAsync<ArgumentException>($"Invalid audience select for notification id: {notificationDataEntity.Id}");
            this.mockContext.Verify(x => x.CallActivityAsync(It.Is<TaskName>(x => x.Name.Equals(FunctionNames.UpdateNotificationStatusActivity)), It.IsAny<object>(), It.IsAny<TaskOptions>()), Times.Once);
        }
    }
}
