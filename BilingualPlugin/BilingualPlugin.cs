using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.Xml;
using BilingualPlugin.Constants;
using BilingualPlugin.Models;
using BilingualPlugin.Services;

namespace BilingualPlugin
{
    /// <summary>
    /// Bilingual Translation Plugin
    /// Automatically translates lookup field display names between English and French
    /// based on user language preferences.
    /// Works for forms (Retrieve), views (RetrieveMultiple), and Power Pages portal.
    ///
    /// This plugin supports two stages:
    /// - PreOperation: Injects translation columns into the query so they are returned by Dataverse
    /// - PostOperation: Performs the actual translation of field values
    ///
    /// Both steps should be registered for full functionality, especially for views where
    /// the translation columns may not be in the original column set.
    /// </summary>
    public class BilingualTranslationPlugin : PluginBase
    {
        public BilingualTranslationPlugin(string _unsecureConfiguration, string _secureConfiguration)
            : base(typeof(BilingualTranslationPlugin))
        {
            // Configuration parameters intentionally unused - plugin uses Dataverse configuration entities
        }

        /// <summary>
        /// Entry point for the bilingual translation plugin
        /// </summary>
        /// <param name="localPluginContext">The plugin context containing services and execution details</param>
        protected override void ExecuteDataversePlugin(ILocalPluginContext localPluginContext)
        {
            if (localPluginContext == null)
            {
                throw new ArgumentNullException(nameof(localPluginContext));
            }

            var context = localPluginContext.PluginExecutionContext;
            var service = localPluginContext.PluginUserService;
            var tracingService = localPluginContext.TracingService;

            try
            {
                int stage = context.Stage;
                tracingService.Trace($"[BilingualPlugin] Started - Message: {context.MessageName}, Entity: {context.PrimaryEntityName}, Stage: {stage}");

                // 1. Validate message - only process Retrieve and RetrieveMultiple
                if (context.MessageName != PluginConstants.MessageRetrieve &&
                    context.MessageName != PluginConstants.MessageRetrieveMultiple)
                {
                    tracingService.Trace($"[BilingualPlugin] Skipping - Message {context.MessageName} not supported");
                    return;
                }

                // 2. Extract entity name(s) from context - parse once and reuse
                // For RetrieveMultiple, this extracts all entities (main + linked) in a single parse
                // For Retrieve, this just gets the main entity name
                string entityName;
                List<string> allEntitiesInQuery = null;

                if (context.MessageName == PluginConstants.MessageRetrieveMultiple)
                {
                    // Parse query once to get all entities (main entity is first in list)
                    allEntitiesInQuery = ExtractAllEntitiesFromQuery(context, tracingService);
                    entityName = allEntitiesInQuery.Count > 0 ? allEntitiesInQuery[0] : null;
                }
                else
                {
                    // For Retrieve, use PrimaryEntityName directly
                    entityName = context.PrimaryEntityName;
                }

                if (string.IsNullOrEmpty(entityName))
                {
                    tracingService.Trace("[BilingualPlugin] Skipping - Could not determine entity name");
                    return;
                }

                tracingService.Trace($"[BilingualPlugin] Processing entity: {entityName}");

                // 3. Initialize configuration service to check for configs
                var configService = new ConfigurationService(service, tracingService);

                // 4. Check for configured translation lookups AND/OR table configs for the main entity
                var lookupConfigs = configService.GetTranslationLookupConfigs(entityName);
                var tableConfig = configService.GetTranslationTableConfig(entityName);

                bool hasLookupConfigs = lookupConfigs != null && lookupConfigs.Count > 0;
                bool hasTableConfig = tableConfig != null;

                // 4a. For RetrieveMultiple, also check if any linked entities have lookup configs
                // This handles the scenario where a view shows columns from related tables that need translation
                bool hasLinkedEntityConfigs = false;

                if (context.MessageName == PluginConstants.MessageRetrieveMultiple &&
                    allEntitiesInQuery != null && allEntitiesInQuery.Count > 1)
                {
                    tracingService.Trace($"[BilingualPlugin] Query has {allEntitiesInQuery.Count} entities (main + linked), checking for linked entity configs");

                    // Get configs for linked entities only (skip main entity which we already checked)
                    var linkedEntities = allEntitiesInQuery.GetRange(1, allEntitiesInQuery.Count - 1);
                    var linkedEntityConfigs = configService.GetTranslationLookupConfigsForMultipleEntities(linkedEntities);

                    hasLinkedEntityConfigs = linkedEntityConfigs != null && linkedEntityConfigs.Count > 0;

                    if (hasLinkedEntityConfigs)
                    {
                        tracingService.Trace($"[BilingualPlugin] Found {linkedEntityConfigs.Count} lookup config(s) for linked entities");
                    }
                }

                if (!hasLookupConfigs && !hasTableConfig && !hasLinkedEntityConfigs)
                {
                    tracingService.Trace($"[BilingualPlugin] Skipping - No translation configs (lookup or table) found for {entityName} or its linked entities");
                    return;
                }

                tracingService.Trace($"[BilingualPlugin] Found configs for {entityName}: {(hasLookupConfigs ? lookupConfigs.Count + " lookup(s)" : "no lookups")}, {(hasTableConfig ? "has table config" : "no table config")}, {(hasLinkedEntityConfigs ? "has linked entity configs" : "no linked entity configs")}");

                // 5. Route to appropriate handler based on stage
                if (stage == PluginConstants.StagePreOperation)
                {
                    // PreOperation: Inject translation columns into the query
                    // Note: This only handles table config (primary name columns).
                    // Lookup translations don't need PreOperation injection - they're retrieved separately in PostOperation.
                    ExecutePreOperation(context, tableConfig, tracingService);
                }
                else if (stage == PluginConstants.StagePostOperation)
                {
                    // PostOperation: Perform the actual translation
                    // Note: This handles BOTH lookup configs (lookup field translation) AND table config (primary name translation)
                    // Pass the pre-computed list of all entities in query to avoid parsing it again
                    ExecutePostOperation(context, service, configService, lookupConfigs, allEntitiesInQuery, tracingService);
                }
                else
                {
                    tracingService.Trace($"[BilingualPlugin] Skipping - Stage {stage} not supported (only PreOperation and PostOperation)");
                    return;
                }

                tracingService.Trace("[BilingualPlugin] Completed successfully");
            }
            catch (Exception ex)
            {
                tracingService.Trace($"[BilingualPlugin] Error: {ex.Message}");
                tracingService.Trace($"[BilingualPlugin] Stack Trace: {ex.StackTrace}");
                throw;
            }
        }

