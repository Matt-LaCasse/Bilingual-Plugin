using System;

namespace BilingualPlugin.Models
{
    /// <summary>
    /// POCO class representing a translation lookup configuration record
    /// </summary>
    public class TranslationLookupConfig
    {
        /// <summary>
        /// Gets or sets the unique identifier of the translation lookup configuration
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Gets or sets the logical name of the source entity (entity containing the lookup)
        /// </summary>
        public string SourceEntity { get; set; }

        /// <summary>
        /// Gets or sets the logical name of the lookup field to translate
        /// </summary>
        public string LookupField { get; set; }

        /// <summary>
        /// Gets or sets the logical name of the target entity (entity referenced by the lookup)
        /// </summary>
        public string TargetEntity { get; set; }

        /// <summary>
        /// Gets or sets the ID of the related translation table configuration
        /// </summary>
        public Guid TranslationTableId { get; set; }

        /// <summary>
        /// Gets or sets the related translation table configuration
        /// </summary>
        public TranslationTableConfig TableConfig { get; set; }

        /// <summary>
        /// Initializes a new instance of the TranslationLookupConfig class
        /// </summary>
        public TranslationLookupConfig()
        {
        }

        /// <summary>
        /// Initializes a new instance of the TranslationLookupConfig class with specified values
        /// </summary>
        /// <param name="id">The unique identifier</param>
        /// <param name="sourceEntity">The source entity logical name</param>
        /// <param name="lookupField">The lookup field logical name</param>
        /// <param name="targetEntity">The target entity logical name</param>
        /// <param name="translationTableId">The translation table configuration ID</param>
        public TranslationLookupConfig(Guid id, string sourceEntity, string lookupField,
            string targetEntity, Guid translationTableId)
        {
            Id = id;
            SourceEntity = sourceEntity;
            LookupField = lookupField;
            TargetEntity = targetEntity;
            TranslationTableId = translationTableId;
        }

        /// <summary>
        /// Returns a string representation of this configuration
        /// </summary>
        public override string ToString()
        {
            return $"TranslationLookupConfig: {SourceEntity}.{LookupField} → {TargetEntity}";
        }
    }
}
