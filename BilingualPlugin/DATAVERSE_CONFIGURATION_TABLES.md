# Dataverse Configuration Tables Reference

## Overview

The BilingualPlugin requires two custom configuration tables in Dataverse to manage automatic translation of lookup field display names between English and French. These tables define which entities contain bilingual data and which lookup fields should be automatically translated based on user language preferences.

---

## Table 1: Translation Table (mlac_translationtable)

### Purpose
Defines entities that contain bilingual name fields (e.g., English and French versions of a display name). This table tells the plugin which fields on an entity contain the translated values.

### Schema Name
`mlac_translationtable`

### Display Name
Translation Table

### Primary Field
`mlac_name` (Single Line of Text)

### Fields

| Schema Name | Display Name | Type | Required | Max Length | Description |
|------------|--------------|------|----------|------------|-------------|
| **mlac_translationtableid** | Translation Table | Primary Key (GUID) | Yes | N/A | Unique identifier for the translation table record |
| **mlac_name** | Name | Single Line of Text | Yes | 100 | Friendly name for this configuration (e.g., "Product Categories Translation") |
| **mlac_targetentitylogicalname** | Target Entity Logical Name | Single Line of Text | Yes | 100 | Logical name of the entity that contains bilingual fields (e.g., "product", "account") |
| **mlac_defaultnamefield** | Default Name Field | Single Line of Text | Yes | 100 | Logical name of the default name field (fallback if no translation available) |
| **mlac_englishnamefield** | English Name Field | Single Line of Text | Yes | 100 | Logical name of the field containing the English name |
| **mlac_frenchnamefield** | French Name Field | Single Line of Text | Yes | 100 | Logical name of the field containing the French name |
| **statecode** | Status | State (Active/Inactive) | System | N/A | Record status |
| **statuscode** | Status Reason | Status | System | N/A | Reason for the current status |

### Field Validation Rules

1. **mlac_targetentitylogicalname**: Must be a valid entity logical name in your Dataverse environment
2. **mlac_defaultnamefield**: Must be a valid field on the target entity
3. **mlac_englishnamefield**: Must be a valid field on the target entity
4. **mlac_frenchnamefield**: Must be a valid field on the target entity
5. All field names should be lowercase

### Example Records

#### Example 1: Product Categories
```
mlac_name: "Product Categories Translation"
mlac_targetentitylogicalname: "mlac_productcategory"
mlac_defaultnamefield: "mlac_name"
mlac_englishnamefield: "mlac_nameenglish"
mlac_frenchnamefield: "mlac_namefrench"
```

#### Example 2: Custom Priority Entity
```
mlac_name: "Priority Translation"
mlac_targetentitylogicalname: "mlac_priority"
mlac_defaultnamefield: "mlac_name"
mlac_englishnamefield: "mlac_englishname"
mlac_frenchnamefield: "mlac_frenchname"
```

### Usage Notes

- Each record represents one entity that has bilingual name fields
- The plugin will read from the English or French field based on the user's language preference
- The default field is used as a fallback if the translated field is empty or if the user's language is neither English nor French
- Multiple records can reference the same target entity if different field combinations are needed (though this is uncommon)

---

## Table 2: Translation Lookup (mlac_translationlookup)

### Purpose
Defines which lookup fields on source entities should be automatically translated. When a user retrieves records from a source entity, the plugin will replace the lookup field's display name with the translated value from the target entity.

### Schema Name
`mlac_translationlookup`

### Display Name
Translation Lookup

### Primary Field
`mlac_name` (Single Line of Text)

### Fields

| Schema Name | Display Name | Type | Required | Max Length | Description |
|------------|--------------|------|----------|------------|-------------|
| **mlac_translationlookupid** | Translation Lookup | Primary Key (GUID) | Yes | N/A | Unique identifier for the translation lookup record |
| **mlac_name** | Name | Single Line of Text | Yes | 100 | Friendly name for this configuration (e.g., "Opportunity - Product Category Lookup") |
| **mlac_sourceentitylogicalname** | Source Entity Logical Name | Single Line of Text | Yes | 100 | Entity that contains the lookup field to translate (e.g., "opportunity") |
| **mlac_lookupfieldlogicalname** | Lookup Field Logical Name | Single Line of Text | Yes | 100 | Logical name of the lookup field on the source entity (e.g., "mlac_productcategoryid") |
| **mlac_targetentitylogicalname** | Target Entity Logical Name | Single Line of Text | Yes | 100 | Entity referenced by the lookup (must match a Translation Table record) |
| **mlac_translationtable** | Translation Table | Lookup (mlac_translationtable) | Yes | N/A | Reference to the Translation Table configuration for the target entity |
| **statecode** | Status | State (Active/Inactive) | System | N/A | Record status |
| **statuscode** | Status Reason | Status | System | N/A | Reason for the current status |