        #region PreOperation - Inject Translation Columns

        /// <summary>
        /// PreOperation handler: Injects translation columns into the query
        /// so they are returned by Dataverse and available for PostOperation translation.
        ///
        /// NOTE: This only injects columns for the entity's OWN Translation Table config
        /// (for primary name field translation). Lookup field translation does NOT require
        /// PreOperation column injection because the lookup target entities are retrieved
        /// separately by TranslationService in PostOperation.
        /// </summary>
        private void ExecutePreOperation(IPluginExecutionContext context, TranslationTableConfig tableConfig,
            ITracingService tracingService)
        {
            if (tableConfig == null)
            {
                // No Translation Table config - lookup translations handled in PostOperation
                return;
            }

            // Collect all translation columns that need to be added
            var columnsToAdd = new List<string>();

            if (!string.IsNullOrEmpty(tableConfig.DefaultNameField))
                columnsToAdd.Add(tableConfig.DefaultNameField);

            if (!string.IsNullOrEmpty(tableConfig.EnglishNameField))
                columnsToAdd.Add(tableConfig.EnglishNameField);

            if (!string.IsNullOrEmpty(tableConfig.FrenchNameField))
                columnsToAdd.Add(tableConfig.FrenchNameField);

            if (columnsToAdd.Count == 0)
            {
                return;
            }

            tracingService.Trace($"[BilingualPlugin-PreOp] Injecting columns: {string.Join(", ", columnsToAdd)}");

            if (context.MessageName == PluginConstants.MessageRetrieve)
            {
                InjectColumnsForRetrieve(context, columnsToAdd, tracingService);
            }
            else if (context.MessageName == PluginConstants.MessageRetrieveMultiple)
            {
                InjectColumnsForRetrieveMultiple(context, columnsToAdd, tracingService);
            }
        }

