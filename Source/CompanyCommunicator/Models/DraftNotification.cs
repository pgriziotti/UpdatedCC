// <copyright file="DraftNotification.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Models
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Microsoft.Extensions.Localization;
    using Microsoft.Teams.Apps.CompanyCommunicator.Common.Resources;

    /// <summary>
    /// Draft notification model class.
    /// </summary>
    public class DraftNotification : BaseNotification
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DraftNotification"/> class.
        /// </summary>
        public DraftNotification()
        {
            this.Teams = new List<string>();
            this.Rosters = new List<string>();
        }

        /// <summary>
        /// Gets or sets Teams audience id collection.
        /// </summary>
        public IEnumerable<string> Teams { get; set; }

        /// <summary>
        /// Gets or sets Rosters audience id collection.
        /// </summary>
        public IEnumerable<string> Rosters { get; set; }

        /// <summary>
        /// Gets or sets Groups audience id collection.
        /// </summary>
        public IEnumerable<string> Groups { get; set; }

        /// <summary>
        /// Gets or sets csvusers JSON string.
        /// </summary>
        public string CsvUsers { get; set; }

        /// <summary>
        /// Gets or sets CsvFile value.
        /// </summary>
        public string CsvFile { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether a notification should be sent to all the users.
        /// </summary>
        public bool AllUsers { get; set; }

        /// <summary>
        /// Gets or sets ScheduledDate value.
        /// </summary>
        public DateTime? ScheduledDate { get; set; }

        /// <summary>
        /// Gets or sets TrackingUrl value.
        /// </summary>
        public string TrackingUrl { get; set; }

        /// <summary>
        /// Validates a draft notification.
        /// Teams and Rosters property should not contain more than the maximum number of items defined in the app settings.
        /// </summary>
        /// <param name="localizer">The string localizer service.</param>
        /// <param name="errorMessage">It returns the error message found by the method to the callers.</param>
        /// <param name="maxSelectedTeamNum">The maximum number of supported teams that can receive a message.</param>
        /// <param name="enableSendToTeams">Whether the "Send to the General channel of specific teams" audience option is enabled. Defaults to true.</param>
        /// <param name="enableSendToRosters">Whether the "Send in chat to members of the following teams" audience option is enabled. Defaults to true.</param>
        /// <param name="enableSendToAllUsers">Whether the "Send in chat to everyone" audience option is enabled. Defaults to true.</param>
        /// <param name="enableSendToGroups">Whether the "Send in chat to members of groups" audience option is enabled. Defaults to true.</param>
        /// <param name="enableSendToCsv">Whether the "Send in chat to a CSV list of users" audience option is enabled. Defaults to true.</param>
        /// <returns>A flag indicates if a draft notification is valid or not.</returns>
        public bool Validate(
            IStringLocalizer<Strings> localizer,
            out string errorMessage,
            int maxSelectedTeamNum,
            bool enableSendToTeams = true,
            bool enableSendToRosters = true,
            bool enableSendToAllUsers = true,
            bool enableSendToGroups = true,
            bool enableSendToCsv = true)
        {
            var stringBuilder = new StringBuilder();

            var teams = this.Teams.ToList();
            if (teams.Count > maxSelectedTeamNum)
            {
                var format = localizer.GetString("NumberOfTeamsExceededLimitWarningFormat");
                stringBuilder.AppendFormat(format, teams.Count, maxSelectedTeamNum);
                stringBuilder.AppendLine();
            }

            if (!enableSendToTeams && teams.Count > 0)
            {
                stringBuilder.AppendLine(localizer.GetString("AudienceTeamsDisabledError"));
            }

            var rosters = this.Rosters.ToList();
            if (rosters.Count > maxSelectedTeamNum)
            {
                var format = localizer.GetString("NumberOfRostersExceededLimitWarningFormat");
                stringBuilder.AppendFormat(format, rosters.Count, maxSelectedTeamNum);
                stringBuilder.AppendLine();
            }

            if (!enableSendToRosters && rosters.Count > 0)
            {
                stringBuilder.AppendLine(localizer.GetString("AudienceRostersDisabledError"));
            }

            var groups = this.Groups.ToList();
            if (groups.Count > maxSelectedTeamNum)
            {
                var format = localizer.GetString("NumberOfGroupsExceededLimitWarningFormat");
                stringBuilder.AppendFormat(format, groups.Count, maxSelectedTeamNum);
                stringBuilder.AppendLine();
            }

            if (!enableSendToGroups && groups.Count > 0)
            {
                stringBuilder.AppendLine(localizer.GetString("AudienceGroupsDisabledError"));
            }

            if (!enableSendToAllUsers && this.AllUsers)
            {
                stringBuilder.AppendLine(localizer.GetString("AudienceAllUsersDisabledError"));
            }

            if (!enableSendToCsv && !string.IsNullOrWhiteSpace(this.CsvUsers))
            {
                stringBuilder.AppendLine(localizer.GetString("AudienceCsvDisabledError"));
            }

            errorMessage = stringBuilder.ToString();
            return stringBuilder.Length == 0;
        }
    }
}
