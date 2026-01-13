using System;

namespace BilingualPlugin.Constants
{
    /// <summary>
    /// Constants used throughout the bilingual translation plugin
    /// </summary>
    public static class PluginConstants
    {
        #region Entity Names

        /// <summary>
        /// Logical name of the translation table configuration entity
        /// </summary>
        public const string TranslationTableEntity = "mlac_translationtable";

        /// <summary>
        /// Logical name of the translation lookup configuration entity
        /// </summary>
        public const string TranslationLookupEntity = "mlac_translationlookup";

        #endregion

        #region Translation Table Fields

        /// <summary>
        /// Primary key field of mlac_translationtable
        /// </summary>
        public const string TranslationTableId = "mlac_translationtableid";

        /// <summary>
        /// Display name field of mlac_translationtable
        /// </summary>
        public const string TranslationTableName = "mlac_name";

        /// <summary>
        /// Target entity logical name field
        /// </summary>
        public const string TranslationTableTargetEntity = "mlac_targetentitylogicalname";

        /// <summary>
        /// Default name field on the target entity
        /// </summary>
        public const string TranslationTableDefaultField = "mlac_defaultnamefield";

        /// <summary>
        /// English name field on the target entity
        /// </summary>
        public const string TranslationTableEnglishField = "mlac_englishnamefield";

        /// <summary>
        /// French name field on the target entity
        /// </summary>
        public const string TranslationTableFrenchField = "mlac_frenchnamefield";

        #endregion

        #region Translation Lookup Fields

        /// <summary>
        /// Primary key field of mlac_translationlookup
        /// </summary>
        public const string TranslationLookupId = "mlac_translationlookupid";

        /// <summary>
        /// Display name field of mlac_translationlookup
        /// </summary>
        public const string TranslationLookupName = "mlac_name";

        /// <summary>
        /// Source entity logical name (entity containing the lookup)
        /// </summary>
        public const string TranslationLookupSourceEntity = "mlac_sourceentitylogicalname";

        /// <summary>
        /// Lookup field logical name (the field to translate)
        /// </summary>
        public const string TranslationLookupField = "mlac_lookupfieldlogicalname";

        /// <summary>
        /// Target entity logical name (entity referenced by the lookup)
        /// </summary>
        public const string TranslationLookupTargetEntity = "mlac_targetentitylogicalname";

        /// <summary>
        /// Lookup field on mlac_translationlookup that references mlac_translationtable.
        /// Note: Dataverse lookup field schema names typically match the relationship name
        /// rather than having an "id" suffix like primary key fields.
        /// </summary>
        public const string TranslationLookupTableId = "mlac_translationtable";

        #endregion

        #region Language Codes

        /// <summary>
        /// Language code for English (US)
        /// </summary>
        public const int LanguageCodeEnglish = 1033;

        /// <summary>
        /// Language code for French (France)
        /// </summary>
        public const int LanguageCodeFrench = 1036;

        /// <summary>
        /// Language code for French (Canada)
        /// </summary>
        public const int LanguageCodeFrenchCanada = 3084;

        #endregion

        #region System Entity Fields

        /// <summary>
        /// SystemUser entity logical name
        /// </summary>
        public const string SystemUserEntity = "systemuser";

        /// <summary>
        /// SystemUser primary key
        /// </summary>
        public const string SystemUserId = "systemuserid";

        /// <summary>
        /// UserSettings entity logical name (stores user preferences including language)
        /// </summary>
        public const string UserSettingsEntity = "usersettings";

        /// <summary>
        /// UserSettings UI language field
        /// </summary>
        public const string UserSettingsLanguage = "uilanguageid";

        /// <summary>
        /// Contact entity logical name (for portal users)
        /// </summary>
        public const string ContactEntity = "contact";

        /// <summary>
        /// Contact primary key
        /// </summary>
        public const string ContactId = "contactid";

        /// <summary>
        /// Portal preferred language field on contact
        /// </summary>
        public const string ContactPreferredLanguage = "adx_preferredlanguageid";

        /// <summary>
        /// Portal website language entity
        /// </summary>
        public const string PortalLanguageEntity = "adx_websitelanguage";

        /// <summary>
        /// Portal language code field
        /// </summary>
        public const string PortalLanguageCode = "adx_languagecode";

        /// <summary>
        /// State code field (for filtering active records)
        /// </summary>
        public const string StateCode = "statecode";

        #endregion

        #region Plugin Messages

        /// <summary>
        /// Retrieve message name
        /// </summary>
        public const string MessageRetrieve = "Retrieve";

        /// <summary>
        /// RetrieveMultiple message name
        /// </summary>
        public const string MessageRetrieveMultiple = "RetrieveMultiple";

        #endregion

        #region Context Parameters