### Relationships

| Relationship Name | Type | Related Table | Description |
|------------------|------|---------------|-------------|
| **mlac_translationtable_translationlookup** | N:1 (Many-to-One) | mlac_translationtable | Links to the translation table that defines how to translate the target entity |

### Field Validation Rules

1. **mlac_sourceentitylogicalname**: Must be a valid entity logical name in your Dataverse environment
2. **mlac_lookupfieldlogicalname**: Must be a valid lookup field on the source entity
3. **mlac_targetentitylogicalname**: Must match the target entity defined in the referenced Translation Table
4. **mlac_translationtable**: Must reference an active Translation Table record
5. All field names should be lowercase

### Example Records

#### Example 1: Opportunity to Product Category
```
mlac_name: "Opportunity - Product Category"
mlac_sourceentitylogicalname: "opportunity"
mlac_lookupfieldlogicalname: "mlac_productcategoryid"
mlac_targetentitylogicalname: "mlac_productcategory"
mlac_translationtable: [Reference to Product Categories Translation Table]
```

#### Example 2: Case to Priority
```
mlac_name: "Case - Priority Lookup"
mlac_sourceentitylogicalname: "incident"
mlac_lookupfieldlogicalname: "mlac_priorityid"
mlac_targetentitylogicalname: "mlac_priority"
mlac_translationtable: [Reference to Priority Translation Table]
```

#### Example 3: Multiple Lookups on Same Entity
```
Record 1:
mlac_name: "Opportunity - Primary Category"
mlac_sourceentitylogicalname: "opportunity"
mlac_lookupfieldlogicalname: "mlac_primarycategoryid"
mlac_targetentitylogicalname: "mlac_productcategory"
mlac_translationtable: [Reference to Product Categories Translation Table]

Record 2:
mlac_name: "Opportunity - Secondary Category"
mlac_sourceentitylogicalname: "opportunity"
mlac_lookupfieldlogicalname: "mlac_secondarycategoryid"
mlac_targetentitylogicalname: "mlac_productcategory"
mlac_translationtable: [Reference to Product Categories Translation Table]
```

### Usage Notes

- Each record represents one lookup field that should be translated
- Multiple records can have the same source entity (for different lookup fields)
- The target entity must have a corresponding Translation Table configuration
- **IMPORTANT**: Creating, updating, or deleting records in this table automatically triggers the PluginStepManager to register/unregister plugin steps for the source entity

### Dynamic Plugin Registration Behavior

When Translation Lookup records are modified, the following automatic actions occur:

| Action | Behavior |
|--------|----------|
| **Create** | Plugin steps for Retrieve and RetrieveMultiple are automatically created for the source entity |
| **Update** (source entity changed) | Plugin steps are removed from the old source entity (if no other configs exist) and created for the new source entity |
| **Delete** | Plugin steps are removed from the source entity if no other Translation Lookup configs exist for that entity |

---

## Creating the Tables in Dataverse

### Step 1: Create the Translation Table Entity

1. Navigate to **Power Apps** > **Tables** > **New table**
2. Configure:
   - **Display name**: Translation Table
   - **Plural name**: Translation Tables
   - **Schema name**: mlac_translationtable (adjust prefix as needed)
3. Create the primary column (mlac_name)
4. Create custom columns as defined in the schema above
5. Save and publish

### Step 2: Create the Translation Lookup Entity

1. Navigate to **Power Apps** > **Tables** > **New table**
2. Configure:
   - **Display name**: Translation Lookup
   - **Plural name**: Translation Lookups
   - **Schema name**: mlac_translationlookup (adjust prefix as needed)
3. Create the primary column (mlac_name)
4. Create custom columns as defined in the schema above
5. Create the lookup relationship to mlac_translationtable
6. Save and publish

### Step 3: Create Views (Optional but Recommended)

#### Translation Table - Active View
Columns to include:
- Name
- Target Entity Logical Name
- Default Name Field
- English Name Field
- French Name Field

#### Translation Lookup - Active View
Columns to include:
- Name
- Source Entity Logical Name
- Lookup Field Logical Name
- Target Entity Logical Name
- Translation Table (lookup)

---

## Data Population Workflow

### Recommended Order

1. **Create Translation Table records first**
   - Identify all entities that have bilingual name fields
   - Create one Translation Table record per entity
   - Verify field names are correct

2. **Create Translation Lookup records second**
   - Identify all lookup fields that reference bilingual entities
   - Create one Translation Lookup record per lookup field
   - Ensure the Translation Table reference is correct