        /// <summary>
        /// Injects translation columns into a Retrieve request's ColumnSet
        /// </summary>
        private void InjectColumnsForRetrieve(IPluginExecutionContext context, List<string> columnsToAdd,
            ITracingService tracingService)
        {
            if (!context.InputParameters.Contains(PluginConstants.InputParameterColumnSet))
            {
                return;
            }

            var columnSet = context.InputParameters[PluginConstants.InputParameterColumnSet] as ColumnSet;
            if (columnSet == null || columnSet.AllColumns)
            {
                return;
            }

            int addedCount = 0;
            foreach (var column in columnsToAdd)
            {
                if (!columnSet.Columns.Contains(column))
                {
                    columnSet.AddColumn(column);
                    addedCount++;
                }
            }

            if (addedCount > 0)
            {
                tracingService.Trace($"[BilingualPlugin-PreOp] Injected {addedCount} column(s) for Retrieve");
            }
        }

        /// <summary>
        /// Injects translation columns into a RetrieveMultiple request's Query
        /// </summary>
        private void InjectColumnsForRetrieveMultiple(IPluginExecutionContext context, List<string> columnsToAdd,
            ITracingService tracingService)
        {
            if (!context.InputParameters.Contains(PluginConstants.InputParameterQuery))
            {
                return;
            }

            var query = context.InputParameters[PluginConstants.InputParameterQuery];

            if (query is QueryExpression queryExpression)
            {
                InjectColumnsIntoQueryExpression(queryExpression, columnsToAdd, tracingService);
            }
            else if (query is FetchExpression fetchExpression)
            {
                InjectColumnsIntoFetchExpression(context, fetchExpression, columnsToAdd, tracingService);
            }
        }

        /// <summary>
        /// Injects columns into a QueryExpression's ColumnSet
        /// </summary>
        private void InjectColumnsIntoQueryExpression(QueryExpression queryExpression, List<string> columnsToAdd,
            ITracingService tracingService)
        {
            if (queryExpression.ColumnSet == null)
            {
                queryExpression.ColumnSet = new ColumnSet();
            }

            if (queryExpression.ColumnSet.AllColumns)
            {
                return;
            }

            int addedCount = 0;
            foreach (var column in columnsToAdd)
            {
                if (!queryExpression.ColumnSet.Columns.Contains(column))
                {
                    queryExpression.ColumnSet.AddColumn(column);
                    addedCount++;
                }
            }

            if (addedCount > 0)
            {
                tracingService.Trace($"[BilingualPlugin-PreOp] Injected {addedCount} column(s) into QueryExpression");
            }
        }

        /// <summary>
        /// Injects columns into a FetchExpression by modifying the FetchXml
        /// </summary>
        private void InjectColumnsIntoFetchExpression(IPluginExecutionContext context, FetchExpression fetchExpression,
            List<string> columnsToAdd, ITracingService tracingService)
        {
            if (string.IsNullOrEmpty(fetchExpression.Query))
            {
                return;
            }

            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(fetchExpression.Query);

                var entityNode = doc.SelectSingleNode("//entity");
                if (entityNode == null)
                {
                    return;
                }

                // Check if all-attributes is specified (equivalent to AllColumns)
                if (entityNode.SelectSingleNode("all-attributes") != null)
                {
                    return;
                }

                // Get existing attribute names
                var existingAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var attributeNodes = entityNode.SelectNodes("attribute");
                if (attributeNodes != null)
                {
                    foreach (XmlNode attrNode in attributeNodes)
                    {
                        var nameAttr = attrNode.Attributes?["name"];
                        if (nameAttr != null && !string.IsNullOrEmpty(nameAttr.Value))
                        {
                            existingAttributes.Add(nameAttr.Value);
                        }
                    }
                }

                // Add missing translation columns
                int addedCount = 0;
                foreach (var column in columnsToAdd)
                {
                    if (!existingAttributes.Contains(column))
                    {
                        var newAttribute = doc.CreateElement("attribute");
                        newAttribute.SetAttribute("name", column);

                        var lastAttribute = entityNode.SelectSingleNode("attribute[last()]");
                        if (lastAttribute != null)
                        {
                            entityNode.InsertAfter(newAttribute, lastAttribute);
                        }
                        else
                        {
                            entityNode.PrependChild(newAttribute);
                        }

                        addedCount++;
                    }
                }

                if (addedCount > 0)
                {
                    context.InputParameters[PluginConstants.InputParameterQuery] = new FetchExpression(doc.OuterXml);
                    tracingService.Trace($"[BilingualPlugin-PreOp] Injected {addedCount} attribute(s) into FetchXml");
                }
            }
            catch (XmlException ex)
            {
                tracingService.Trace($"[BilingualPlugin-PreOp] Error parsing FetchXml: {ex.Message}");
            }
        }

