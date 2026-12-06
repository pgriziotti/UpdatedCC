// <copyright file="DraftNotificationTest.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Test.Models
{
    using System.Collections.Generic;
    using FluentAssertions;
    using Microsoft.Extensions.Localization;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Resources;
    using Microsoft.Teams.Apps.CompanyCommunicator.Models;
    using Moq;
    using Xunit;

    /// <summary>
    /// DraftNotification model test class, focused on the audience-selection feature flags
    /// (EnableSendToTeams/EnableSendToRosters/EnableSendToAllUsers/EnableSendToGroups/EnableSendToCsv).
    /// </summary>
    public class DraftNotificationTest
    {
        private readonly Mock<IStringLocalizer<Strings>> localizer = new Mock<IStringLocalizer<Strings>>();

        /// <summary>
        /// When all audience feature flags are left at their default (true), a notification using
        /// any audience channel should validate successfully - this is the backward-compatibility
        /// guarantee for installations that don't set these new settings at all.
        /// </summary>
        [Fact]
        public void Validate_AllFlagsDefaultToTrue_NotificationUsingAnyChannelIsValid()
        {
            // Arrange
            var notification = new DraftNotification()
            {
                Teams = new List<string>() { "team1" },
                Rosters = new List<string>() { "roster1" },
                Groups = new List<string>() { "group1" },
                CsvUsers = "[{\"Upn\":\"user@contoso.com\"}]",
                AllUsers = true,
            };

            // Act
            var isValid = notification.Validate(this.localizer.Object, out string errorMessage, maxSelectedTeamNum: 20);

            // Assert
            isValid.Should().BeTrue();
            errorMessage.Should().BeEmpty();
        }

        /// <summary>
        /// When EnableSendToTeams is false, a notification with Teams selected should be rejected.
        /// </summary>
        [Fact]
        public void Validate_EnableSendToTeamsFalse_NotificationWithTeamsIsInvalid()
        {
            // Arrange
            this.SetupLocalizedString("AudienceTeamsDisabledError");
            var notification = new DraftNotification() { Teams = new List<string>() { "team1" }, Groups = new List<string>() };

            // Act
            var isValid = notification.Validate(this.localizer.Object, out string errorMessage, maxSelectedTeamNum: 20, enableSendToTeams: false);

            // Assert
            isValid.Should().BeFalse();
            errorMessage.Should().Contain("AudienceTeamsDisabledError");
        }

        /// <summary>
        /// When EnableSendToTeams is false but no Teams are selected, the notification should still be valid.
        /// </summary>
        [Fact]
        public void Validate_EnableSendToTeamsFalseButNoTeamsSelected_NotificationIsValid()
        {
            // Arrange
            var notification = new DraftNotification() { Teams = new List<string>(), Groups = new List<string>() };

            // Act
            var isValid = notification.Validate(this.localizer.Object, out string errorMessage, maxSelectedTeamNum: 20, enableSendToTeams: false);

            // Assert
            isValid.Should().BeTrue();
        }

        /// <summary>
        /// When EnableSendToRosters is false, a notification with Rosters selected should be rejected.
        /// </summary>
        [Fact]
        public void Validate_EnableSendToRostersFalse_NotificationWithRostersIsInvalid()
        {
            // Arrange
            this.SetupLocalizedString("AudienceRostersDisabledError");
            var notification = new DraftNotification() { Rosters = new List<string>() { "roster1" }, Groups = new List<string>() };

            // Act
            var isValid = notification.Validate(this.localizer.Object, out string errorMessage, maxSelectedTeamNum: 20, enableSendToRosters: false);

            // Assert
            isValid.Should().BeFalse();
            errorMessage.Should().Contain("AudienceRostersDisabledError");
        }

        /// <summary>
        /// When EnableSendToAllUsers is false, a notification targeting all users should be rejected.
        /// </summary>
        [Fact]
        public void Validate_EnableSendToAllUsersFalse_NotificationWithAllUsersIsInvalid()
        {
            // Arrange
            this.SetupLocalizedString("AudienceAllUsersDisabledError");
            var notification = new DraftNotification() { Groups = new List<string>(), AllUsers = true };

            // Act
            var isValid = notification.Validate(this.localizer.Object, out string errorMessage, maxSelectedTeamNum: 20, enableSendToAllUsers: false);

            // Assert
            isValid.Should().BeFalse();
            errorMessage.Should().Contain("AudienceAllUsersDisabledError");
        }

        /// <summary>
        /// When EnableSendToGroups is false, a notification with Groups selected should be rejected.
        /// </summary>
        [Fact]
        public void Validate_EnableSendToGroupsFalse_NotificationWithGroupsIsInvalid()
        {
            // Arrange
            this.SetupLocalizedString("AudienceGroupsDisabledError");
            var notification = new DraftNotification() { Groups = new List<string>() { "group1" } };

            // Act
            var isValid = notification.Validate(this.localizer.Object, out string errorMessage, maxSelectedTeamNum: 20, enableSendToGroups: false);

            // Assert
            isValid.Should().BeFalse();
            errorMessage.Should().Contain("AudienceGroupsDisabledError");
        }

        /// <summary>
        /// When EnableSendToCsv is false, a notification with a CSV user list should be rejected.
        /// </summary>
        [Fact]
        public void Validate_EnableSendToCsvFalse_NotificationWithCsvUsersIsInvalid()
        {
            // Arrange
            this.SetupLocalizedString("AudienceCsvDisabledError");
            var notification = new DraftNotification() { Groups = new List<string>(), CsvUsers = "[{\"Upn\":\"user@contoso.com\"}]" };

            // Act
            var isValid = notification.Validate(this.localizer.Object, out string errorMessage, maxSelectedTeamNum: 20, enableSendToCsv: false);

            // Assert
            isValid.Should().BeFalse();
            errorMessage.Should().Contain("AudienceCsvDisabledError");
        }

        private void SetupLocalizedString(string key)
        {
            var localizedString = new LocalizedString(key, key);
            this.localizer.Setup(_ => _[key]).Returns(localizedString);
        }
    }
}
