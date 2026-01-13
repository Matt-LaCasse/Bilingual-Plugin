using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using BilingualPlugin.Constants;
using BilingualPlugin.Services;

namespace BilingualPlugin
{
    /// <summary>
    /// Plugin Step Manager
    /// Automatically manages plugin step registration based on translation configuration records.
    /// Registers/unregisters Retrieve and RetrieveMultiple steps for entities as translation configs are created/deleted.
    ///
    /// This plugin should be registered on:
    /// 1. mlac_translationlookup entity for:
    ///    - Create (PostOperation, Synchronous)
    ///    - Update (PostOperation, Synchronous) - monitoring mlac_sourceentitylogicalname field
    ///    - Delete (PostOperation, Synchronous)
    /// 2. mlac_translationtable entity for:
    ///    - Create (PostOperation, Synchronous) - registers steps for target entity even without lookup configs
    ///    - Update (PostOperation, Synchronous) - monitoring mlac_targetentitylogicalname field
    ///    - Delete (PostOperation, Synchronous)
    /// </summary>
    public class PluginStepManager : PluginBase
    {
        public PluginStepManager(string unsecureConfiguration, string secureConfiguration)
            : base(typeof(PluginStepManager))
        {
            // No custom configuration needed for this plugin
        }

        /// <summary>
        /// Entry point for the plugin step manager
        /// </summary>
        /// <param name="localPluginContext">The plugin context containing services and execution details</param>
        protected override void ExecuteDataversePlugin(ILocalPluginContext localPluginContext)
        {
            if (localPluginContext == null)
            {
                throw new ArgumentNullException(nameof(localPluginContext));
            }

            var context = localPluginContext.PluginExecutionContext;
            var tracingService = localPluginContext.TracingService;

            try
            {
                tracingService.Trace($"[PluginStepManager] Started - Message: {context.MessageName}, Entity: {context.PrimaryEntityName}, Depth: {context.Depth}");

                // Prevent infinite loops - only run at depth 1
                if (context.Depth > 1)
                {
                    tracingService.Trace($"[PluginStepManager] Skipping - Depth {context.Depth} exceeds limit");
                    return;
                }

                // Validate entity type - handle both Translation Lookup and Translation Table entities
                bool isTranslationLookup = context.PrimaryEntityName.Equals(PluginConstants.TranslationLookupEntity, StringComparison.OrdinalIgnoreCase);
                bool isTranslationTable = context.PrimaryEntityName.Equals(PluginConstants.TranslationTableEntity, StringComparison.OrdinalIgnoreCase);

                if (!isTranslationLookup && !isTranslationTable)
                {
                    tracingService.Trace($"[PluginStepManager] Skipping - Wrong entity: {context.PrimaryEntityName}");
                    return;
                }

                // Validate message
                if (context.MessageName != "Create" &&
                    context.MessageName != "Update" &&
                    context.MessageName != "Delete")
                {
                    tracingService.Trace($"[PluginStepManager] Skipping - Message {context.MessageName} not supported");
                    return;
                }

                // Use elevated service for plugin registration operations (requires System Administrator privileges)
                var elevatedService = localPluginContext.PluginUserService;
                var registrationService = new PluginRegistrationService(elevatedService, tracingService);

                // Route to appropriate handler based on entity type
                if (isTranslationLookup)
                {
                    HandleTranslationLookup(context, registrationService, elevatedService, tracingService);
                }
                else if (isTranslationTable)
                {
                    HandleTranslationTable(context, registrationService, elevatedService, tracingService);
                }

                tracingService.Trace("[PluginStepManager] Completed successfully");
            }
            catch (Exception ex)
            {
                tracingService.Trace($"[PluginStepManager] Error: {ex.Message}");
                tracingService.Trace($"[PluginStepManager] Stack Trace: {ex.StackTrace}");

                // Throw a user-friendly error message
                throw new InvalidPluginExecutionException(
                    $"Failed to manage plugin steps: {ex.Message}. " +
                    "Please ensure the plugin is registered with System Administrator privileges.", ex);
            }
        }