        #endregion

        #region PostOperation - Perform Translation

        /// <summary>
        /// PostOperation handler: Performs the actual translation of field values
        /// </summary>
        /// <param name="context">Plugin execution context</param>
        /// <param name="service">Organization service</param>
        /// <param name="configService">Configuration service for retrieving translation configs</param>
        /// <param name="lookupConfigs">Lookup configs for the main entity (may be null)</param>
        /// <param name="allEntitiesInQuery">Pre-computed list of all entities in query (main + linked), or null for Retrieve</param>
        /// <param name="tracingService">Tracing service for logging</param>
        private void ExecutePostOperation(IPluginExecutionContext context, IOrganizationService service,
            ConfigurationService configService, List<TranslationLookupConfig> lookupConfigs,
            List<string> allEntitiesInQuery, ITracingService tracingService)
        {
            // Early exit: Check if output parameters exist before creating service instances
            if (context.MessageName == PluginConstants.MessageRetrieve)
            {
                if (!context.OutputParameters.Contains(PluginConstants.OutputParameterBusinessEntity) ||
                    context.OutputParameters[PluginConstants.OutputParameterBusinessEntity] == null)
                {
                    return;
                }
            }
            else if (context.MessageName == PluginConstants.MessageRetrieveMultiple)
            {
                var collection = context.OutputParameters.Contains(PluginConstants.OutputParameterBusinessEntityCollection)
                    ? context.OutputParameters[PluginConstants.OutputParameterBusinessEntityCollection] as EntityCollection
                    : null;
                if (collection == null || collection.Entities.Count == 0)
                {
                    return;
                }
            }

            // Initialize additional services needed for translation
            var languageService = new LanguageService(service, tracingService);
            var translationService = new TranslationService(service, tracingService, configService);

            // Detect user language
            int languageCode = languageService.GetUserLanguageCode(context.InitiatingUserId, context);
            tracingService.Trace($"[BilingualPlugin-PostOp] User language code: {languageCode}");

            // Get output entities and apply translations
            if (context.MessageName == PluginConstants.MessageRetrieve)
            {
                ProcessRetrieve(context, translationService, lookupConfigs, languageCode, tracingService);
            }
            else if (context.MessageName == PluginConstants.MessageRetrieveMultiple)
            {
                // For RetrieveMultiple (views), we need to handle linked entities
                // Use the pre-computed list of entities, or extract if not provided
                if (allEntitiesInQuery == null)
                {
                    allEntitiesInQuery = ExtractAllEntitiesFromQuery(context, tracingService);
                }

                // If we have linked entities, get lookup configs for ALL entities in the query
                var allLookupConfigs = lookupConfigs;
                if (allEntitiesInQuery != null && allEntitiesInQuery.Count > 1)
                {
                    allLookupConfigs = configService.GetTranslationLookupConfigsForMultipleEntities(allEntitiesInQuery);
                }

                ProcessRetrieveMultiple(context, translationService, allLookupConfigs, languageCode, tracingService);
            }
        }

        #endregion

        /// <summary>
        /// Processes a Retrieve message (single entity)
        /// </summary>
        private void ProcessRetrieve(IPluginExecutionContext context, TranslationService translationService,
            List<TranslationLookupConfig> configs, int languageCode,
            ITracingService tracingService)
        {
            if (!context.OutputParameters.Contains(PluginConstants.OutputParameterBusinessEntity))
            {
                return;
            }

            var entity = context.OutputParameters[PluginConstants.OutputParameterBusinessEntity] as Entity;
            if (entity == null)
            {
                return;
            }

            translationService.TranslateEntity(entity, languageCode, configs);
            context.OutputParameters[PluginConstants.OutputParameterBusinessEntity] = entity;
        }

        /// <summary>
        /// Processes a RetrieveMultiple message (entity collection)
        /// </summary>
        private void ProcessRetrieveMultiple(IPluginExecutionContext context, TranslationService translationService,
            List<TranslationLookupConfig> configs, int languageCode,
            ITracingService tracingService)
        {
            if (!context.OutputParameters.Contains(PluginConstants.OutputParameterBusinessEntityCollection))
            {
                return;
            }

            var collection = context.OutputParameters[PluginConstants.OutputParameterBusinessEntityCollection] as EntityCollection;
            if (collection == null || collection.Entities.Count == 0)
            {
                return;
            }

            tracingService.Trace($"[BilingualPlugin-PostOp] Translating {collection.Entities.Count} record(s)");

            translationService.TranslateEntityCollection(collection, languageCode, configs);
            context.OutputParameters[PluginConstants.OutputParameterBusinessEntityCollection] = collection;
        }