3. **Verify automatic plugin registration**
   - Check Plugin Trace Logs for PluginStepManager activity
   - Query sdkmessageprocessingstep to verify steps were created
   - Test retrieval of records to confirm translations work

### Verification Query

After creating Translation Lookup records, verify plugin steps were created:

```sql
SELECT
    step.name,
    step.sdkmessageprocessingstepid,
    msg.name as MessageName,
    filter.primaryobjecttypecode as EntityName,
    step.stage,
    step.statecode
FROM sdkmessageprocessingstep step
INNER JOIN sdkmessage msg ON step.sdkmessageid = msg.sdkmessageid
LEFT JOIN sdkmessagefilter filter ON step.sdkmessagefilterid = filter.sdkmessagefilterid
INNER JOIN plugintype type ON step.plugintypeid = type.plugintypeid
WHERE type.typename = 'BilingualPlugin.BilingualTranslationPlugin'
AND step.statecode = 0
ORDER BY filter.primaryobjecttypecode, msg.name
```

---

## Configuration Best Practices

### Naming Conventions

1. **Translation Table Names**: Use descriptive names that identify the entity
   - Good: "Product Category Translation", "Priority Translation"
   - Avoid: "Config 1", "Table A"

2. **Translation Lookup Names**: Include both source and target entities
   - Good: "Opportunity - Product Category", "Case - Priority"
   - Avoid: "Lookup 1", "Config"

### Field Naming Standards

1. **Entity Logical Names**: Always use lowercase
   - Correct: `opportunity`, `mlac_productcategory`
   - Incorrect: `Opportunity`, `MLAC_ProductCategory`

2. **Field Logical Names**: Always use lowercase
   - Correct: `mlac_productcategoryid`, `mlac_nameenglish`
   - Incorrect: `mlac_ProductCategoryId`, `mlac_NameEnglish`

### Performance Considerations

1. **Limit Active Configurations**: Only create Translation Lookup records for entities that actually need translation
2. **Cache Invalidation**: Translation configurations are cached for 1 hour. If you update a Translation Table record, the changes may take up to 1 hour to take effect
3. **Batch Creation**: When creating multiple Translation Lookup records, create them all at once to minimize plugin step registration overhead

### Error Prevention

1. **Verify Field Names**: Before creating records, verify all field names exist in Advanced Find or using the Customization interface
2. **Test in Development**: Always test configurations in a development environment before deploying to production
3. **Monitor Plugin Traces**: Enable plugin tracing to troubleshoot any issues with translation or plugin registration

---

## Troubleshooting

### Problem: Translations Not Appearing

**Possible Causes:**
1. Translation Table not configured for the target entity
2. Translation Lookup not configured for the lookup field
3. Plugin steps not registered for the source entity
4. User language not detected correctly

**Resolution:**
1. Verify Translation Table exists and is active
2. Verify Translation Lookup exists, is active, and references correct Translation Table
3. Check Plugin Trace Logs for errors
4. Query sdkmessageprocessingstep to verify plugin steps exist for the source entity

### Problem: Plugin Steps Not Created

**Possible Causes:**
1. PluginStepManager not registered correctly
2. PluginStepManager registered without System Administrator privileges
3. Source entity name incorrect in Translation Lookup record
4. PluginStepManager plugin failed (check trace logs)

**Resolution:**
1. Verify PluginStepManager is registered on mlac_translationlookup for Create/Update/Delete
2. Verify plugin is registered with a System Administrator user context
3. Check Plugin Trace Logs for PluginStepManager errors
4. Manually verify entity names in Translation Lookup records

### Problem: Plugin Steps Not Removed

**Possible Causes:**
1. Other Translation Lookup records still exist for the entity
2. PluginStepManager delete step not working
3. PreImage not configured on delete step

**Resolution:**
1. Query mlac_translationlookup to check for other configs referencing the same source entity
2. Verify PreImage is registered on the Delete step for PluginStepManager
3. Check Plugin Trace Logs for delete operation errors

---

## Security Considerations

### Required Privileges

Users managing these configuration tables need:
- **Create**, **Read**, **Write**, **Delete** privileges on mlac_translationtable
- **Create**, **Read**, **Write**, **Delete** privileges on mlac_translationlookup
- **System Administrator** role for users whose context is used by PluginStepManager

### Recommended Security Roles

1. **Configuration Administrators**: Can create/modify translation configurations
   - Read/Write/Create/Delete on mlac_translationtable
   - Read/Write/Create/Delete on mlac_translationlookup

2. **End Users**: No direct access needed
   - These tables are for configuration only
   - Translation happens automatically through the plugin

