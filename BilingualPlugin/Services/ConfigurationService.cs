using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using BilingualPlugin.Constants;
using BilingualPlugin.Models;

namespace BilingualPlugin.Services
{
    /// <summary>
    /// Service for retrieving translation configurations from Dataverse.
    /// Queries are executed fresh on each request to ensure immediate reflection
    /// of configuration changes (new Translation Table/Lookup records).
    /// </summary>
    public class ConfigurationService
    {
        private readonly IOrganizationService _service;
        private readonly ITracingService _tracingService;

        /// <summary>
        /// Initializes a new instance of the ConfigurationService class
        /// </summary>
        /// <param name="service">Organization service</param>
        /// <param name="tracingService">Tracing service for logging</param>
        public ConfigurationService(IOrganizationService service, ITracingService tracingService)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _tracingService = tracingService;
        }

        /// <summary>
        /// Gets translation lookup configurations for a specific source entity.
        /// Queries Dataverse fresh on each call.
        /// </summary>
        /// <param name="sourceEntity">The source entity logical name</param>
        /// <returns>List of translation lookup configurations</returns>
        public List<TranslationLookupConfig> GetTranslationLookupConfigs(string sourceEntity)
        {
            if (string.IsNullOrEmpty(sourceEntity))
                return null;

            try
            {
                // First, load all table configs for reference
                var tableConfigs = LoadTranslationTableConfigs();

                // Then load lookup configs for the specific source entity
                var lookupConfigs = LoadTranslationLookupConfigsForEntity(sourceEntity, tableConfigs);

                if (lookupConfigs != null && lookupConfigs.Count > 0)
                {
                    Trace($"Found {lookupConfigs.Count} translation lookup configs for entity: {sourceEntity}");
                }
                else
                {
                    Trace($"No translation lookup configs found for entity: {sourceEntity}");
                }

                return lookupConfigs;
            }
            catch (Exception ex)
            {
                Trace($"Error retrieving translation lookup configs: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Gets translation lookup configurations for multiple source entities.
        /// This is used for views that include linked entities - we need configs for all entities in the query.
        /// Optimized to use a single query with ConditionOperator.In instead of N separate queries.
        /// </summary>
        /// <param name="sourceEntities">List of source entity logical names</param>
        /// <returns>List of translation lookup configurations for all specified entities</returns>
        public List<TranslationLookupConfig> GetTranslationLookupConfigsForMultipleEntities(List<string> sourceEntities)
        {
            if (sourceEntities == null || sourceEntities.Count == 0)
                return null;

            try
            {
                // Filter out null/empty entity names
                var validEntities = sourceEntities.Where(e => !string.IsNullOrEmpty(e)).ToArray();
                if (validEntities.Length == 0)
                    return null;

                // First, load all table configs for reference
                var tableConfigs = LoadTranslationTableConfigs();

                // Use a single query with IN operator for all source entities
                var allLookupConfigs = LoadTranslationLookupConfigsForMultipleEntities(validEntities, tableConfigs);

                if (allLookupConfigs.Count > 0)
                {
                    Trace($"Total translation lookup configs found for {validEntities.Length} entities: {allLookupConfigs.Count}");
                }
                else
                {
                    Trace($"No translation lookup configs found for any of the {validEntities.Length} entities");
                }

                return allLookupConfigs;
            }
            catch (Exception ex)
            {
                Trace($"Error retrieving translation lookup configs for multiple entities: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Gets translation table configuration for a specific target entity.
        /// Queries Dataverse fresh on each call.
        /// </summary>
        /// <param name="targetEntity">The target entity logical name</param>
        /// <returns>Translation table configuration</returns>
        public TranslationTableConfig GetTranslationTableConfig(string targetEntity)
        {
            if (string.IsNullOrEmpty(targetEntity))
                return null;

            try
            {
                var config = LoadTranslationTableConfigForEntity(targetEntity);

                if (config != null)
                {
                    Trace($"Found translation table config for entity: {targetEntity}");
                }
                else
                {
                    Trace($"No translation table config found for entity: {targetEntity}");
                }

                return config;
            }
            catch (Exception ex)
            {
                Trace($"Error retrieving translation table config: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Loads all Translation Table configurations from Dataverse
        /// </summary>
        /// <returns>Dictionary of table configs indexed by target entity</returns>
        private Dictionary<string, TranslationTableConfig> LoadTranslationTableConfigs()
        {
            var tableConfigs = new Dictionary<string, TranslationTableConfig>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var tableQuery = new QueryExpression(PluginConstants.TranslationTableEntity)
                {
                    ColumnSet = new ColumnSet(
                        PluginConstants.TranslationTableId,
                        PluginConstants.TranslationTableName,
                        PluginConstants.TranslationTableTargetEntity,
                        PluginConstants.TranslationTableDefaultField,
                        PluginConstants.TranslationTableEnglishField,
                        PluginConstants.TranslationTableFrenchField
                    ),
                    Criteria = new FilterExpression
                    {
                        Conditions =
                        {
                            new ConditionExpression(PluginConstants.StateCode,
                                ConditionOperator.Equal, 0) // Active only
                        }
                    }
                };

                var tableResults = _service.RetrieveMultiple(tableQuery);
                Trace($"Retrieved {tableResults.Entities.Count} translation table configurations");

                foreach (var entity in tableResults.Entities)
                {
                    try
                    {
                        var tableId = entity.Id;
                        var targetEntity = entity.GetAttributeValue<string>(PluginConstants.TranslationTableTargetEntity);
                        var defaultField = entity.GetAttributeValue<string>(PluginConstants.TranslationTableDefaultField);
                        var englishField = entity.GetAttributeValue<string>(PluginConstants.TranslationTableEnglishField);
                        var frenchField = entity.GetAttributeValue<string>(PluginConstants.TranslationTableFrenchField);

                        // Validate required fields
                        if (string.IsNullOrEmpty(targetEntity) || string.IsNullOrEmpty(defaultField))
                        {
                            Trace($"Skipping invalid table config: {tableId} - missing target entity or default field");
                            continue;
                        }

                        var tableConfig = new TranslationTableConfig
                        {
                            Id = tableId,
                            TargetEntity = targetEntity,
                            DefaultNameField = defaultField,
                            EnglishNameField = englishField,
                            FrenchNameField = frenchField
                        };

                        // Dictionary uses StringComparer.OrdinalIgnoreCase, so no case conversion needed
                        if (!tableConfigs.ContainsKey(targetEntity))
                        {
                            tableConfigs[targetEntity] = tableConfig;
                        }
                    }
                    catch (Exception ex)
                    {
                        Trace($"Error processing translation table {entity.Id}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Trace($"Error loading translation table configs: {ex.Message}");
                throw;
            }

            return tableConfigs;
        }

        /// <summary>
        /// Loads Translation Table configuration for a specific target entity
        /// </summary>
        /// <param name="targetEntity">The target entity logical name</param>
        /// <returns>Translation table configuration, or null if not found</returns>
        private TranslationTableConfig LoadTranslationTableConfigForEntity(string targetEntity)
        {
            try
            {
                var tableQuery = new QueryExpression(PluginConstants.TranslationTableEntity)
                {
                    ColumnSet = new ColumnSet(
                        PluginConstants.TranslationTableId,
                        PluginConstants.TranslationTableName,
                        PluginConstants.TranslationTableTargetEntity,
                        PluginConstants.TranslationTableDefaultField,
                        PluginConstants.TranslationTableEnglishField,
                        PluginConstants.TranslationTableFrenchField
                    ),
                    Criteria = new FilterExpression
                    {
                        Conditions =
                        {
                            new ConditionExpression(PluginConstants.StateCode,
                                ConditionOperator.Equal, 0), // Active only
                            new ConditionExpression(PluginConstants.TranslationTableTargetEntity,
                                ConditionOperator.Equal, targetEntity)
                        }
                    },
                    TopCount = 1
                };

                var tableResults = _service.RetrieveMultiple(tableQuery);

                if (tableResults.Entities.Count == 0)
                {
                    return null;
                }

                var entity = tableResults.Entities[0];
                var tableId = entity.Id;
                var defaultField = entity.GetAttributeValue<string>(PluginConstants.TranslationTableDefaultField);
                var englishField = entity.GetAttributeValue<string>(PluginConstants.TranslationTableEnglishField);
                var frenchField = entity.GetAttributeValue<string>(PluginConstants.TranslationTableFrenchField);

                // Validate required fields
                if (string.IsNullOrEmpty(defaultField))
                {
                    Trace($"Invalid table config: {tableId} - missing default field");
                    return null;
                }

                return new TranslationTableConfig
                {
                    Id = tableId,
                    TargetEntity = targetEntity,
                    DefaultNameField = defaultField,
                    EnglishNameField = englishField,
                    FrenchNameField = frenchField
                };
            }
            catch (Exception ex)
            {
                Trace($"Error loading translation table config for {targetEntity}: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Loads Translation Lookup configurations for a specific source entity
        /// </summary>
        /// <param name="sourceEntity">The source entity logical name</param>
        /// <param name="tableConfigs">Pre-loaded table configs for linking</param>
        /// <returns>List of translation lookup configurations</returns>
        private List<TranslationLookupConfig> LoadTranslationLookupConfigsForEntity(
            string sourceEntity,
            Dictionary<string, TranslationTableConfig> tableConfigs)
        {
            var lookupConfigs = new List<TranslationLookupConfig>();

            try
            {
                var query = new QueryExpression(PluginConstants.TranslationLookupEntity)
                {
                    ColumnSet = new ColumnSet(
                        PluginConstants.TranslationLookupId,
                        PluginConstants.TranslationLookupName,
                        PluginConstants.TranslationLookupSourceEntity,
                        PluginConstants.TranslationLookupField,
                        PluginConstants.TranslationLookupTargetEntity,
                        PluginConstants.TranslationLookupTableId
                    ),
                    Criteria = new FilterExpression
                    {
                        Conditions =
                        {
                            new ConditionExpression(PluginConstants.StateCode,
                                ConditionOperator.Equal, 0), // Active only
                            new ConditionExpression(PluginConstants.TranslationLookupSourceEntity,
                                ConditionOperator.Equal, sourceEntity)
                        }
                    }
                };

                var results = _service.RetrieveMultiple(query);
                Trace($"Retrieved {results.Entities.Count} translation lookup configurations for {sourceEntity}");

                foreach (var entity in results.Entities)
                {
                    try
                    {
                        // Extract lookup config fields
                        var lookupId = entity.Id;
                        var lookupField = entity.GetAttributeValue<string>(PluginConstants.TranslationLookupField);
                        var targetEntity = entity.GetAttributeValue<string>(PluginConstants.TranslationLookupTargetEntity);
                        var tableRef = entity.GetAttributeValue<EntityReference>(PluginConstants.TranslationLookupTableId);
                        var tableId = tableRef?.Id ?? Guid.Empty;

                        // Validate required fields
                        if (string.IsNullOrEmpty(lookupField) || string.IsNullOrEmpty(targetEntity))
                        {
                            Trace($"Skipping invalid lookup config: {entity.Id} - missing required fields");
                            continue;
                        }

                        // Get associated table config from pre-loaded configs
                        // Dictionary uses StringComparer.OrdinalIgnoreCase, so no case conversion needed
                        tableConfigs.TryGetValue(targetEntity, out TranslationTableConfig associatedTableConfig);

                        // Create lookup config
                        var lookupConfig = new TranslationLookupConfig
                        {
                            Id = lookupId,
                            SourceEntity = sourceEntity,
                            LookupField = lookupField,
                            TargetEntity = targetEntity,
                            TranslationTableId = tableId,
                            TableConfig = associatedTableConfig
                        };

                        lookupConfigs.Add(lookupConfig);
                    }
                    catch (Exception ex)
                    {
                        Trace($"Error processing lookup configuration {entity.Id}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Trace($"Error loading translation lookup configs for {sourceEntity}: {ex.Message}");
                throw;
            }

            return lookupConfigs;
        }

        /// <summary>
        /// Loads Translation Lookup configurations for multiple source entities in a single query.
        /// Uses ConditionOperator.In to avoid N+1 query pattern.
        /// </summary>
        /// <param name="sourceEntities">Array of source entity logical names</param>
        /// <param name="tableConfigs">Pre-loaded table configs for linking</param>
        /// <returns>List of translation lookup configurations for all specified entities</returns>
        private List<TranslationLookupConfig> LoadTranslationLookupConfigsForMultipleEntities(
            string[] sourceEntities,
            Dictionary<string, TranslationTableConfig> tableConfigs)
        {
            var lookupConfigs = new List<TranslationLookupConfig>();

            try
            {
                var query = new QueryExpression(PluginConstants.TranslationLookupEntity)
                {
                    ColumnSet = new ColumnSet(
                        PluginConstants.TranslationLookupId,
                        PluginConstants.TranslationLookupName,
                        PluginConstants.TranslationLookupSourceEntity,
                        PluginConstants.TranslationLookupField,
                        PluginConstants.TranslationLookupTargetEntity,
                        PluginConstants.TranslationLookupTableId
                    ),
                    Criteria = new FilterExpression
                    {
                        Conditions =
                        {
                            new ConditionExpression(PluginConstants.StateCode,
                                ConditionOperator.Equal, 0), // Active only
                            new ConditionExpression(PluginConstants.TranslationLookupSourceEntity,
                                ConditionOperator.In, sourceEntities)
                        }
                    }
                };

                var results = _service.RetrieveMultiple(query);
                Trace($"Retrieved {results.Entities.Count} translation lookup configurations for {sourceEntities.Length} entities in single query");

                foreach (var entity in results.Entities)
                {
                    try
                    {
                        // Extract lookup config fields
                        var lookupId = entity.Id;
                        var sourceEntity = entity.GetAttributeValue<string>(PluginConstants.TranslationLookupSourceEntity);
                        var lookupField = entity.GetAttributeValue<string>(PluginConstants.TranslationLookupField);
                        var targetEntity = entity.GetAttributeValue<string>(PluginConstants.TranslationLookupTargetEntity);
                        var tableRef = entity.GetAttributeValue<EntityReference>(PluginConstants.TranslationLookupTableId);
                        var tableId = tableRef?.Id ?? Guid.Empty;

                        // Validate required fields
                        if (string.IsNullOrEmpty(lookupField) || string.IsNullOrEmpty(targetEntity) || string.IsNullOrEmpty(sourceEntity))
                        {
                            Trace($"Skipping invalid lookup config: {entity.Id} - missing required fields");
                            continue;
                        }

                        // Get associated table config from pre-loaded configs
                        // Dictionary uses StringComparer.OrdinalIgnoreCase, so no case conversion needed
                        tableConfigs.TryGetValue(targetEntity, out TranslationTableConfig associatedTableConfig);

                        // Create lookup config
                        var lookupConfig = new TranslationLookupConfig
                        {
                            Id = lookupId,
                            SourceEntity = sourceEntity,
                            LookupField = lookupField,
                            TargetEntity = targetEntity,
                            TranslationTableId = tableId,
                            TableConfig = associatedTableConfig
                        };

                        lookupConfigs.Add(lookupConfig);
                    }
                    catch (Exception ex)
                    {
                        Trace($"Error processing lookup configuration {entity.Id}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Trace($"Error loading translation lookup configs for multiple entities: {ex.Message}");
                throw;
            }

            return lookupConfigs;
        }

        /// <summary>
        /// Writes a trace message
        /// </summary>
        /// <param name="message">The message to trace</param>
        private void Trace(string message)
        {
            _tracingService?.Trace($"[ConfigurationService] {message}");
        }
    }
}