        /// <summary>
        /// Portal user language code context parameter
        /// </summary>
        public const string ContextPortalLanguageCode = "PortalUserLanguageCode";

        /// <summary>
        /// Power Pages language code context parameter
        /// </summary>
        public const string ContextPowerPagesLanguageCode = "powerpageslanguagecode";

        /// <summary>
        /// Query input parameter (for RetrieveMultiple)
        /// </summary>
        public const string InputParameterQuery = "Query";

        /// <summary>
        /// ColumnSet input parameter (for Retrieve)
        /// </summary>
        public const string InputParameterColumnSet = "ColumnSet";

        /// <summary>
        /// Target input parameter (for Retrieve - contains EntityReference)
        /// </summary>
        public const string InputParameterTarget = "Target";

        /// <summary>
        /// Business entity output parameter (Retrieve)
        /// </summary>
        public const string OutputParameterBusinessEntity = "BusinessEntity";

        /// <summary>
        /// Business entity collection output parameter (RetrieveMultiple)
        /// </summary>
        public const string OutputParameterBusinessEntityCollection = "BusinessEntityCollection";

        #endregion

        #region Plugin Registration Entities and Fields

        /// <summary>
        /// SDK Message Processing Step entity logical name
        /// </summary>
        public const string SdkMessageProcessingStepEntity = "sdkmessageprocessingstep";

        /// <summary>
        /// SDK Message Processing Step primary key
        /// </summary>
        public const string SdkMessageProcessingStepId = "sdkmessageprocessingstepid";

        /// <summary>
        /// SDK Message entity logical name
        /// </summary>
        public const string SdkMessageEntity = "sdkmessage";

        /// <summary>
        /// SDK Message primary key
        /// </summary>
        public const string SdkMessageId = "sdkmessageid";

        /// <summary>
        /// SDK Message name field
        /// </summary>
        public const string SdkMessageName = "name";

        /// <summary>
        /// SDK Message Filter entity logical name
        /// </summary>
        public const string SdkMessageFilterEntity = "sdkmessagefilter";

        /// <summary>
        /// SDK Message Filter primary key
        /// </summary>
        public const string SdkMessageFilterId = "sdkmessagefilterid";

        /// <summary>
        /// SDK Message Filter primary object type code field
        /// </summary>
        public const string SdkMessageFilterPrimaryObjectTypeCode = "primaryobjecttypecode";

        /// <summary>
        /// PluginType entity logical name
        /// </summary>
        public const string PluginTypeEntity = "plugintype";

        /// <summary>
        /// PluginType primary key
        /// </summary>
        public const string PluginTypeId = "plugintypeid";

        /// <summary>
        /// PluginType typename field
        /// </summary>
        public const string PluginTypeName = "typename";

        /// <summary>
        /// Step name field
        /// </summary>
        public const string StepName = "name";

        /// <summary>
        /// Step stage field (PreValidation=10, PreOperation=20, PostOperation=40)
        /// </summary>
        public const string StepStage = "stage";

        /// <summary>
        /// Step mode field (Synchronous=0, Asynchronous=1)
        /// </summary>
        public const string StepMode = "mode";

        /// <summary>
        /// Step rank field (execution order)
        /// </summary>
        public const string StepRank = "rank";

        /// <summary>
        /// Step message field (lookup to sdkmessage)
        /// </summary>
        public const string StepSdkMessageId = "sdkmessageid";

        /// <summary>
        /// Step message filter field (lookup to sdkmessagefilter)
        /// </summary>
        public const string StepSdkMessageFilterId = "sdkmessagefilterid";

        /// <summary>
        /// Step plugin type field (lookup to plugintype)
        /// </summary>
        public const string StepPluginTypeId = "plugintypeid";

        /// <summary>
        /// Step description field
        /// </summary>
        public const string StepDescription = "description";

        /// <summary>
        /// Step configuration field
        /// </summary>
        public const string StepConfiguration = "configuration";

        /// <summary>
        /// Full class name of the main bilingual plugin
        /// </summary>
        public const string BilingualPluginTypeName = "BilingualPlugin.BilingualTranslationPlugin";

        #endregion

        #region Plugin Registration Stage Values

        /// <summary>
        /// PreValidation stage (10)
        /// </summary>
        public const int StagePreValidation = 10;

        /// <summary>
        /// PreOperation stage (20)
        /// </summary>
        public const int StagePreOperation = 20;

        /// <summary>
        /// PostOperation stage (40)
        /// </summary>
        public const int StagePostOperation = 40;

        #endregion

        #region Plugin Registration Mode Values

        /// <summary>
        /// Synchronous mode (0)
        /// </summary>
        public const int ModeSynchronous = 0;

        /// <summary>
        /// Asynchronous mode (1)
        /// </summary>
        public const int ModeAsynchronous = 1;

        #endregion
    }
}
