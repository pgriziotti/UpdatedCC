// <copyright file="TableEntityBase.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories
{
    using System;
    using global::Azure;
    using global::Azure.Data.Tables;

    /// <summary>
    /// Base class for all table storage entities in this project, implementing the
    /// <see cref="ITableEntity"/> interface required by the Azure.Data.Tables SDK.
    /// This replaces the (now sealed) Azure.Data.Tables.TableEntity convenience class
    /// used by the legacy Microsoft.Azure.Cosmos.Table SDK, which was not sealed and
    /// could be subclassed directly. The property names/shapes here are identical to
    /// the ones the legacy base class exposed, to preserve existing serialized entity
    /// shapes in storage.
    /// </summary>
    public abstract class TableEntityBase : ITableEntity
    {
        /// <inheritdoc/>
        public string PartitionKey { get; set; }

        /// <inheritdoc/>
        public string RowKey { get; set; }

        /// <inheritdoc/>
        public DateTimeOffset? Timestamp { get; set; }

        /// <inheritdoc/>
        public ETag ETag { get; set; }
    }
}