        /// <summary>
        /// Handles Translation Lookup (mlac_translationlookup) entity events
        /// Manages plugin steps based on source entity configurations
        /// </summary>
        private void HandleTranslationLookup(IPluginExecutionContext context, PluginRegistrationService registrationService,
            IOrganizationService service, ITracingService tracingService)
        {
            tracingService.Trace("[PluginStepManager] Processing Translation Lookup entity");

            switch (context.MessageName)
            {
                case "Create":
                    HandleLookupCreate(context, registrationService, service, tracingService);
                    break;

                case "Update":
                    HandleLookupUpdate(context, registrationService, service, tracingService);
                    break;

                case "Delete":
                    HandleLookupDelete(context, registrationService, service, tracingService);
                    break;
            }
        }

        /// <summary>
        /// Handles Translation Table (mlac_translationtable) entity events
        /// Manages plugin steps based on target entity configurations
        /// This ensures target entities get plugin steps even without lookup configurations,
        /// supporting primary name field translation when opening records directly
        /// </summary>
        private void HandleTranslationTable(IPluginExecutionContext context, PluginRegistrationService registrationService,
            IOrganizationService service, ITracingService tracingService)
        {
            tracingService.Trace("[PluginStepManager] Processing Translation Table entity");

            switch (context.MessageName)
            {
                case "Create":
                    HandleTableCreate(context, registrationService, tracingService);
                    break;

                case "Update":
                    HandleTableUpdate(context, registrationService, service, tracingService);
                    break;

                case "Delete":
                    HandleTableDelete(context, registrationService, tracingService);
                    break;
            }
        }

        #region Translation Lookup Handlers

        /// <summary>
        /// Handles Create message for Translation Lookup - ensures plugin steps exist for the source entity.
        /// PreOperation steps are only registered if the source entity has a Translation Table config.
        /// </summary>
        private void HandleLookupCreate(IPluginExecutionContext context, PluginRegistrationService registrationService,
            IOrganizationService service, ITracingService tracingService)
        {
            tracingService.Trace("[PluginStepManager] Handling Lookup Create");

            // Get the target entity (the newly created translation lookup config)
            if (!context.InputParameters.Contains("Target") ||
                !(context.InputParameters["Target"] is Entity target))
            {
                tracingService.Trace("[PluginStepManager] No target entity found");
                return;
            }

            // Get the source entity name
            string sourceEntity = target.GetAttributeValue<string>(PluginConstants.TranslationLookupSourceEntity);

            if (string.IsNullOrEmpty(sourceEntity))
            {
                tracingService.Trace("[PluginStepManager] No source entity specified in config");
                return;
            }

            // Check if the source entity has a Translation Table config
            // This determines whether we need PreOperation steps for column injection
            bool hasTableConfig = HasTranslationTableConfig(service, sourceEntity, tracingService);

            tracingService.Trace($"[PluginStepManager] Creating plugin steps for source entity: {sourceEntity} (hasTableConfig: {hasTableConfig})");

            // Ensure plugin steps exist for this entity
            // Only include PreOperation steps if the source entity has a Translation Table config
            registrationService.EnsurePluginStepsExist(sourceEntity, includePreOperation: hasTableConfig);

            tracingService.Trace($"[PluginStepManager] Successfully processed Lookup Create for entity: {sourceEntity}");
        }

        /// <summary>
        /// Handles Update message for Translation Lookup - manages plugin steps if source entity changed.
        /// PreOperation steps are only registered if the source entity has a Translation Table config.
        /// </summary>
        private void HandleLookupUpdate(IPluginExecutionContext context, PluginRegistrationService registrationService,
            IOrganizationService service, ITracingService tracingService)
        {
            tracingService.Trace("[PluginStepManager] Handling Lookup Update");

            // Get the target entity (the updated fields)
            if (!context.InputParameters.Contains("Target") ||
                !(context.InputParameters["Target"] is Entity target))
            {
                tracingService.Trace("[PluginStepManager] No target entity found");
                return;
            }

            // Check if source entity field was updated
            if (!target.Contains(PluginConstants.TranslationLookupSourceEntity))
            {
                tracingService.Trace("[PluginStepManager] Source entity not updated, skipping");
                return;
            }

            string newSourceEntity = target.GetAttributeValue<string>(PluginConstants.TranslationLookupSourceEntity);

            // Get the pre-image to find the old source entity
            string oldSourceEntity = null;
            if (context.PreEntityImages.Contains("PreImage") &&
                context.PreEntityImages["PreImage"] is Entity preImage)
            {
                oldSourceEntity = preImage.GetAttributeValue<string>(PluginConstants.TranslationLookupSourceEntity);
                tracingService.Trace($"[PluginStepManager] Old source entity: {oldSourceEntity}, New source entity: {newSourceEntity}");
            }

            // If source entity changed, manage steps for both old and new entities
            if (!string.IsNullOrEmpty(oldSourceEntity) &&
                !oldSourceEntity.Equals(newSourceEntity, StringComparison.OrdinalIgnoreCase))
            {
                // Remove steps for old entity if no other configs exist
                tracingService.Trace($"[PluginStepManager] Source entity changed, checking old entity: {oldSourceEntity}");
                registrationService.RemovePluginStepsIfNoConfigs(oldSourceEntity);
            }

            // Ensure steps exist for new entity
            if (!string.IsNullOrEmpty(newSourceEntity))
            {
                // Check if the new source entity has a Translation Table config
                bool hasTableConfig = HasTranslationTableConfig(service, newSourceEntity, tracingService);

                tracingService.Trace($"[PluginStepManager] Ensuring steps exist for new entity: {newSourceEntity} (hasTableConfig: {hasTableConfig})");
                registrationService.EnsurePluginStepsExist(newSourceEntity, includePreOperation: hasTableConfig);
            }

            tracingService.Trace("[PluginStepManager] Successfully processed Lookup Update");
        }