---

## Example: Complete Configuration

### Scenario
You have a custom **Product Category** entity (mlac_productcategory) with bilingual names, and **Opportunities** have a lookup to Product Category that should display in the user's language.

### Product Category Entity Schema
```
Entity: mlac_productcategory
Fields:
  - mlac_productcategoryid (Primary Key)
  - mlac_name (Primary Name - could be English or French)
  - mlac_nameenglish (English name)
  - mlac_namefrench (French name)
```

### Configuration Steps

**Step 1: Create Translation Table Record**
```
mlac_name: "Product Category Translation"
mlac_targetentitylogicalname: "mlac_productcategory"
mlac_defaultnamefield: "mlac_name"
mlac_englishnamefield: "mlac_nameenglish"
mlac_frenchnamefield: "mlac_namefrench"
```

**Step 2: Create Translation Lookup Record**
```
mlac_name: "Opportunity - Product Category"
mlac_sourceentitylogicalname: "opportunity"
mlac_lookupfieldlogicalname: "mlac_productcategoryid"
mlac_targetentitylogicalname: "mlac_productcategory"
mlac_translationtable: [Reference to "Product Category Translation" record]
```

**Step 3: Verify Plugin Registration**
- Check Plugin Trace Logs for PluginStepManager activity
- Verify plugin steps created for "opportunity" entity (Retrieve and RetrieveMultiple)

**Step 4: Test**
- Create test Product Category records with English and French names
- Create test Opportunity with Product Category lookup
- Open Opportunity as English user → Should see English category name
- Open Opportunity as French user → Should see French category name

---

## Appendix: Sample Data Script

### Sample Translation Table Records

```javascript
// Product Category
{
  "mlac_name": "Product Category Translation",
  "mlac_targetentitylogicalname": "mlac_productcategory",
  "mlac_defaultnamefield": "mlac_name",
  "mlac_englishnamefield": "mlac_nameenglish",
  "mlac_frenchnamefield": "mlac_namefrench"
}

// Priority
{
  "mlac_name": "Priority Translation",
  "mlac_targetentitylogicalname": "mlac_priority",
  "mlac_defaultnamefield": "mlac_name",
  "mlac_englishnamefield": "mlac_englishname",
  "mlac_frenchnamefield": "mlac_frenchname"
}
```

### Sample Translation Lookup Records

```javascript
// Opportunity - Product Category
{
  "mlac_name": "Opportunity - Product Category",
  "mlac_sourceentitylogicalname": "opportunity",
  "mlac_lookupfieldlogicalname": "mlac_productcategoryid",
  "mlac_targetentitylogicalname": "mlac_productcategory",
  "mlac_translationtable": "[GUID of Product Category Translation record]"
}

// Case - Priority
{
  "mlac_name": "Case - Priority",
  "mlac_sourceentitylogicalname": "incident",
  "mlac_lookupfieldlogicalname": "mlac_priorityid",
  "mlac_targetentitylogicalname": "mlac_priority",
  "mlac_translationtable": "[GUID of Priority Translation record]"
}
```

---

## Quick Reference Card

| Task | Table | Key Fields |
|------|-------|------------|
| Define bilingual entity | mlac_translationtable | Target Entity, English Field, French Field |
| Configure lookup translation | mlac_translationlookup | Source Entity, Lookup Field, Translation Table Reference |
| Verify plugin steps created | Query sdkmessageprocessingstep | Filter by BilingualPlugin.BilingualTranslationPlugin |
| Troubleshoot | Plugin Trace Log | Filter by PluginStepManager or BilingualPlugin |

---

## Related Documentation

- **IMPLEMENTATION_GUIDE.md**: Step-by-step deployment instructions
- **DYNAMIC_PLUGIN_REGISTRATION.md**: Technical details on dynamic plugin step management
- **ARCHITECTURE_DIAGRAM.md**: Visual diagrams of system architecture
- **QUICK_REFERENCE.md**: Quick deployment checklist

---

## Support and Maintenance

### Regular Maintenance Tasks

1. **Monthly**: Review Plugin Trace Logs for errors
2. **After Configuration Changes**: Verify plugin steps are correctly registered
3. **Before Major Updates**: Document current configurations and test in development

### Common Modifications

1. **Adding New Language**: Currently supports English/French. Adding languages requires code changes
2. **Adding New Translation Entity**: Create Translation Table and Translation Lookup records
3. **Removing Translation**: Delete Translation Lookup records (plugin steps will auto-unregister)

---

**Document Version**: 1.0
**Last Updated**: 2026-01-09
**Compatible with**: BilingualPlugin v1.0+
