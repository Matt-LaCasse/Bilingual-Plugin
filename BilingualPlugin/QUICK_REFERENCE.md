# Dynamic Plugin Step Registration - Quick Reference

## Registration Steps (Checklist)

### Prerequisites
- [ ] Assembly built in Release mode
- [ ] System Administrator access to environment
- [ ] Plugin Registration Tool installed and connected
- [ ] BilingualPlugin assembly already registered (or ready to register)

### Step 1: Update/Register Assembly
```
Plugin Registration Tool > Register > Update Assembly (or Register New Assembly)
- Select: BilingualPlugin.dll
- Isolation Mode: Sandbox
```

### Step 2: Register Create Step
```
Right-click: BilingualPlugin.PluginStepManager > Register New Step

Message:              Create
Primary Entity:       mlac_translationlookup
Stage:                PostOperation
Mode:                 Synchronous
Rank:                 1
User Context:         [System Administrator User]
Description:          Creates plugin steps when translation config is created
```

### Step 3: Register Update Step
```
Right-click: BilingualPlugin.PluginStepManager > Register New Step

Message:              Update
Primary Entity:       mlac_translationlookup
Stage:                PostOperation
Mode:                 Synchronous
Rank:                 1
Filtering Attributes: mlac_sourceentitylogicalname (CHECK THIS ONLY)
User Context:         [System Administrator User]
Description:          Manages plugin steps when source entity changes

Then register PreImage:
Right-click the step > Register New Image
- Image Type:         PreImage
- Name:               PreImage
- Entity Alias:       PreImage
- Parameters:         Select All Attributes
```

### Step 4: Register Delete Step
```
Right-click: BilingualPlugin.PluginStepManager > Register New Step

Message:              Delete
Primary Entity:       mlac_translationlookup
Stage:                PostOperation
Mode:                 Synchronous
Rank:                 1
User Context:         [System Administrator User]
Description:          Removes plugin steps when translation config is deleted

Then register PreImage:
Right-click the step > Register New Image
- Image Type:         PreImage
- Name:               PreImage
- Entity Alias:       PreImage
- Parameters:         Select All Attributes
```

## Verification Steps

### Check Registration
```
Plugin Registration Tool:
1. Expand your assembly
2. Verify you see:
   - BilingualPlugin.BilingualTranslationPlugin
   - BilingualPlugin.PluginStepManager
3. Expand PluginStepManager
4. Verify three steps: Create, Update, Delete
5. Verify Update and Delete have PreImage
```

### Test Create
```
1. Navigate to mlac_translationlookup in Power Apps
2. Create new record with source entity = "account"
3. Save
4. Check Plugin Registration Tool
5. Expand BilingualPlugin.BilingualTranslationPlugin
6. Should see new steps:
   - BilingualPlugin: Retrieve of account
   - BilingualPlugin: RetrieveMultiple of account
```

### Test Delete
```
1. Delete the translation lookup config
2. Check Plugin Registration Tool
3. Refresh the BilingualPlugin.BilingualTranslationPlugin node
4. Steps should be removed (if no other configs exist)
```

## Quick Troubleshooting

| Issue | Check |
|-------|-------|
| Plugin not found error | Ensure BilingualPlugin.BilingualTranslationPlugin is registered |
| Insufficient privileges | Use System Administrator for User Context |
| Steps not created | Check Plugin Trace Log for errors |
| PreImage error | Verify PreImage registered on Update/Delete |
| Wrong entity | Verify mlac_translationlookup entity name |

## FetchXML Verification Query

Use this in XrmToolBox FetchXML Builder to verify steps:

```xml
<fetch>
  <entity name="sdkmessageprocessingstep">
    <attribute name="name" />
    <attribute name="stage" />
    <attribute name="mode" />
    <link-entity name="plugintype" from="plugintypeid" to="plugintypeid">
      <filter>
        <condition attribute="typename" operator="eq" value="BilingualPlugin.BilingualTranslationPlugin" />
      </filter>
    </link-entity>
    <link-entity name="sdkmessagefilter" from="sdkmessagefilterid" to="sdkmessagefilterid">
      <attribute name="primaryobjecttypecode" />
    </link-entity>
  </entity>
</fetch>
```

## Critical Configuration Summary

### PluginStepManager Steps Required
1. **Create** on mlac_translationlookup (PostOp, Sync, no images)
2. **Update** on mlac_translationlookup (PostOp, Sync, **with PreImage**, filter on mlac_sourceentitylogicalname)
3. **Delete** on mlac_translationlookup (PostOp, Sync, **with PreImage**)

### Important Notes
- All steps must use System Administrator user context
- PreImage MUST be named "PreImage" exactly
- Filtering attribute on Update: mlac_sourceentitylogicalname only
- All steps must be PostOperation (stage 40)
- All steps must be Synchronous (mode 0)

## Entity and Field Names Reference

| Description | Logical Name |
|-------------|--------------|
| Translation Lookup Entity | mlac_translationlookup |
| Source Entity Field | mlac_sourceentitylogicalname |
| Lookup Field | mlac_lookupfieldlogicalname |
| Target Entity Field | mlac_targetentitylogicalname |
| Translation Table Lookup | mlac_translationtable |

## Stage and Mode Values

| Stage | Value | Description |
|-------|-------|-------------|
| PreValidation | 10 | Before data validation |
| PreOperation | 20 | Before main operation |
| PostOperation | 40 | After main operation (use this) |

| Mode | Value | Description |
|------|-------|-------------|
| Synchronous | 0 | Blocks until complete (use this) |
| Asynchronous | 1 | Runs in background |

## Plugin Trace Log Instructions

### Enable Trace Logs
```
1. Power Platform Admin Center
2. Environments > [Your Environment]
3. Settings > Product > Features
4. Plugin trace log: All
5. Save
```

### View Trace Logs
```
1. Power Apps (make.powerapps.com)
2. Settings (gear icon) > Advanced Settings
3. Settings > Customizations > Plug-in Trace Log
4. Filter by Type Name contains "PluginStepManager"
5. Review execution details and errors
```

## Common Error Messages

### "Plugin type not found: BilingualPlugin.BilingualTranslationPlugin"
**Fix**: Register the main BilingualPlugin assembly first

### "SDK Message Filter not found for entity: [name]"
**Fix**: Check entity logical name spelling; verify entity supports Retrieve/RetrieveMultiple

### "Failed to manage plugin steps... System Administrator privileges"
**Fix**: Change User Context on all three PluginStepManager steps to System Administrator

### "No PreImage found"
**Fix**: Register PreImage on Update and Delete steps with name "PreImage"

## File Locations

- **Main Plugin**: PluginStepManager.cs
- **Service Class**: Services/PluginRegistrationService.cs
- **Constants**: Constants/PluginConstants.cs
- **Full Documentation**: DYNAMIC_PLUGIN_REGISTRATION.md
- **Implementation Guide**: IMPLEMENTATION_GUIDE.md
- **Architecture Diagrams**: ARCHITECTURE_DIAGRAM.md

## Support Resources

1. **Implementation Details**: See IMPLEMENTATION_GUIDE.md
2. **Architecture Overview**: See ARCHITECTURE_DIAGRAM.md
3. **Technical Documentation**: See DYNAMIC_PLUGIN_REGISTRATION.md
4. **This Quick Reference**: QUICK_REFERENCE.md

## Contact

For questions or issues, review the detailed documentation files or check the Plugin Trace Logs for specific error messages.

---

**Version**: 1.0
**Date**: 2026-01-09
**Print this page for quick reference during deployment**