        #region Query Entity Extraction

        /// <summary>
        /// Extracts all entity names from a query (main entity + linked entities).
        /// This is used to get translation configs for all entities in a view query.
        /// </summary>
        /// <param name="context">The plugin execution context</param>
        /// <param name="tracingService">Tracing service for logging</param>
        /// <returns>List of entity names found in the query</returns>
        private List<string> ExtractAllEntitiesFromQuery(IPluginExecutionContext context, ITracingService tracingService)
        {
            var entities = new List<string>();

            if (context.MessageName != PluginConstants.MessageRetrieveMultiple ||
                !context.InputParameters.Contains(PluginConstants.InputParameterQuery))
            {
                return entities;
            }

            var query = context.InputParameters[PluginConstants.InputParameterQuery];

            if (query is QueryExpression queryExpression)
            {
                entities = ExtractEntitiesFromQueryExpression(queryExpression, tracingService);
            }
            else if (query is FetchExpression fetchExpression)
            {
                entities = ExtractEntitiesFromFetchXml(fetchExpression.Query, tracingService);
            }

            return entities;
        }

        /// <summary>
        /// Extracts all entity names from a QueryExpression (main entity + linked entities)
        /// </summary>
        private List<string> ExtractEntitiesFromQueryExpression(QueryExpression queryExpression, ITracingService tracingService)
        {
            var entities = new List<string>();

            if (queryExpression == null)
                return entities;

            if (!string.IsNullOrEmpty(queryExpression.EntityName))
            {
                entities.Add(queryExpression.EntityName);
            }

            ExtractLinkedEntitiesFromQueryExpression(queryExpression.LinkEntities, entities);

            if (entities.Count > 1)
            {
                tracingService.Trace($"[BilingualPlugin] Query entities: {string.Join(", ", entities)}");
            }

            return entities;
        }

        /// <summary>
        /// Recursively extracts linked entity names from a QueryExpression
        /// </summary>
        private void ExtractLinkedEntitiesFromQueryExpression(DataCollection<LinkEntity> linkEntities,
            List<string> entities)
        {
            if (linkEntities == null || linkEntities.Count == 0)
                return;

            foreach (var linkEntity in linkEntities)
            {
                if (!string.IsNullOrEmpty(linkEntity.LinkToEntityName) &&
                    !entities.Contains(linkEntity.LinkToEntityName))
                {
                    entities.Add(linkEntity.LinkToEntityName);
                }

                ExtractLinkedEntitiesFromQueryExpression(linkEntity.LinkEntities, entities);
            }
        }

        /// <summary>
        /// Extracts all entity names from FetchXml (main entity + linked entities)
        /// </summary>
        private List<string> ExtractEntitiesFromFetchXml(string fetchXml, ITracingService tracingService)
        {
            var entities = new List<string>();

            if (string.IsNullOrEmpty(fetchXml))
                return entities;

            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(fetchXml);

                var entityNode = doc.SelectSingleNode("//fetch/entity");
                if (entityNode != null)
                {
                    var entityName = entityNode.Attributes?["name"]?.Value;
                    if (!string.IsNullOrEmpty(entityName))
                    {
                        entities.Add(entityName);
                    }
                }

                var linkEntityNodes = doc.SelectNodes("//link-entity");
                if (linkEntityNodes != null)
                {
                    foreach (XmlNode linkNode in linkEntityNodes)
                    {
                        var linkedEntityName = linkNode.Attributes?["name"]?.Value;
                        if (!string.IsNullOrEmpty(linkedEntityName) && !entities.Contains(linkedEntityName))
                        {
                            entities.Add(linkedEntityName);
                        }
                    }
                }

                if (entities.Count > 1)
                {
                    tracingService.Trace($"[BilingualPlugin] Query entities: {string.Join(", ", entities)}");
                }
            }
            catch (XmlException ex)
            {
                tracingService.Trace($"[BilingualPlugin] Error parsing FetchXml: {ex.Message}");
            }

            return entities;
        }

        #endregion
    }
}
