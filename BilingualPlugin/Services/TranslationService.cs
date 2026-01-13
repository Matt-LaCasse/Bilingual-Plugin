using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using BilingualPlugin.Models;

namespace BilingualPlugin.Services
{
    /// <summary>
    /// Service for translating entity lookup fields
    /// </summary>
    public class TranslationService
    {
        private readonly IOrganizationService _service;
        private readonly ITracingService _tracingService;
        private readonly ConfigurationService _configService;

        /// <summary>
        /// Initializes a new instance of the TranslationService class
        /// </summary>
        /// <param name="service">Organization service</param>
        /// <param name="tracingService">Tracing service for logging</param>
        /// <param name="configService">Configuration service</param>
        public TranslationService(IOrganizationService service, ITracingService tracingService,
            ConfigurationService configService)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _tracingService = tracingService;
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
        }

        /// <summary>
        /// Translates lookup fields in a single entity
        /// </summary>
        /// <param name="entity">The entity to translate</param>
        /// <param name="languageCode">The target language code</param>
        /// <param name="configs">Translation lookup configurations (can be null/empty if only table config exists)</param>
        public void TranslateEntity(Entity entity, int languageCode, List<TranslationLookupConfig> configs)
        {
            if (entity == null)
                return;

            Trace($"Translating entity: {entity.LogicalName}, Language: {languageCode}");

            int translationCount = 0;

            // Process lookup field translations (if any lookup configs exist)
            if (configs != null && configs.Count > 0)
            {
                foreach (var config in configs)
                {
                    try
                    {
                        // Check if entity contains this lookup field
                        if (!entity.Contains(config.LookupField))
                            continue;

                        var attribute = entity[config.LookupField];

                        // Handle EntityReference
                        if (attribute is EntityReference entityRef)
                        {
                            if (TranslateEntityReference(entityRef, config, languageCode))
                            {
                                entity[config.LookupField] = entityRef;
                                translationCount++;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Trace($"Error translating field {config.LookupField}: {ex.Message}");
                    }
                }

                // Handle AliasedValue attributes (for portal views and linked entities)
                translationCount += TranslateAliasedAttributes(entity, configs, languageCode);
            }

            // Handle primary name field translation when viewing the record itself
            // This is called regardless of whether there are lookup configs,
            // as long as there is a table config for this entity type
            translationCount += TranslatePrimaryNameField(entity, languageCode);

            Trace($"Translated {translationCount} field(s) in entity {entity.LogicalName}");
        }

        /// <summary>
        /// Translates lookup fields in an entity collection (optimized with batch retrieval)
        /// </summary>
        /// <param name="collection">The entity collection to translate</param>
        /// <param name="languageCode">The target language code</param>
        /// <param name="configs">Translation lookup configurations (can be null/empty if only table config exists)</param>
        public void TranslateEntityCollection(EntityCollection collection, int languageCode,
            List<TranslationLookupConfig> configs)
        {
            if (collection == null || collection.Entities.Count == 0)
                return;

            Trace($"Translating entity collection: {collection.Entities.Count} records, Language: {languageCode}");

            var startTime = DateTime.UtcNow;
            int totalTranslations = 0;
            bool hasLookupConfigs = configs != null && configs.Count > 0;

            // Build a local cache of table configs to avoid repeated queries
            // This cache is used throughout all translation operations in this collection
            var tableConfigCache = new Dictionary<string, TranslationTableConfig>(StringComparer.OrdinalIgnoreCase);

            // If we have lookup configs, process lookup field translations with batch optimization
            if (hasLookupConfigs)
            {
                // Pass 1: Collect all lookup IDs that need translation
                var lookupsToTranslate = CollectLookupIds(collection, configs);

                if (lookupsToTranslate.Count > 0)
                {
                    Trace($"Collected {lookupsToTranslate.Sum(kvp => kvp.Value.Count)} unique lookup IDs across {lookupsToTranslate.Count} target entities");

                    // Pass 2: Batch retrieve all translations (also populates table config cache)
                    var translationCache = BatchRetrieveTranslations(lookupsToTranslate, languageCode, tableConfigCache);

                    // Pass 3: Apply translations to all entities (using cached table configs)
                    foreach (var entity in collection.Entities)
                    {
                        totalTranslations += ApplyTranslationsToEntity(entity, configs, languageCode, translationCache, tableConfigCache);
                    }
                }
                else
                {
                    Trace("No lookups found to translate");
                }
            }

            // Process primary name field translations for each entity in the collection
            // This is done regardless of whether there are lookup configs
            // Uses the same table config cache to avoid redundant queries
            foreach (var entity in collection.Entities)
            {
                totalTranslations += TranslatePrimaryNameField(entity, languageCode, tableConfigCache);
            }

            var duration = (DateTime.UtcNow - startTime).TotalMilliseconds;
            Trace($"Translated {totalTranslations} field(s) in {collection.Entities.Count} records in {duration}ms");
        }

        /// <summary>
        /// Collects all lookup IDs that need translation from the entity collection
        /// </summary>
        private Dictionary<string, HashSet<Guid>> CollectLookupIds(EntityCollection collection,
            List<TranslationLookupConfig> configs)
        {
            var lookupIds = new Dictionary<string, HashSet<Guid>>(StringComparer.OrdinalIgnoreCase);

            foreach (var entity in collection.Entities)
            {
                foreach (var config in configs)
                {
                    // Check standard attributes
                    if (entity.Contains(config.LookupField) && entity[config.LookupField] is EntityReference entityRef)
                    {
                        AddLookupId(lookupIds, config.TargetEntity, entityRef.Id);
                    }

                    // Check AliasedValue attributes (for portal views)
                    foreach (var attr in entity.Attributes.Where(a => a.Value is AliasedValue))
                    {
                        var aliasedValue = (AliasedValue)attr.Value;
                        if (aliasedValue.Value is EntityReference aliasedRef &&
                            aliasedValue.AttributeLogicalName == config.LookupField &&
                            aliasedValue.EntityLogicalName == config.SourceEntity)
                        {
                            AddLookupId(lookupIds, config.TargetEntity, aliasedRef.Id);
                        }
                    }
                }
            }

            return lookupIds;
        }

        /// <summary>
        /// Batch retrieves translations for all collected lookup IDs.
        /// Also populates the table config cache to avoid redundant queries.
        /// </summary>
        /// <param name="lookupsByEntity">Dictionary of target entity names to their record IDs</param>
        /// <param name="languageCode">The target language code</param>
        /// <param name="tableConfigCache">Cache of table configs to populate and use</param>
        /// <returns>Dictionary of target entity names to their retrieved entity data</returns>
        private Dictionary<string, Dictionary<Guid, Entity>> BatchRetrieveTranslations(
            Dictionary<string, HashSet<Guid>> lookupsByEntity, int languageCode,
            Dictionary<string, TranslationTableConfig> tableConfigCache)
        {
            var results = new Dictionary<string, Dictionary<Guid, Entity>>(StringComparer.OrdinalIgnoreCase);

            foreach (var kvp in lookupsByEntity)
            {
                string targetEntity = kvp.Key;
                HashSet<Guid> recordIds = kvp.Value;

                try
                {
                    // Get translation table config from cache or query
                    var tableConfig = GetTableConfigWithCache(targetEntity, tableConfigCache);
                    if (tableConfig == null)
                    {
                        Trace($"No translation table config found for {targetEntity}");
                        continue;
                    }

                    // Build column set with all language fields
                    var columns = new List<string>
                    {
                        tableConfig.DefaultNameField
                    };

                    if (!string.IsNullOrEmpty(tableConfig.EnglishNameField))
                        columns.Add(tableConfig.EnglishNameField);

                    if (!string.IsNullOrEmpty(tableConfig.FrenchNameField))
                        columns.Add(tableConfig.FrenchNameField);

                    // Build query with IN filter
                    // ASSUMPTION: Primary key field follows the standard Dataverse naming convention
                    // of {entitylogicalname}id (e.g., accountid, contactid). This works for all
                    // standard and most custom entities in Dataverse. Entities with non-standard
                    // primary key names (rare) would require additional configuration or metadata lookup.
                    var query = new QueryExpression(targetEntity)
                    {
                        ColumnSet = new ColumnSet(columns.ToArray()),
                        Criteria = new FilterExpression
                        {
                            Conditions =
                            {
                                new ConditionExpression($"{targetEntity}id",
                                    ConditionOperator.In, recordIds.ToArray())
                            }
                        }
                    };

                    // Execute single query for all records of this entity type
                    var entityCollection = _service.RetrieveMultiple(query);
                    Trace($"Batch retrieved {entityCollection.Entities.Count} {targetEntity} records");

                    // Store in dictionary for fast lookup
                    var entityDict = new Dictionary<Guid, Entity>();
                    foreach (var entity in entityCollection.Entities)
                    {
                        entityDict[entity.Id] = entity;
                    }

                    results[targetEntity] = entityDict;
                }
                catch (Exception ex)
                {
                    Trace($"Error batch retrieving translations for {targetEntity}: {ex.Message}");
                }
            }

            return results;
        }

        /// <summary>
        /// Gets a table config from cache, or queries and caches it if not present.
        /// </summary>
        /// <param name="targetEntity">The target entity logical name</param>
        /// <param name="tableConfigCache">The cache to use</param>
        /// <returns>The table config, or null if not found</returns>
        private TranslationTableConfig GetTableConfigWithCache(string targetEntity,
            Dictionary<string, TranslationTableConfig> tableConfigCache)
        {
            if (tableConfigCache.TryGetValue(targetEntity, out var cachedConfig))
            {
                return cachedConfig;
            }

            var tableConfig = _configService.GetTranslationTableConfig(targetEntity);

            // Cache even null results to avoid re-querying entities with no config
            // Use a special marker or just don't cache nulls - for simplicity, we cache actual configs
            if (tableConfig != null)
            {
                tableConfigCache[targetEntity] = tableConfig;
            }

            return tableConfig;
        }

        /// <summary>
        /// Applies translations to a single entity using the pre-fetched translation cache
        /// </summary>
        /// <param name="entity">The entity to apply translations to</param>
        /// <param name="configs">Translation lookup configurations</param>
        /// <param name="languageCode">The target language code</param>
        /// <param name="translationCache">Cache of retrieved translation entities</param>
        /// <param name="tableConfigCache">Cache of table configurations</param>
        /// <returns>Number of fields translated</returns>
        private int ApplyTranslationsToEntity(Entity entity, List<TranslationLookupConfig> configs,
            int languageCode, Dictionary<string, Dictionary<Guid, Entity>> translationCache,
            Dictionary<string, TranslationTableConfig> tableConfigCache)
        {
            int translationCount = 0;

            foreach (var config in configs)
            {
                try
                {
                    // Handle standard EntityReference attributes
                    if (entity.Contains(config.LookupField) && entity[config.LookupField] is EntityReference entityRef)
                    {
                        if (ApplyTranslationFromCache(entityRef, config, languageCode, translationCache, tableConfigCache))
                        {
                            entity[config.LookupField] = entityRef;
                            translationCount++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Trace($"Error applying translation to {config.LookupField}: {ex.Message}");
                }
            }

            // Handle AliasedValue attributes
            translationCount += TranslateAliasedAttributesFromCache(entity, configs, languageCode, translationCache, tableConfigCache);

            return translationCount;
        }

        /// <summary>
        /// Translates a single EntityReference by retrieving translation data.
        /// Optimized to only retrieve the necessary columns (default + language-specific field).
        /// </summary>
        private bool TranslateEntityReference(EntityReference entityRef, TranslationLookupConfig config,
            int languageCode)
        {
            if (entityRef == null || entityRef.Id == Guid.Empty)
                return false;

            try
            {
                var tableConfig = config.TableConfig ?? _configService.GetTranslationTableConfig(config.TargetEntity);
                if (tableConfig == null)
                {
                    Trace($"No table config found for {config.TargetEntity}");
                    return false;
                }

                // Determine which field to retrieve based on language
                string fieldToRetrieve = tableConfig.GetFieldForLanguage(languageCode);

                // Build optimized column set - only retrieve default field and the specific language field needed
                // This avoids retrieving unused language columns
                var columns = new List<string> { tableConfig.DefaultNameField };
                if (!string.IsNullOrEmpty(fieldToRetrieve) &&
                    !fieldToRetrieve.Equals(tableConfig.DefaultNameField, StringComparison.OrdinalIgnoreCase))
                {
                    columns.Add(fieldToRetrieve);
                }

                // Retrieve the target entity with minimal columns
                var targetEntity = _service.Retrieve(config.TargetEntity, entityRef.Id,
                    new ColumnSet(columns.ToArray()));

                // Get translated name
                string translatedName = GetTranslatedName(targetEntity, tableConfig, languageCode);

                if (!string.IsNullOrEmpty(translatedName))
                {
                    entityRef.Name = translatedName;
                    return true;
                }
            }
            catch (Exception ex)
            {
                Trace($"Error translating EntityReference {entityRef.Id}: {ex.Message}");
            }

            return false;
        }

        /// <summary>
        /// Applies translation from cache to an EntityReference
        /// </summary>
        /// <param name="entityRef">The entity reference to translate</param>
        /// <param name="config">The translation lookup configuration</param>
        /// <param name="languageCode">The target language code</param>
        /// <param name="translationCache">Cache of retrieved translation entities</param>
        /// <param name="tableConfigCache">Cache of table configurations</param>
        /// <returns>True if translation was applied, false otherwise</returns>
        private bool ApplyTranslationFromCache(EntityReference entityRef, TranslationLookupConfig config,
            int languageCode, Dictionary<string, Dictionary<Guid, Entity>> translationCache,
            Dictionary<string, TranslationTableConfig> tableConfigCache)
        {
            if (entityRef == null || entityRef.Id == Guid.Empty)
                return false;

            try
            {
                // Check if we have cached translation data
                if (!translationCache.ContainsKey(config.TargetEntity))
                    return false;

                var entityCache = translationCache[config.TargetEntity];
                if (!entityCache.ContainsKey(entityRef.Id))
                    return false;

                var translationData = entityCache[entityRef.Id];

                // Use cached table config or get from lookup config
                var tableConfig = config.TableConfig;
                if (tableConfig == null)
                {
                    tableConfig = GetTableConfigWithCache(config.TargetEntity, tableConfigCache);
                }

                if (tableConfig == null)
                    return false;

                // Get translated name
                string translatedName = GetTranslatedName(translationData, tableConfig, languageCode);

                if (!string.IsNullOrEmpty(translatedName))
                {
                    entityRef.Name = translatedName;
                    return true;
                }
            }
            catch (Exception ex)
            {
                Trace($"Error applying translation from cache: {ex.Message}");
            }

            return false;
        }

        /// <summary>
        /// Gets the translated name from entity based on language and table config
        /// </summary>
        private string GetTranslatedName(Entity entity, TranslationTableConfig tableConfig, int languageCode)
        {
            var fieldName = tableConfig.GetFieldForLanguage(languageCode);

            // Try to get the translated value
            var translatedName = !string.IsNullOrEmpty(fieldName) && entity.Contains(fieldName)
                ? entity.GetAttributeValue<string>(fieldName)
                : null;

            // Fallback to default if translation is empty
            if (string.IsNullOrEmpty(translatedName) && entity.Contains(tableConfig.DefaultNameField))
            {
                translatedName = entity.GetAttributeValue<string>(tableConfig.DefaultNameField);
            }

            return translatedName;
        }

        /// <summary>
        /// Translates AliasedValue attributes (for portal views and linked entities)
        /// </summary>
        private int TranslateAliasedAttributes(Entity entity, List<TranslationLookupConfig> configs,
            int languageCode)
        {
            int translationCount = 0;

            // Iterate directly over the LINQ query without materializing to avoid unnecessary allocation
            foreach (var attr in entity.Attributes.Where(a => a.Value is AliasedValue))
            {
                var aliasedValue = (AliasedValue)attr.Value;

                // Only process EntityReferences
                if (!(aliasedValue.Value is EntityReference entityRef))
                    continue;

                // Find matching config
                var config = configs.FirstOrDefault(c =>
                    c.LookupField.Equals(aliasedValue.AttributeLogicalName, StringComparison.OrdinalIgnoreCase) &&
                    c.SourceEntity.Equals(aliasedValue.EntityLogicalName, StringComparison.OrdinalIgnoreCase));

                if (config != null)
                {
                    // EntityReference is a reference type, so modifying it in place
                    if (TranslateEntityReference(entityRef, config, languageCode))
                    {
                        translationCount++;
                    }
                }
            }

            return translationCount;
        }

        /// <summary>
        /// Translates AliasedValue attributes using cached translation data
        /// </summary>
        /// <param name="entity">The entity containing aliased attributes</param>
        /// <param name="configs">Translation lookup configurations</param>
        /// <param name="languageCode">The target language code</param>
        /// <param name="translationCache">Cache of retrieved translation entities</param>
        /// <param name="tableConfigCache">Cache of table configurations</param>
        /// <returns>Number of fields translated</returns>
        private int TranslateAliasedAttributesFromCache(Entity entity, List<TranslationLookupConfig> configs,
            int languageCode, Dictionary<string, Dictionary<Guid, Entity>> translationCache,
            Dictionary<string, TranslationTableConfig> tableConfigCache)
        {
            int translationCount = 0;

            // Iterate directly over the LINQ query without materializing to avoid unnecessary allocation
            foreach (var attr in entity.Attributes.Where(a => a.Value is AliasedValue))
            {
                var aliasedValue = (AliasedValue)attr.Value;

                // Only process EntityReferences
                if (!(aliasedValue.Value is EntityReference entityRef))
                    continue;

                // Find matching config
                var config = configs.FirstOrDefault(c =>
                    c.LookupField.Equals(aliasedValue.AttributeLogicalName, StringComparison.OrdinalIgnoreCase) &&
                    c.SourceEntity.Equals(aliasedValue.EntityLogicalName, StringComparison.OrdinalIgnoreCase));

                if (config != null)
                {
                    // EntityReference is a reference type, so modifying it in place
                    if (ApplyTranslationFromCache(entityRef, config, languageCode, translationCache, tableConfigCache))
                    {
                        translationCount++;
                    }
                }
            }

            return translationCount;
        }

        /// <summary>
        /// Translates the primary name field when viewing a record directly.
        /// This handles the scenario where the user opens a record and the record's
        /// own name field needs to be translated (not a lookup, but the record itself).
        /// </summary>
        /// <param name="entity">The entity being viewed</param>
        /// <param name="languageCode">The target language code</param>
        /// <returns>Number of fields translated (0 or 1)</returns>
        private int TranslatePrimaryNameField(Entity entity, int languageCode)
        {
            // Call the cached version with no cache (for single entity translation)
            return TranslatePrimaryNameField(entity, languageCode, null);
        }

        /// <summary>
        /// Translates the primary name field when viewing a record directly.
        /// This handles the scenario where the user opens a record and the record's
        /// own name field needs to be translated (not a lookup, but the record itself).
        /// </summary>
        /// <param name="entity">The entity being viewed</param>
        /// <param name="languageCode">The target language code</param>
        /// <param name="tableConfigCache">Optional cache of table configurations to avoid repeated queries</param>
        /// <returns>Number of fields translated (0 or 1)</returns>
        private int TranslatePrimaryNameField(Entity entity, int languageCode,
            Dictionary<string, TranslationTableConfig> tableConfigCache)
        {
            if (entity == null || string.IsNullOrEmpty(entity.LogicalName))
                return 0;

            try
            {
                // Check if there is a translation table config for this entity type
                // Use cache if provided, otherwise query directly
                TranslationTableConfig tableConfig;
                if (tableConfigCache != null)
                {
                    tableConfig = GetTableConfigWithCache(entity.LogicalName, tableConfigCache);
                }
                else
                {
                    tableConfig = _configService.GetTranslationTableConfig(entity.LogicalName);
                }

                if (tableConfig == null)
                {
                    Trace($"No translation table config for entity {entity.LogicalName} - skipping primary name translation");
                    return 0;
                }

                // Get the appropriate field for the user's language
                string translatedFieldName = tableConfig.GetFieldForLanguage(languageCode);
                string defaultFieldName = tableConfig.DefaultNameField;

                if (string.IsNullOrEmpty(translatedFieldName) || string.IsNullOrEmpty(defaultFieldName))
                {
                    Trace($"Missing field configuration for entity {entity.LogicalName}");
                    return 0;
                }

                // Check if the entity contains the translated field
                if (!entity.Contains(translatedFieldName))
                {
                    Trace($"Entity does not contain translated field {translatedFieldName}");
                    return 0;
                }

                string translatedValue = entity.GetAttributeValue<string>(translatedFieldName);

                // Only update if we have a translated value
                if (string.IsNullOrEmpty(translatedValue))
                {
                    Trace($"No translated value found in field {translatedFieldName}");
                    return 0;
                }

                // Update the default name field with the translated value
                // This ensures the form header and other displays show the translated name
                if (entity.Contains(defaultFieldName))
                {
                    string originalValue = entity.GetAttributeValue<string>(defaultFieldName);
                    entity[defaultFieldName] = translatedValue;
                    Trace($"Translated primary name field {defaultFieldName}: '{originalValue}' -> '{translatedValue}'");
                    return 1;
                }
                else
                {
                    // If the default field is not in the entity, add it with the translated value
                    entity[defaultFieldName] = translatedValue;
                    Trace($"Added translated primary name field {defaultFieldName}: '{translatedValue}'");
                    return 1;
                }
            }
            catch (Exception ex)
            {
                Trace($"Error translating primary name field for {entity.LogicalName}: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Helper method to add a lookup ID to the collection.
        /// Uses TryGetValue pattern for efficient dictionary access.
        /// Note: The dictionary uses StringComparer.OrdinalIgnoreCase, so no case conversion is needed.
        /// </summary>
        private void AddLookupId(Dictionary<string, HashSet<Guid>> lookupIds, string targetEntity, Guid id)
        {
            if (!lookupIds.TryGetValue(targetEntity, out var ids))
            {
                ids = new HashSet<Guid>();
                lookupIds[targetEntity] = ids;
            }
            ids.Add(id);
        }

        /// <summary>
        /// Writes a trace message
        /// </summary>
        /// <param name="message">The message to trace</param>
        private void Trace(string message)
        {
            _tracingService?.Trace($"[TranslationService] {message}");
        }
    }
}
