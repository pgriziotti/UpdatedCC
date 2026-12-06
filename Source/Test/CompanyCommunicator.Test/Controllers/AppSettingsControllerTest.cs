// <copyright file="AppSettingsControllerTest.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Test.Controllers
{
    using System;
    using FluentAssertions;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.Extensions.Options;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Services.CommonBot;
    using Microsoft.Teams.Apps.CompanyCommunicator.Models;
    using Microsoft.Teams.Apps.DIConnect.Controllers;
    using Moq;
    using Xunit;

    /// <summary>
    /// AppSettingsController test class, focused on the new selective feature-flag settings
    /// (EnableSendToTeams/EnableSendToRosters/EnableSendToAllUsers/EnableSendToGroups/EnableSendToCsv/EnableExportReport).
    /// </summary>
    public class AppSettingsControllerTest
    {
        private readonly Mock<IOptions<BotOptions>> userAppOptions = new Mock<IOptions<BotOptions>>();

        /// <summary>
        /// Constructor test for null parameter.
        /// </summary>
        [Fact]
        public void CreateInstance_NullParameter_ThrowsArgumentNullException()
        {
            // Arrange
            Action action = () => new AppSettingsController(null /*userAppOptions*/);

            // Act and Assert.
            action.Should().Throw<ArgumentNullException>();
        }

        /// <summary>
        /// Test case to verify that when no feature flags are configured (default BotOptions,
        /// matching an installation that predates these settings), GetAppSettings returns all
        /// of them enabled - the backward-compatibility guarantee.
        /// </summary>
        [Fact]
        public void GetAppSettings_DefaultBotOptions_AllFeatureFlagsAreEnabled()
        {
            // Arrange
            this.userAppOptions.Setup(x => x.Value).Returns(new BotOptions());
            var controller = new AppSettingsController(this.userAppOptions.Object);

            // Act
            var result = controller.GetAppSettings() as OkObjectResult;
            var response = result?.Value as AppConfigurations;

            // Assert
            response.Should().NotBeNull();
            response.EnableSendToTeams.Should().BeTrue();
            response.EnableSendToRosters.Should().BeTrue();
            response.EnableSendToAllUsers.Should().BeTrue();
            response.EnableSendToGroups.Should().BeTrue();
            response.EnableSendToCsv.Should().BeTrue();
            response.EnableExportReport.Should().BeTrue();
        }

        /// <summary>
        /// Test case to verify that GetAppSettings faithfully passes through explicitly
        /// disabled feature flags.
        /// </summary>
        [Fact]
        public void GetAppSettings_SomeFeatureFlagsDisabled_ReturnsConfiguredValues()
        {
            // Arrange
            this.userAppOptions.Setup(x => x.Value).Returns(new BotOptions()
            {
                EnableSendToTeams = false,
                EnableSendToAllUsers = false,
                EnableExportReport = false,
            });
            var controller = new AppSettingsController(this.userAppOptions.Object);

            // Act
            var result = controller.GetAppSettings() as OkObjectResult;
            var response = result?.Value as AppConfigurations;

            // Assert
            response.Should().NotBeNull();
            response.EnableSendToTeams.Should().BeFalse();
            response.EnableSendToAllUsers.Should().BeFalse();
            response.EnableExportReport.Should().BeFalse();
            response.EnableSendToRosters.Should().BeTrue();
            response.EnableSendToGroups.Should().BeTrue();
            response.EnableSendToCsv.Should().BeTrue();
        }
    }
}
