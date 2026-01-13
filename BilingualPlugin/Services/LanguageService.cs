using System;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using BilingualPlugin.Constants;

namespace BilingualPlugin.Services
{
    /// <summary>
    /// Service for detecting and retrieving user language preferences
    /// </summary>
    public class LanguageService
    {
        private readonly IOrganizationService _service;
        private readonly ITracingService _tracingService;

        /// <summary>
        /// Initializes a new instance of the LanguageService class
        /// </summary>
        /// <param name="service">Organization service</param>
        /// <param name="tracingService">Tracing service for logging</param>
        public LanguageService(IOrganizationService service, ITracingService tracingService)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _tracingService = tracingService;
        }

        /// <summary>
        /// Gets the language code for the specified user
        /// </summary>
        /// <param name="userId">The user ID</param>
        /// <param name="context">Plugin execution context for portal detection</param>
        /// <returns>Language code (LCID)</returns>
        public int GetUserLanguageCode(Guid userId, IPluginExecutionContext context)
        {
            try
            {
                // Check if this is a portal request
                if (IsPortalRequest(context))
                {
                    Trace("Detected portal request");
                    return GetPortalLanguageCode(context, userId);
                }

                // Standard Dataverse user - query SystemUser
                return GetSystemUserLanguageCode(userId);
            }
            catch (Exception ex)
            {
                Trace($"Error getting user language code: {ex.Message}");
                // Default to English on error
                return PluginConstants.LanguageCodeEnglish;
            }
        }

        /// <summary>
        /// Determines if the current request is from a Power Pages portal
        /// </summary>
        /// <param name="context">Plugin execution context</param>
        /// <returns>True if portal request, otherwise false</returns>
        public bool IsPortalRequest(IPluginExecutionContext context)
        {
            if (context == null)
                return false;

            // Check for portal-specific context parameters
            if (context.InputParameters.Contains(PluginConstants.ContextPortalLanguageCode))
            {
                Trace("Portal detected via PortalUserLanguageCode parameter");
                return true;
            }

            if (context.InputParameters.Contains(PluginConstants.ContextPowerPagesLanguageCode))
            {
                Trace("Portal detected via powerpageslanguagecode parameter");
                return true;
            }

            // Fallback: Check if initiating user is a contact (portal users are contacts)
            // This SystemUser query is a fallback for scenarios where portal context parameters
            // are not present, which can happen in certain Power Pages configurations or
            // when using older portal versions that don't inject the language code parameters.
            // If the InitiatingUserId is not found in SystemUser, it indicates the request
            // is coming from a portal contact rather than an internal Dataverse user.
            // Note: This query adds overhead, but is necessary for reliable portal detection
            // when the modern powerpageslanguagecode parameter is not available.
            try
            {
                var query = new QueryExpression(PluginConstants.SystemUserEntity)
                {
                    ColumnSet = new ColumnSet(PluginConstants.SystemUserId),
                    Criteria = new FilterExpression
                    {
                        Conditions =
                        {
                            new ConditionExpression(PluginConstants.SystemUserId,
                                ConditionOperator.Equal, context.InitiatingUserId)
                        }
                    },
                    TopCount = 1
                };

                var results = _service.RetrieveMultiple(query);

                if (results.Entities.Count == 0)
                {
                    Trace("Portal detected - InitiatingUser not found in SystemUser (likely contact)");
                    return true;
                }
            }
            catch (Exception ex)
            {
                Trace($"Error checking if portal request: {ex.Message}");
            }

            return false;
        }

        /// <summary>
        /// Gets the language code from the UserSettings record for a user.
        /// In Dataverse, user language preferences are stored in the usersettings entity,
        /// not directly on systemuser.
        /// </summary>
        /// <param name="userId">The system user ID</param>
        /// <returns>Language code (LCID)</returns>
        private int GetSystemUserLanguageCode(Guid userId)
        {
            try
            {
                // User language settings are stored in usersettings entity, linked via systemuserid
                var query = new QueryExpression(PluginConstants.UserSettingsEntity)
                {
                    ColumnSet = new ColumnSet(PluginConstants.UserSettingsLanguage),
                    Criteria = new FilterExpression
                    {
                        Conditions =
                        {
                            new ConditionExpression(PluginConstants.SystemUserId,
                                ConditionOperator.Equal, userId)
                        }
                    },
                    TopCount = 1
                };

                var results = _service.RetrieveMultiple(query);

                if (results.Entities.Count > 0)
                {
                    var userSettings = results.Entities[0];
                    if (userSettings.Contains(PluginConstants.UserSettingsLanguage))
                    {
                        int languageCode = userSettings.GetAttributeValue<int>(PluginConstants.UserSettingsLanguage);
                        Trace($"UserSettings language code: {languageCode}");
                        return languageCode;
                    }
                }

                Trace("UserSettings language code not found, using default");
                return PluginConstants.LanguageCodeEnglish;
            }
            catch (Exception ex)
            {
                Trace($"Error retrieving UserSettings language: {ex.Message}");
                return PluginConstants.LanguageCodeEnglish;
            }
        }

        /// <summary>
        /// Gets the language code for a portal user with fallback logic
        /// </summary>
        /// <param name="context">Plugin execution context</param>
        /// <param name="userId">The user/contact ID</param>
        /// <returns>Language code (LCID)</returns>
        private int GetPortalLanguageCode(IPluginExecutionContext context, Guid userId)
        {
            // Priority 1: Check context parameters
            if (context.InputParameters.Contains(PluginConstants.ContextPortalLanguageCode))
            {
                int langCode = (int)context.InputParameters[PluginConstants.ContextPortalLanguageCode];
                Trace($"Portal language from context parameter: {langCode}");
                return langCode;
            }

            if (context.InputParameters.Contains(PluginConstants.ContextPowerPagesLanguageCode))
            {
                int langCode = (int)context.InputParameters[PluginConstants.ContextPowerPagesLanguageCode];
                Trace($"Power Pages language from context parameter: {langCode}");
                return langCode;
            }

            // Priority 2: Try to get language from contact's preferred language
            try
            {
                var contact = _service.Retrieve(
                    PluginConstants.ContactEntity,
                    userId,
                    new ColumnSet(PluginConstants.ContactPreferredLanguage));

                if (contact.Contains(PluginConstants.ContactPreferredLanguage))
                {
                    var langRef = contact.GetAttributeValue<EntityReference>(PluginConstants.ContactPreferredLanguage);
                    if (langRef != null)
                    {
                        // Retrieve the language code from the portal language entity
                        var portalLang = _service.Retrieve(
                            PluginConstants.PortalLanguageEntity,
                            langRef.Id,
                            new ColumnSet(PluginConstants.PortalLanguageCode));

                        if (portalLang.Contains(PluginConstants.PortalLanguageCode))
                        {
                            int langCode = portalLang.GetAttributeValue<int>(PluginConstants.PortalLanguageCode);
                            Trace($"Portal language from contact preference: {langCode}");
                            return langCode;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Trace($"Error retrieving portal contact language: {ex.Message}");
            }

            // Priority 3: Default to English
            Trace("Using default language (English) for portal user");
            return PluginConstants.LanguageCodeEnglish;
        }

        /// <summary>
        /// Writes a trace message
        /// </summary>
        /// <param name="message">The message to trace</param>
        private void Trace(string message)
        {
            _tracingService?.Trace($"[LanguageService] {message}");
        }
    }
}