        /// <summary>
        /// Handles Delete message for Translation Lookup - removes plugin steps if no other configs exist for the entity
        /// </summary>
        private void HandleLookupDelete(IPluginExecutionContext context, PluginRegistrationService registrationService,
            IOrganizationService service, ITracingService tracingService)
        {
            tracingService.Trace("[PluginStepManager] Handling Lookup Delete");

            // Get the pre-image (deleted entity data)
            if (!context.PreEntityImages.Contains("PreImage") ||
                !(context.PreEntityImages["PreImage"] is Entity preImage))
            {
                tracingService.Trace("[PluginStepManager] No pre-image found, cannot determine source entity");
                return;
            }

            // Get the source entity name from the deleted record
            string sourceEntity = preImage.GetAttributeValue<string>(PluginConstants.TranslationLookupSourceEntity);

            if (string.IsNullOrEmpty(sourceEntity))
            {
                tracingService.Trace("[PluginStepManager] No source entity in deleted record");
                return;
            }

            tracingService.Trace($"[PluginStepManager] Checking if plugin steps should be removed for source entity: {sourceEntity}");

            // Check if any other configs exist, remove steps if not
            registrationService.RemovePluginStepsIfNoConfigs(sourceEntity);

            tracingService.Trace($"[PluginStepManager] Successfully processed Lookup Delete for entity: {sourceEntity}");
        }

        #endregion

        #region Translation Table Handlers

        /// <summary>
        /// Handles Create message for Translation Table - ensures plugin steps exist for the target entity
        /// This enables primary name field translation when a user opens a record directly,
        /// even if no lookup configurations point to this entity
        /// </summary>
        private void HandleTableCreate(IPluginExecutionContext context, PluginRegistrationService registrationService,
            ITracingService tracingService)
        {
            tracingService.Trace("[PluginStepManager] Handling Table Create");

            // Get the target entity (the newly created translation table config)
            if (!context.InputParameters.Contains("Target") ||
                !(context.InputParameters["Target"] is Entity target))
            {
                tracingService.Trace("[PluginStepManager] No target entity found");
                return;
            }

            // Get the target entity logical name from the Translation Table record
            string targetEntity = target.GetAttributeValue<string>(PluginConstants.TranslationTableTargetEntity);

            if (string.IsNullOrEmpty(targetEntity))
            {
                tracingService.Trace("[PluginStepManager] No target entity specified in Translation Table config");
                return;
            }

            tracingService.Trace($"[PluginStepManager] Creating plugin steps for target entity: {targetEntity}");

            // Ensure plugin steps exist for this target entity
            registrationService.EnsurePluginStepsExist(targetEntity);

            tracingService.Trace($"[PluginStepManager] Successfully processed Table Create for target entity: {targetEntity}");
        }

