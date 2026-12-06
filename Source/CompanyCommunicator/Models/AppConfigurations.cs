// <copyright file="AppConfigurations.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Models
{
    /// <summary>
    /// Application configuration data model class.
    /// </summary>
    public class AppConfigurations
    {
        /// <summary>
        /// Gets or sets the Microsoft app ID for the bot.
        /// </summary>
        public string AppId { get; set; }

        /// <summary>
        /// Gets or sets application TargetingEnabled.
        /// </summary>
        public string TargetingEnabled { get; set; }

        /// <summary>
        /// Gets or sets application MasterAdminUpns.
        /// </summary>
        public string MasterAdminUpns { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether gets or sets application ImageUploadBlobStorage.
        /// </summary>
        public bool ImageUploadBlobStorage { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether gets or sets a value indicating if the tracking is disabled for CC.
        /// </summary>
        public bool DisableReadTracking { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the "Send to the General channel of specific teams" audience
        /// option is enabled.
        /// </summary>
        public bool EnableSendToTeams { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the "Send in chat to members of the following teams" audience
        /// option is enabled.
        /// </summary>
        public bool EnableSendToRosters { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the "Send in chat to everyone" audience option is enabled.
        /// </summary>
        public bool EnableSendToAllUsers { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the "Send in chat to members of M365/Distribution/Security
        /// groups" audience option is enabled.
        /// </summary>
        public bool EnableSendToGroups { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the "Send in chat to a list of users provided in a CSV file"
        /// audience option is enabled.
        /// </summary>
        public bool EnableSendToCsv { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the "Export detailed results" feature is enabled.
        /// </summary>
        public bool EnableExportReport { get; set; }
    }
}