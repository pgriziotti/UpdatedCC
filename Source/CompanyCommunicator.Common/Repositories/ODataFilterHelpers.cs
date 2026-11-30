// <copyright file="ODataFilterHelpers.cs" company="Microsoft">
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// </copyright>

namespace Microsoft.Teams.Apps.CompanyCommunicator.Common.Repositories
{
    using System;
    using System.Globalization;

    /// <summary>
    /// OData comparison operators matching the constants previously exposed by
    /// Microsoft.Azure.Cosmos.Table.QueryComparisons. The Azure Table Storage REST API's OData
    /// filter syntax did not change when moving to the Azure.Data.Tables SDK, so these string
    /// values are unchanged from the legacy SDK.
    /// </summary>
    public static class QueryComparisons
    {
        /// <summary>
        /// Represents the Equal operator.
        /// </summary>
        public const string Equal = "eq";

        /// <summary>
        /// Represents the NotEqual operator.
        /// </summary>
        public const string NotEqual = "ne";

        /// <summary>
        /// Represents the GreaterThan operator.
        /// </summary>
        public const string GreaterThan = "gt";

        /// <summary>
        /// Represents the GreaterThanOrEqual operator.
        /// </summary>
        public const string GreaterThanOrEqual = "ge";

        /// <summary>
        /// Represents the LessThan operator.
        /// </summary>
        public const string LessThan = "lt";

        /// <summary>
        /// Represents the LessThanOrEqual operator.
        /// </summary>
        public const string LessThanOrEqual = "le";
    }

    /// <summary>
    /// OData logical operators matching the constants previously exposed by
    /// Microsoft.Azure.Cosmos.Table.TableOperators.
    /// </summary>
    public static class TableOperators
    {
        /// <summary>
        /// Represents the And operator.
        /// </summary>
        public const string And = "and";

        /// <summary>
        /// Represents the Or operator.
        /// </summary>
        public const string Or = "or";

        /// <summary>
        /// Represents the Not operator.
        /// </summary>
        public const string Not = "not";
    }

    /// <summary>
    /// Helper methods to build OData filter strings for use with
    /// <see cref="global::Azure.Data.Tables.TableClient"/> queries, replicating the exact filter
    /// string format previously produced by Microsoft.Azure.Cosmos.Table.TableQuery so that
    /// existing filter-building call sites did not need to change their logic, only their
    /// "using" statements. The underlying Azure Table Storage OData filter wire format is
    /// unchanged between the two client SDKs.
    /// </summary>
    public static class TableQuery
    {
        /// <summary>
        /// Generates a filter condition for a string property.
        /// </summary>
        /// <param name="propertyName">The property name.</param>
        /// <param name="operation">The comparison operator, e.g. <see cref="QueryComparisons.Equal"/>.</param>
        /// <param name="givenValue">The value to compare against.</param>
        /// <returns>The generated OData filter string.</returns>
        public static string GenerateFilterCondition(string propertyName, string operation, string givenValue)
        {
            var valueOperand = "'" + (givenValue ?? string.Empty).Replace("'", "''") + "'";
            return CombineConditions(propertyName, operation, valueOperand);
        }

        /// <summary>
        /// Generates a filter condition for a boolean property.
        /// </summary>
        /// <param name="propertyName">The property name.</param>
        /// <param name="operation">The comparison operator, e.g. <see cref="QueryComparisons.Equal"/>.</param>
        /// <param name="givenValue">The value to compare against.</param>
        /// <returns>The generated OData filter string.</returns>
        public static string GenerateFilterConditionForBool(string propertyName, string operation, bool givenValue)
        {
            var valueOperand = givenValue ? "true" : "false";
            return CombineConditions(propertyName, operation, valueOperand);
        }

        /// <summary>
        /// Generates a filter condition for a DateTime property.
        /// </summary>
        /// <param name="propertyName">The property name.</param>
        /// <param name="operation">The comparison operator, e.g. <see cref="QueryComparisons.Equal"/>.</param>
        /// <param name="givenValue">The value to compare against.</param>
        /// <returns>The generated OData filter string.</returns>
        public static string GenerateFilterConditionForDate(string propertyName, string operation, DateTime givenValue)
        {
            var valueOperand = string.Format(
                CultureInfo.InvariantCulture,
                "datetime'{0}'",
                givenValue.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture));
            return CombineConditions(propertyName, operation, valueOperand);
        }

        /// <summary>
        /// Combines two filters with the given logical operator.
        /// </summary>
        /// <param name="filterA">The first filter.</param>
        /// <param name="operation">The logical operator, e.g. <see cref="TableOperators.And"/>.</param>
        /// <param name="filterB">The second filter.</param>
        /// <returns>The combined OData filter string.</returns>
        public static string CombineFilters(string filterA, string operation, string filterB)
        {
            return string.Format(CultureInfo.InvariantCulture, "({0}) {1} ({2})", filterA, operation, filterB);
        }

        private static string CombineConditions(string propertyName, string operation, string valueOperand)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2}", propertyName, operation, valueOperand);
        }
    }
}