        /// <summary>
        /// Handles Update message for Translation Table - manages plugin steps if target entity changed
        /// </summary>
        private void HandleTableUpdate(IPluginExecutionContext context, PluginRegistrationService registrationService,
            IOrganizationService service, ITracingService tracingService)
        {
            tracingService.Trace("[PluginStepManager] Handling Table Update");

            // Get the target entity (the updated fields)
            if (!context.InputParameters.Contains("Target") ||
                !(context.InputParameters["Target"] is Entity target))
            {
                tracingService.Trace("[PluginStepManager] No target entity found");
                return;
            }

            // Check if target entity field was updated
            if (!target.Contains(PluginConstants.TranslationTableTargetEntity))
            {
                tracingService.Trace("[PluginStepManager] Target entity not updated, skipping");
                return;
            }

            string newTargetEntity = target.GetAttributeValue<string>(PluginConstants.TranslationTableTargetEntity);

            // Get the pre-image to find the old target entity
            string oldTargetEntity = null;
            if (context.PreEntityImages.Contains("PreImage") &&
                context.PreEntityImages["PreImage"] is Entity preImage)
            {
                oldTargetEntity = preImage.GetAttributeValue<string>(PluginConstants.TranslationTableTargetEntity);
                tracingService.Trace($"[PluginStepManager] Old target entity: {oldTargetEntity}, New target entity: {newTargetEntity}");
            }

            // If target entity changed, manage steps for both old and new entities
            if (!string.IsNullOrEmpty(oldTargetEntity) &&
                !oldTargetEntity.Equals(newTargetEntity, StringComparison.OrdinalIgnoreCase))
            {
                // Remove steps for old entity if no other configs exist
                tracingService.Trace($"[PluginStepManager] Target entity changed, checking old entity: {oldTargetEntity}");
                registrationService.RemovePluginStepsIfNoConfigs(oldTargetEntity);
            }

            // Ensure steps exist for new target entity
            if (!string.IsNullOrEmpty(newTargetEntity))
            {
                tracingService.Trace($"[PluginStepManager] Ensuring steps exist for new target entity: {newTargetEntity}");
                registrationService.EnsurePluginStepsExist(newTargetEntity);
            }

            tracingService.Trace("[PluginStepManager] Successfully processed Table Update");
        }

        /// <summary>
        /// Handles Delete message for Translation Table - removes plugin steps if no other configs exist for the entity
        /// </summary>
        private void HandleTableDelete(IPluginExecutionContext context, PluginRegistrationService registrationService,
            ITracingService tracingService)
        {
            tracingService.Trace("[PluginStepManager] Handling Table Delete");

            // Get the pre-image (deleted entity data)
            if (!context.PreEntityImages.Contains("PreImage") ||
                !(context.PreEntityImages["PreImage"] is Entity preImage))
            {
                tracingService.Trace("[PluginStepManager] No pre-image found, cannot determine target entity");
                return;
            }

            // Get the target entity name from the deleted record
            string targetEntity = preImage.GetAttributeValue<string>(PluginConstants.TranslationTableTargetEntity);

            if (string.IsNullOrEmpty(targetEntity))
            {
                tracingService.Trace("[PluginStepManager] No target entity in deleted Translation Table record");
                return;
            }

            tracingService.Trace($"[PluginStepManager] Checking if plugin steps should be removed for target entity: {targetEntity}");

            // Check if any other configs exist, remove steps if not
            registrationService.RemovePluginStepsIfNoConfigs(targetEntity);

            tracingService.Trace($"[PluginStepManager] Successfully processed Table Delete for target entity: {targetEntity}");
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Checks if the specified entity has a Translation Table configuration.
        /// This determines whether PreOperation steps are needed for column injection.
        /// </summary>
        /// <param name="service">Organization service</param>
        /// <param name="entityLogicalName">The entity logical name to check</param>
        /// <param name="tracingService">Tracing service for logging</param>
        /// <returns>True if the entity has a Translation Table config, false otherwise</returns>
        private bool HasTranslationTableConfig(IOrganizationService service, string entityLogicalName,
            ITracingService tracingService)
        {
            try
            {
                var query = new QueryExpression(PluginConstants.TranslationTableEntity)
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

                var results = service.RetrieveMultiple(query);
                bool hasConfig = results.Entities.Count > 0;

                tracingService.Trace($"[PluginStepManager] HasTranslationTableConfig for {entityLogicalName}: {hasConfig}");

                return hasConfig;
            }
            catch (Exception ex)
            {
                tracingService.Trace($"[PluginStepManager] Error checking Translation Table config for {entityLogicalName}: {ex.Message}");
                // Default to true (register PreOperation) in case of error - safer to have extra steps than miss needed ones
                return true;
            }
        }

        #endregion
    }
}
