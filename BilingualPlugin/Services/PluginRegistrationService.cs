using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using BilingualPlugin.Constants;

namespace BilingualPlugin.Services
{
    /// <summary>
    /// Service for managing plugin step registration programmatically
    /// Handles creation, update, and deletion of SdkMessageProcessingStep records
    /// </summary>
    public class PluginRegistrationService
    {
        private readonly IOrganizationService _service;
        private readonly ITracingService _tracingService;

        // Cache for SDK Message and Plugin Type lookups
        private Guid? _retrieveMessageId;
        private Guid? _retrieveMultipleMessageId;
        private Guid? _pluginTypeId;
        private readonly Dictionary<string, Guid> _messageFilterCache = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Initializes a new instance of the PluginRegistrationService class
        /// </summary>
        /// <param name="service">Organization service (should use elevated privileges)</param>
        /// <param name="tracingService">Tracing service for logging</param>
        public PluginRegistrationService(IOrganizationService service, ITracingService tracingService)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _tracingService = tracingService;
        }

        /// <summary>
        /// Ensures plugin steps exist for the specified entity's Retrieve and RetrieveMultiple messages.
        /// Creates either 2 or 4 steps depending on whether PreOperation is needed:
        /// - Retrieve PreOperation (for column injection) - only if includePreOperation is true
        /// - Retrieve PostOperation (for translation)
        /// - RetrieveMultiple PreOperation (for column injection) - only if includePreOperation is true
        /// - RetrieveMultiple PostOperation (for translation)
        ///
        /// PreOperation is only needed when the entity has a Translation Table config (for primary name field injection).
        /// Entities with only Translation Lookup configs (no table config) only need PostOperation steps
        /// because lookup translations retrieve target entities separately.
        /// </summary>
        /// <param name="entityLogicalName">The entity logical name to register steps for</param>
        /// <param name="includePreOperation">If true, registers PreOperation steps for column injection.
        /// Set to true when entity has a Translation Table config, false when it only has Translation Lookup configs.</param>
        public void EnsurePluginStepsExist(string entityLogicalName, bool includePreOperation = true)
        {
            if (string.IsNullOrEmpty(entityLogicalName))
            {
                throw new ArgumentException("Entity logical name cannot be null or empty", nameof(entityLogicalName));
            }

            string stepDescription = includePreOperation ? "4 (PreOp + PostOp)" : "2 (PostOp only)";
            Trace($"Ensuring plugin steps exist for entity: {entityLogicalName} - registering {stepDescription} steps");

            try
            {
                // Get required IDs
                Guid pluginTypeId = GetPluginTypeId();
                Guid retrieveMessageId = GetRetrieveMessageId();
                Guid retrieveMultipleMessageId = GetRetrieveMultipleMessageId();
                Guid retrieveFilterId = GetMessageFilterId(entityLogicalName, retrieveMessageId);
                Guid retrieveMultipleFilterId = GetMessageFilterId(entityLogicalName, retrieveMultipleMessageId);

                // Ensure Retrieve PreOperation step exists (for column injection) - only if entity has table config
                if (includePreOperation)
                {
                    EnsureStepExists(entityLogicalName, PluginConstants.MessageRetrieve, pluginTypeId,
                        retrieveMessageId, retrieveFilterId, PluginConstants.StagePreOperation);
                }

                // Ensure Retrieve PostOperation step exists (for translation) - always needed
                EnsureStepExists(entityLogicalName, PluginConstants.MessageRetrieve, pluginTypeId,
                    retrieveMessageId, retrieveFilterId, PluginConstants.StagePostOperation);

                // Ensure RetrieveMultiple PreOperation step exists (for column injection) - only if entity has table config
                if (includePreOperation)
                {
                    EnsureStepExists(entityLogicalName, PluginConstants.MessageRetrieveMultiple, pluginTypeId,
                        retrieveMultipleMessageId, retrieveMultipleFilterId, PluginConstants.StagePreOperation);
                }

                // Ensure RetrieveMultiple PostOperation step exists (for translation) - always needed
                EnsureStepExists(entityLogicalName, PluginConstants.MessageRetrieveMultiple, pluginTypeId,
                    retrieveMultipleMessageId, retrieveMultipleFilterId, PluginConstants.StagePostOperation);

                Trace($"Successfully ensured {stepDescription} plugin steps exist for entity: {entityLogicalName}");
            }
            catch (Exception ex)
            {
                Trace($"Error ensuring plugin steps for entity {entityLogicalName}: {ex.Message}");
                throw new InvalidPluginExecutionException(
                    $"Failed to ensure plugin steps for entity {entityLogicalName}: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Ensures PreOperation plugin steps exist for the specified entity.
        /// This is called when a Translation Table config is created/updated for an entity that
        /// previously only had Translation Lookup configs (and thus only PostOperation steps).
        /// </summary>
        /// <param name="entityLogicalName">The entity logical name to register PreOperation steps for</param>
        public void EnsurePreOperationStepsExist(string entityLogicalName)
        {
            if (string.IsNullOrEmpty(entityLogicalName))
            {
                throw new ArgumentException("Entity logical name cannot be null or empty", nameof(entityLogicalName));
            }

            Trace($"Ensuring PreOperation steps exist for entity: {entityLogicalName}");

            try
            {
                // Get required IDs
                Guid pluginTypeId = GetPluginTypeId();
                Guid retrieveMessageId = GetRetrieveMessageId();
                Guid retrieveMultipleMessageId = GetRetrieveMultipleMessageId();
                Guid retrieveFilterId = GetMessageFilterId(entityLogicalName, retrieveMessageId);
                Guid retrieveMultipleFilterId = GetMessageFilterId(entityLogicalName, retrieveMultipleMessageId);

                // Ensure Retrieve PreOperation step exists
                EnsureStepExists(entityLogicalName, PluginConstants.MessageRetrieve, pluginTypeId,
                    retrieveMessageId, retrieveFilterId, PluginConstants.StagePreOperation);

                // Ensure RetrieveMultiple PreOperation step exists
                EnsureStepExists(entityLogicalName, PluginConstants.MessageRetrieveMultiple, pluginTypeId,
                    retrieveMultipleMessageId, retrieveMultipleFilterId, PluginConstants.StagePreOperation);

                Trace($"Successfully ensured PreOperation steps exist for entity: {entityLogicalName}");
            }
            catch (Exception ex)
            {
                Trace($"Error ensuring PreOperation steps for entity {entityLogicalName}: {ex.Message}");
                throw new InvalidPluginExecutionException(
                    $"Failed to ensure PreOperation steps for entity {entityLogicalName}: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Removes plugin steps for the specified entity if no translation configurations exist
        /// Checks both Translation Lookup configs (where entity is the source) and
        /// Translation Table configs (where entity is the target)
        /// </summary>
        /// <param name="entityLogicalName">The entity logical name to remove steps for</param>
        public void RemovePluginStepsIfNoConfigs(string entityLogicalName)
        {
            if (string.IsNullOrEmpty(entityLogicalName))
            {
                throw new ArgumentException("Entity logical name cannot be null or empty", nameof(entityLogicalName));
            }

            Trace($"Checking if plugin steps should be removed for entity: {entityLogicalName}");

            try
            {
                // Check if any active translation lookup configs exist where this entity is the source
                var lookupConfigQuery = new QueryExpression(PluginConstants.TranslationLookupEntity)
                {
                    ColumnSet = new ColumnSet(PluginConstants.TranslationLookupId),
                    Criteria = new FilterExpression
                    {
                        Conditions =
                        {
                            new ConditionExpression(PluginConstants.TranslationLookupSourceEntity,
                                ConditionOperator.Equal, entityLogicalName),
                            new ConditionExpression(PluginConstants.StateCode,
                                ConditionOperator.Equal, 0) // Active only
                        }
                    },
                    TopCount = 1
                };

                var lookupConfigs = _service.RetrieveMultiple(lookupConfigQuery);

                if (lookupConfigs.Entities.Count > 0)
                {
                    Trace($"Found active Translation Lookup config(s) for source entity {entityLogicalName}, keeping plugin steps");
                    return;
                }

                // Check if any active translation table configs exist where this entity is the target
                var tableConfigQuery = new QueryExpression(PluginConstants.TranslationTableEntity)
                {
                    ColumnSet = new ColumnSet(PluginConstants.TranslationTableId),
                    Criteria = new FilterExpression
                    {
                        Conditions =
                        {
                            new ConditionExpression(PluginConstants.TranslationTableTargetEntity,
                                ConditionOperator.Equal, entityLogicalName),
                            new ConditionExpression(PluginConstants.StateCode,
                                ConditionOperator.Equal, 0) // Active only
                        }
                    },
                    TopCount = 1
                };

                var tableConfigs = _service.RetrieveMultiple(tableConfigQuery);

                if (tableConfigs.Entities.Count > 0)
                {
                    Trace($"Found active Translation Table config(s) for target entity {entityLogicalName}, keeping plugin steps");
                    return;
                }

                // No configs found in either table, remove the steps
                Trace($"No active configs found for {entityLogicalName}, removing plugin steps");
                RemovePluginSteps(entityLogicalName);
            }
            catch (Exception ex)
            {
                Trace($"Error checking/removing plugin steps for entity {entityLogicalName}: {ex.Message}");
                throw new InvalidPluginExecutionException(
                    $"Failed to check/remove plugin steps for entity {entityLogicalName}: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Removes all plugin steps (both PreOperation and PostOperation) for the specified entity
        /// </summary>
        /// <param name="entityLogicalName">The entity logical name to remove steps for</param>
        private void RemovePluginSteps(string entityLogicalName)
        {
            Trace($"Removing all plugin steps (PreOp and PostOp) for entity: {entityLogicalName}");

            try
            {
                // Get plugin type ID
                Guid pluginTypeId = GetPluginTypeId();

                // Query for existing steps for this entity and plugin type
                var stepQuery = new QueryExpression(PluginConstants.SdkMessageProcessingStepEntity)
                {
                    ColumnSet = new ColumnSet(PluginConstants.SdkMessageProcessingStepId),
                    Criteria = new FilterExpression
                    {
                        Conditions =
                        {
                            new ConditionExpression(PluginConstants.StepPluginTypeId,
                                ConditionOperator.Equal, pluginTypeId)
                        }
                    },
                    LinkEntities =
                    {
                        new LinkEntity
                        {
                            LinkFromAttributeName = PluginConstants.StepSdkMessageFilterId,
                            LinkToEntityName = PluginConstants.SdkMessageFilterEntity,
                            LinkToAttributeName = PluginConstants.SdkMessageFilterId,
                            JoinOperator = JoinOperator.Inner,
                            LinkCriteria = new FilterExpression
                            {
                                Conditions =
                                {
                                    new ConditionExpression(PluginConstants.SdkMessageFilterPrimaryObjectTypeCode,
                                        ConditionOperator.Equal, entityLogicalName)
                                }
                            }
                        }
                    }
                };

                var steps = _service.RetrieveMultiple(stepQuery);

                foreach (var step in steps.Entities)
                {
                    Trace($"Deleting step: {step.Id}");
                    _service.Delete(PluginConstants.SdkMessageProcessingStepEntity, step.Id);
                }

                Trace($"Successfully removed {steps.Entities.Count} plugin step(s) for entity: {entityLogicalName}");
            }
            catch (Exception ex)
            {
                Trace($"Error removing plugin steps for entity {entityLogicalName}: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Ensures a specific plugin step exists for the given stage, creating it if necessary
        /// </summary>
        /// <param name="entityLogicalName">The entity logical name</param>
        /// <param name="messageName">The message name (Retrieve or RetrieveMultiple)</param>
        /// <param name="pluginTypeId">The plugin type ID</param>
        /// <param name="messageId">The SDK message ID</param>
        /// <param name="messageFilterId">The SDK message filter ID</param>
        /// <param name="stage">The pipeline stage (PreOperation or PostOperation)</param>
        private void EnsureStepExists(string entityLogicalName, string messageName,
            Guid pluginTypeId, Guid messageId, Guid messageFilterId, int stage)
        {
            string stageName = GetStageName(stage);
            Trace($"Ensuring step exists: {messageName} {stageName} on {entityLogicalName}");

            // Check if step already exists for this specific stage
            var stepQuery = new QueryExpression(PluginConstants.SdkMessageProcessingStepEntity)
            {
                ColumnSet = new ColumnSet(PluginConstants.SdkMessageProcessingStepId),
                Criteria = new FilterExpression
                {
                    Conditions =
                    {
                        new ConditionExpression(PluginConstants.StepPluginTypeId,
                            ConditionOperator.Equal, pluginTypeId),
                        new ConditionExpression(PluginConstants.StepSdkMessageId,
                            ConditionOperator.Equal, messageId),
                        new ConditionExpression(PluginConstants.StepSdkMessageFilterId,
                            ConditionOperator.Equal, messageFilterId),
                        new ConditionExpression(PluginConstants.StepStage,
                            ConditionOperator.Equal, stage)
                    }
                },
                TopCount = 1
            };

            var existingSteps = _service.RetrieveMultiple(stepQuery);

            if (existingSteps.Entities.Count > 0)
            {
                Trace($"Step already exists: {messageName} {stageName} on {entityLogicalName}");
                return;
            }

            // Create the step with stage-specific naming
            // Note: stage and mode are OptionSet fields and require OptionSetValue wrapper
            string stepDescription = stage == PluginConstants.StagePreOperation
                ? $"Injects translation columns into query for {entityLogicalName}"
                : $"Translates lookup field display names for {entityLogicalName} based on user language";

            var step = new Entity(PluginConstants.SdkMessageProcessingStepEntity)
            {
                [PluginConstants.StepName] = $"BilingualPlugin: {messageName} {entityLogicalName} ({stageName})",
                [PluginConstants.StepDescription] = stepDescription,
                [PluginConstants.StepPluginTypeId] = new EntityReference(PluginConstants.PluginTypeEntity, pluginTypeId),
                [PluginConstants.StepSdkMessageId] = new EntityReference(PluginConstants.SdkMessageEntity, messageId),
                [PluginConstants.StepSdkMessageFilterId] = new EntityReference(PluginConstants.SdkMessageFilterEntity, messageFilterId),
                [PluginConstants.StepStage] = new OptionSetValue(stage),
                [PluginConstants.StepMode] = new OptionSetValue(PluginConstants.ModeSynchronous),
                [PluginConstants.StepRank] = 1
            };

            Guid stepId = _service.Create(step);
            Trace($"Created new step: {stepId} for {messageName} {stageName} on {entityLogicalName}");
        }

        /// <summary>
        /// Gets the human-readable stage name for logging and step naming
        /// </summary>
        /// <param name="stage">The pipeline stage value</param>
        /// <returns>The stage name (PreOp, PostOp, etc.)</returns>
        private static string GetStageName(int stage)
        {
            switch (stage)
            {
                case PluginConstants.StagePreValidation:
                    return "PreValidation";
                case PluginConstants.StagePreOperation:
                    return "PreOp";
                case PluginConstants.StagePostOperation:
                    return "PostOp";
                default:
                    return $"Stage{stage}";
            }
        }

        /// <summary>
        /// Gets the Plugin Type ID for the bilingual plugin
        /// </summary>
        private Guid GetPluginTypeId()
        {
            if (_pluginTypeId.HasValue)
                return _pluginTypeId.Value;

            Trace("Retrieving plugin type ID");

            var query = new QueryExpression(PluginConstants.PluginTypeEntity)
            {
                ColumnSet = new ColumnSet(PluginConstants.PluginTypeId),
                Criteria = new FilterExpression
                {
                    Conditions =
                    {
                        new ConditionExpression(PluginConstants.PluginTypeName,
                            ConditionOperator.Equal, PluginConstants.BilingualPluginTypeName)
                    }
                },
                TopCount = 1
            };

            var results = _service.RetrieveMultiple(query);

            if (results.Entities.Count == 0)
            {
                throw new InvalidPluginExecutionException(
                    $"Plugin type not found: {PluginConstants.BilingualPluginTypeName}. " +
                    "Ensure the plugin assembly is registered in Dataverse.");
            }

            _pluginTypeId = results.Entities[0].Id;
            Trace($"Plugin type ID: {_pluginTypeId}");

            return _pluginTypeId.Value;
        }

        /// <summary>
        /// Gets the SDK Message ID for Retrieve message
        /// </summary>
        private Guid GetRetrieveMessageId()
        {
            if (_retrieveMessageId.HasValue)
                return _retrieveMessageId.Value;

            _retrieveMessageId = GetMessageId(PluginConstants.MessageRetrieve);
            return _retrieveMessageId.Value;
        }

        /// <summary>
        /// Gets the SDK Message ID for RetrieveMultiple message
        /// </summary>
        private Guid GetRetrieveMultipleMessageId()
        {
            if (_retrieveMultipleMessageId.HasValue)
                return _retrieveMultipleMessageId.Value;

            _retrieveMultipleMessageId = GetMessageId(PluginConstants.MessageRetrieveMultiple);
            return _retrieveMultipleMessageId.Value;
        }

        /// <summary>
        /// Gets the SDK Message ID for a specific message name
        /// </summary>
        private Guid GetMessageId(string messageName)
        {
            Trace($"Retrieving message ID for: {messageName}");

            var query = new QueryExpression(PluginConstants.SdkMessageEntity)
            {
                ColumnSet = new ColumnSet(PluginConstants.SdkMessageId),
                Criteria = new FilterExpression
                {
                    Conditions =
                    {
                        new ConditionExpression(PluginConstants.SdkMessageName,
                            ConditionOperator.Equal, messageName)
                    }
                },
                TopCount = 1
            };

            var results = _service.RetrieveMultiple(query);

            if (results.Entities.Count == 0)
            {
                throw new InvalidPluginExecutionException($"SDK Message not found: {messageName}");
            }

            Guid messageId = results.Entities[0].Id;
            Trace($"Message ID for {messageName}: {messageId}");

            return messageId;
        }

        /// <summary>
        /// Gets the SDK Message Filter ID for a specific entity and message
        /// </summary>
        private Guid GetMessageFilterId(string entityLogicalName, Guid messageId)
        {
            string cacheKey = $"{entityLogicalName}_{messageId}";

            if (_messageFilterCache.ContainsKey(cacheKey))
                return _messageFilterCache[cacheKey];

            Trace($"Retrieving message filter ID for entity: {entityLogicalName}");

            var query = new QueryExpression(PluginConstants.SdkMessageFilterEntity)
            {
                ColumnSet = new ColumnSet(PluginConstants.SdkMessageFilterId),
                Criteria = new FilterExpression
                {
                    Conditions =
                    {
                        new ConditionExpression(PluginConstants.SdkMessageFilterPrimaryObjectTypeCode,
                            ConditionOperator.Equal, entityLogicalName),
                        new ConditionExpression(PluginConstants.SdkMessageId,
                            ConditionOperator.Equal, messageId)
                    }
                },
                TopCount = 1
            };

            var results = _service.RetrieveMultiple(query);

            if (results.Entities.Count == 0)
            {
                throw new InvalidPluginExecutionException(
                    $"SDK Message Filter not found for entity: {entityLogicalName}. " +
                    "This entity may not support the Retrieve/RetrieveMultiple messages.");
            }

            Guid filterId = results.Entities[0].Id;
            _messageFilterCache[cacheKey] = filterId;
            Trace($"Message filter ID for {entityLogicalName}: {filterId}");

            return filterId;
        }

        /// <summary>
        /// Writes a trace message
        /// </summary>
        private void Trace(string message)
        {
            _tracingService?.Trace($"[PluginRegistrationService] {message}");
        }
    }
}
