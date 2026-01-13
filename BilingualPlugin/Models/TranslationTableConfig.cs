using System;

namespace BilingualPlugin.Models
{
    /// <summary>
    /// POCO class representing a translation table configuration record
    /// </summary>
    public class TranslationTableConfig
    {
        /// <summary>
        /// Gets or sets the unique identifier of the translation table configuration
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Gets or sets the logical name of the target entity that has translatable fields
        /// </summary>
        public string TargetEntity { get; set; }

        /// <summary>
        /// Gets or sets the default name field on the target entity
        /// </summary>
        public string DefaultNameField { get; set; }

        /// <summary>
        /// Gets or sets the English name field on the target entity
        /// </summary>
        public string EnglishNameField { get; set; }

        /// <summary>
        /// Gets or sets the French name field on the target entity
        /// </summary>
        public string FrenchNameField { get; set; }

        /// <summary>
        /// Initializes a new instance of the TranslationTableConfig class
        /// </summary>
        public TranslationTableConfig()
        {
        }

        /// <summary>
        /// Initializes a new instance of the TranslationTableConfig class with specified values
        /// </summary>
        /// <param name="id">The unique identifier</param>
        /// <param name="targetEntity">The target entity logical name</param>
        /// <param name="defaultNameField">The default name field</param>
        /// <param name="englishNameField">The English name field</param>
        /// <param name="frenchNameField">The French name field</param>
        public TranslationTableConfig(Guid id, string targetEntity, string defaultNameField,
            string englishNameField, string frenchNameField)
        {
            Id = id;
            TargetEntity = targetEntity;
            DefaultNameField = defaultNameField;
            EnglishNameField = englishNameField;
            FrenchNameField = frenchNameField;
        }

        /// <summary>
        /// Gets the appropriate field name based on the language code.
        /// Falls back to DefaultNameField if the language-specific field is null or empty.
        /// </summary>
        /// <param name="languageCode">The language code</param>
        /// <returns>The field name for the specified language, falling back to DefaultNameField if the language-specific field is not configured</returns>
        public string GetFieldForLanguage(int languageCode)
        {
            string fieldName;

            // French (France) or French (Canada)
            if (languageCode == Constants.PluginConstants.LanguageCodeFrench ||
                languageCode == Constants.PluginConstants.LanguageCodeFrenchCanada)
            {
                fieldName = FrenchNameField;
            }
            // English
            else if (languageCode == Constants.PluginConstants.LanguageCodeEnglish)
            {
                fieldName = EnglishNameField;
            }
            else
            {
                fieldName = DefaultNameField;
            }

            // Fall back to DefaultNameField if language-specific field is not configured
            return !string.IsNullOrEmpty(fieldName) ? fieldName : DefaultNameField;
        }

        /// <summary>
        /// Returns a string representation of this configuration
        /// </summary>
        public override string ToString()
        {
            return $"TranslationTableConfig: {TargetEntity} (Default: {DefaultNameField}, EN: {EnglishNameField}, FR: {FrenchNameField})";
        }
    }
}
