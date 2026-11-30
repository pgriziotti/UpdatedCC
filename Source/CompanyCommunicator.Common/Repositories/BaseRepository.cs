// <copyright file="BaseRepository.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using global::Azure;
    using global::Azure.Data.Tables;
    using global::Azure.Identity;
    using Microsoft.Extensions.Logging;

    /// <summary>
    /// Base repository for the data stored in the Azure Table Storage.
    /// </summary>
    /// <typeparam name="T">Entity class type.</typeparam>
    public abstract class BaseRepository<T> : IRepository<T>
        where T : class, ITableEntity, new()
    {
        /// <summary>
        /// Maximum length of error and warning messages to save in the entity.
        /// This limit ensures that we don't hit the Azure table storage limits for the max size of the data
        /// in a column, and the total size of an entity.
        /// </summary>
        public const int MaxMessageLengthToSave = 1024;

        /// <summary>
        /// Azure table storage enforces a maximum of 100 entities per batch transaction.
        /// </summary>
        private const int MaxBatchSize = 100;

        private readonly string defaultPartitionKey;

        /// <summary>
        /// Initializes a new instance of the <see cref="BaseRepository{T}"/> class.
        /// </summary>
        /// <param name="logger">The logging service.</param>
        /// <param name="storageAccountConnectionString">The storage account connection string.</param>
        /// <param name="tableName">The name of the table in Azure Table Storage.</param>
        /// <param name="defaultPartitionKey">Default partition key value.</param>
        /// <param name="ensureTableExists">Flag to ensure the table is created if it doesn't exist.</param>
        /// <param name="useManagedIdentity">Flag to indicate whether to authenticate to Azure Table
        /// Storage using Azure Managed Identity instead of the storage account connection string/key.
        /// Required when the storage account has shared key access (account key) disabled.</param>
        /// <param name="storageAccountName">The storage account name. Only used when
        /// <paramref name="useManagedIdentity"/> is true, to build the table service endpoint URI.</param>
        public BaseRepository(
            ILogger logger,
            string storageAccountConnectionString,
            string tableName,
            string defaultPartitionKey,
            bool ensureTableExists,
            bool useManagedIdentity = false,
            string storageAccountName = null)
        {
            this.Logger = logger;

            this.Table = useManagedIdentity
                ? new TableClient(GetTableServiceUri(storageAccountName), tableName, new DefaultAzureCredential())
                : new TableClient(storageAccountConnectionString, tableName);

            this.defaultPartitionKey = defaultPartitionKey;

            if (ensureTableExists)
            {
                this.Table.CreateIfNotExists();
            }
        }

        /// <inheritdoc/>
        public TableClient Table { get; }

        /// <summary>
        /// Gets the logger service.
        /// </summary>
        protected ILogger Logger { get; }

        /// <inheritdoc/>
        public virtual async Task CreateOrUpdateAsync(T entity)
        {
            try
            {
                await this.Table.UpsertEntityAsync(entity, TableUpdateMode.Replace);
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, ex.Message);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task InsertOrMergeAsync(T entity)
        {
            try
            {
                await this.Table.UpsertEntityAsync(entity, TableUpdateMode.Merge);
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, ex.Message);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task DeleteAsync(T entity)
        {
            try
            {
                var partitionKey = entity.PartitionKey;
                var rowKey = entity.RowKey;
                entity = await this.GetAsync(partitionKey, rowKey);
                if (entity == null)
                {
                    throw new KeyNotFoundException(
                        $"Not found in table storage. PartitionKey = {partitionKey}, RowKey = {rowKey}");
                }

                await this.Table.DeleteEntityAsync(entity.PartitionKey, entity.RowKey, entity.ETag);
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, ex.Message);
                throw;
            }
        }

        /// <inheritdoc/>
        public virtual async Task<T> GetAsync(string partitionKey, string rowKey)
        {
            try
            {
                var response = await this.Table.GetEntityIfExistsAsync<T>(partitionKey, rowKey);
                return response.HasValue ? response.Value : null;
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, ex.Message);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<IEnumerable<T>> GetWithFilterAsync(string filter, string partition = null, int? count = null)
        {
            try
            {
                var partitionKeyFilter = this.GetPartitionKeyFilter(partition);
                var combinedFilter = this.CombineFilters(filter, partitionKeyFilter);
                var entities = await this.ExecuteQueryAsync(combinedFilter, count);
                return entities;
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, ex.Message);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<IEnumerable<T>> GetWithFilterWithoutPartitionAsync(string filter)
        {
            try
            {
                var entities = await this.ExecuteQueryAsync(filter);
                return entities;
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, ex.Message);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<IEnumerable<T>> GetAllAsync(string partition = null, int? count = null)
        {
            try
            {
                var partitionKeyFilter = this.GetPartitionKeyFilter(partition);
                var entities = await this.ExecuteQueryAsync(partitionKeyFilter, count);
                return entities;
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, ex.Message);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<(IEnumerable<T>, string)> GetPagedAsync(string partition = null, int? count = null, string token = null)
        {
            var partitionKeyFilter = this.GetPartitionKeyFilter(partition);

            var pages = this.Table.QueryAsync<T>(filter: partitionKeyFilter, maxPerPage: count).AsPages(token);
            await using var enumerator = pages.GetAsyncEnumerator();
            if (await enumerator.MoveNextAsync())
            {
                var page = enumerator.Current;
                return (page.Values, page.ContinuationToken);
            }

            return (Enumerable.Empty<T>(), null);
        }

        /// <inheritdoc/>
        public async Task<IEnumerable<T>> GetAllBetweenDateTimesAsync(DateTime startDateTime, DateTime endDateTime)
        {
            var filterByDate = TableQuery.CombineFilters(
                TableQuery.GenerateFilterConditionForDate(
                    "Timestamp", QueryComparisons.LessThanOrEqual, startDateTime), TableOperators.And,
                TableQuery.GenerateFilterConditionForDate(
                    "Timestamp", QueryComparisons.GreaterThanOrEqual, endDateTime));

            var entities = await this.ExecuteQueryAsync(filterByDate);

            return entities;
        }

        /// <inheritdoc/>
        public async IAsyncEnumerable<IEnumerable<T>> GetStreamsAsync(string partition = null, int? count = null)
        {
            var partitionKeyFilter = this.GetPartitionKeyFilter(partition);

            var pages = this.Table.QueryAsync<T>(filter: partitionKeyFilter, maxPerPage: count).AsPages();

            await foreach (var page in pages)
            {
                yield return page.Values;
            }
        }

        /// <inheritdoc/>
        public async Task BatchInsertOrMergeAsync(IEnumerable<T> entities)
        {
            try
            {
                var array = entities.ToArray();
                for (var i = 0; i <= array.Length / MaxBatchSize; i++)
                {
                    var lowerBound = i * MaxBatchSize;
                    var upperBound = Math.Min(lowerBound + (MaxBatchSize - 1), array.Length - 1);
                    if (lowerBound > upperBound)
                    {
                        break;
                    }

                    var batchOperations = new List<TableTransactionAction>();
                    for (var j = lowerBound; j <= upperBound; j++)
                    {
                        batchOperations.Add(new TableTransactionAction(TableTransactionActionType.UpsertMerge, array[j]));
                    }

                    await this.Table.SubmitTransactionAsync(batchOperations);
                }
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, ex.Message);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task BatchDeleteAsync(IEnumerable<T> entities)
        {
            var array = entities.ToArray();
            for (var i = 0; i <= array.Length / MaxBatchSize; i++)
            {
                var lowerBound = i * MaxBatchSize;
                var upperBound = Math.Min(lowerBound + (MaxBatchSize - 1), array.Length - 1);
                if (lowerBound > upperBound)
                {
                    break;
                }

                var batchOperations = new List<TableTransactionAction>();
                for (var j = lowerBound; j <= upperBound; j++)
                {
                    batchOperations.Add(new TableTransactionAction(TableTransactionActionType.Delete, array[j]));
                }

                await this.Table.SubmitTransactionAsync(batchOperations);
            }
        }

        /// <summary>
        /// Get a filter that filters in the entities matching the incoming row keys.
        /// </summary>
        /// <param name="rowKeys">Row keys.</param>
        /// <returns>A filter that filters in the entities matching the incoming row keys.</returns>
        protected string GetRowKeysFilter(IEnumerable<string> rowKeys)
        {
            try
            {
                var rowKeysFilter = string.Empty;
                foreach (var rowKey in rowKeys)
                {
                    var singleRowKeyFilter = TableQuery.GenerateFilterCondition(
                        nameof(ITableEntity.RowKey),
                        QueryComparisons.Equal,
                        rowKey);

                    if (string.IsNullOrWhiteSpace(rowKeysFilter))
                    {
                        rowKeysFilter = singleRowKeyFilter;
                    }
                    else
                    {
                        rowKeysFilter = TableQuery.CombineFilters(rowKeysFilter, TableOperators.Or, singleRowKeyFilter);
                    }
                }

                return rowKeysFilter;
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, ex.Message);
                throw;
            }
        }

        private static Uri GetTableServiceUri(string storageAccountName)
        {
            return new Uri(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "https://{0}.table.core.windows.net",
                storageAccountName));
        }

        private string CombineFilters(string filter1, string filter2)
        {
            if (string.IsNullOrWhiteSpace(filter1) && string.IsNullOrWhiteSpace(filter2))
            {
                return string.Empty;
            }
            else if (string.IsNullOrWhiteSpace(filter1))
            {
                return filter2;
            }
            else if (string.IsNullOrWhiteSpace(filter2))
            {
                return filter1;
            }

            return TableQuery.CombineFilters(filter1, TableOperators.And, filter2);
        }

        private string GetPartitionKeyFilter(string partition)
        {
            var filter = TableQuery.GenerateFilterCondition(
                nameof(ITableEntity.PartitionKey),
                QueryComparisons.Equal,
                string.IsNullOrWhiteSpace(partition) ? this.defaultPartitionKey : partition);
            return filter;
        }

        private async Task<IList<T>> ExecuteQueryAsync(
            string filter,
            int? count = null,
            CancellationToken ct = default)
        {
            try
            {
                var result = new List<T>();

                var pageable = this.Table.QueryAsync<T>(filter: filter, maxPerPage: count, cancellationToken: ct);

                await foreach (var page in pageable.AsPages().WithCancellation(ct))
                {
                    result.AddRange(page.Values);

                    if (ct.IsCancellationRequested || (count != null && result.Count >= count.Value))
                    {
                        break;
                    }
                }

                if (count != null && result.Count > count.Value)
                {
                    return result.Take(count.Value).ToList();
                }

                return result;
            }
            catch (RequestFailedException e)
            {
                Console.WriteLine(e.Message);
                throw;
            }
        }
    }
}
