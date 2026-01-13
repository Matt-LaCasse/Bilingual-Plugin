# Dynamic Plugin Step Registration - Implementation Guide

## Quick Start

This guide provides step-by-step instructions for implementing the dynamic plugin step registration system.

## Prerequisites

- Dataverse environment with System Administrator access
- Plugin Registration Tool installed
- BilingualPlugin assembly built and ready to deploy

## Implementation Steps

### Step 1: Update the Assembly

1. Build the updated BilingualPlugin project containing:
   - `PluginStepManager.cs` (new)
   - `Services/PluginRegistrationService.cs` (new)
   - Updated `Constants/PluginConstants.cs`

2. Sign the assembly with your strong name key (BilingualPlugin.snk)

3. Build in Release mode for production deployment

### Step 2: Update or Register the Assembly

Using the Plugin Registration Tool:

1. Connect to your Dataverse environment
2. If assembly already exists:
   - Right-click the assembly → Update
   - Select the new DLL file
3. If this is a new installation:
   - Click Register → Register New Assembly
   - Browse to the DLL file
   - Select "Database" for isolation mode
   - Click Register Selected Plugins

### Step 3: Register the PluginStepManager Plugin

**IMPORTANT**: Use a System Administrator user account for the plugin registration!

#### Step 3a: Register Create Step

1. In Plugin Registration Tool, right-click the BilingualPlugin.PluginStepManager plugin
2. Click "Register New Step"
3. Configure the following:
   - **Message**: Create
   - **Primary Entity**: mlac_translationlookup
   - **Stage of Execution**: PostOperation
   - **Execution Mode**: Synchronous
   - **Rank**: 1
   - **User Context**: (Select a System Administrator user)
   - **Description**: Creates plugin steps when translation config is created
4. Click "Register New Step"

#### Step 3b: Register Update Step (with PreImage)

1. Right-click BilingualPlugin.PluginStepManager
2. Click "Register New Step"
3. Configure the following:
   - **Message**: Update
   - **Primary Entity**: mlac_translationlookup
   - **Stage of Execution**: PostOperation
   - **Execution Mode**: Synchronous
   - **Filtering Attributes**: Check only `mlac_sourceentitylogicalname`
   - **Rank**: 1
   - **User Context**: (Select a System Administrator user)
   - **Description**: Manages plugin steps when source entity changes
4. Click "Register New Step"
5. After step is created, right-click the step → Register New Image
6. Configure PreImage:
   - **Image Type**: PreImage
   - **Name**: PreImage
   - **Entity Alias**: PreImage
   - **Parameters**: Select All Attributes (or minimum: mlac_sourceentitylogicalname)
7. Click "OK"

#### Step 3c: Register Delete Step (with PreImage)

1. Right-click BilingualPlugin.PluginStepManager
2. Click "Register New Step"
3. Configure the following:
   - **Message**: Delete
   - **Primary Entity**: mlac_translationlookup
   - **Stage of Execution**: PostOperation
   - **Execution Mode**: Synchronous
   - **Rank**: 1
   - **User Context**: (Select a System Administrator user)
   - **Description**: Removes plugin steps when translation config is deleted
4. Click "Register New Step"
5. After step is created, right-click the step → Register New Image
6. Configure PreImage:
   - **Image Type**: PreImage
   - **Name**: PreImage
   - **Entity Alias**: PreImage
   - **Parameters**: Select All Attributes (or minimum: mlac_sourceentitylogicalname)
7. Click "OK"

### Step 4: Verify Installation

1. In Dataverse, open an existing translation lookup configuration record
2. Check the Plugin Trace Log for any errors
3. Use the verification query below to confirm the PluginStepManager steps were registered

### Step 5: Test the Functionality

#### Test 1: Create Translation Config

1. Create a new translation lookup configuration
2. Set the source entity to a test entity (e.g., "account")
3. Save the record
4. Verify in Plugin Registration Tool:
   - Navigate to your plugin assembly
   - Expand BilingualPlugin.BilingualTranslationPlugin
   - You should see new steps for "Retrieve of account" and "RetrieveMultiple of account"

#### Test 2: Verify No Duplicates

1. Create another translation lookup config for the same entity
2. Save the record
3. Verify no duplicate steps were created

#### Test 3: Update Source Entity

1. Edit the translation lookup config
2. Change the source entity to a different entity (e.g., "contact")
3. Save the record
4. Verify:
   - Steps for the new entity were created
   - Steps for the old entity were removed (if no other configs exist)

#### Test 4: Delete Configuration

1. Delete a translation lookup configuration
2. Verify:
   - If it was the last config for that entity, steps were removed
   - If other configs exist for that entity, steps remain

### Step 6: Clean Up Manual Registrations (if applicable)

If you previously had plugin steps manually registered on all entities:

1. Query all existing plugin steps for BilingualPlugin.BilingualTranslationPlugin
2. For entities that DON'T have translation configs:
   - Delete the Retrieve and RetrieveMultiple steps
3. For entities that DO have translation configs:
   - You can leave existing steps, or
   - Delete them and let the system recreate them on next config update

## Verification Query

Use this Advanced Find query or FetchXML to verify plugin steps:

### Power Apps Advanced Find

1. Open Advanced Find
2. Look for: SDK Message Processing Steps
3. Add filter: Event Handler (Plugin Type) / Type Name / Equals / BilingualPlugin.BilingualTranslationPlugin
4. Add filter: SDK Message (Message) / Name / Equals / Retrieve (or RetrieveMultiple)
5. Add columns: Name, Stage, Mode, Primary Object Type Code (from Related SDK Message Filter)
6. Run the query

### FetchXML Query (via XrmToolBox)

```xml
<fetch>
  <entity name="sdkmessageprocessingstep">
    <attribute name="name" />
    <attribute name="stage" />
    <attribute name="mode" />
    <attribute name="rank" />
    <attribute name="description" />
    <link-entity name="sdkmessagefilter" from="sdkmessagefilterid" to="sdkmessagefilterid">
      <attribute name="primaryobjecttypecode" />
      <filter>
        <condition attribute="primaryobjecttypecode" operator="not-null" />
      </filter>
    </link-entity>
    <link-entity name="sdkmessage" from="sdkmessageid" to="sdkmessageid">
      <attribute name="name" />
      <filter>
        <condition attribute="name" operator="in">
          <value>Retrieve</value>
          <value>RetrieveMultiple</value>
        </condition>
      </filter>
    </link-entity>
    <link-entity name="plugintype" from="plugintypeid" to="plugintypeid">
      <filter>
        <condition attribute="typename" operator="eq" value="BilingualPlugin.BilingualTranslationPlugin" />
      </filter>
    </link-entity>
  </entity>
</fetch>
```

## Troubleshooting

### Issue: "Plugin type not found: BilingualPlugin.BilingualTranslationPlugin"

**Solution**: Ensure the main BilingualPlugin.BilingualTranslationPlugin class is registered in the assembly. Update the assembly first, then register the PluginStepManager.

### Issue: "Insufficient privileges to complete the operation"

**Solution**: Ensure the PluginStepManager steps are registered with a System Administrator user account.

### Issue: Plugin steps not being created

**Checklist**:
1. Verify PluginStepManager is registered on mlac_translationlookup
2. Check that all three steps (Create, Update, Delete) are registered
3. Verify PreImage is configured on Update and Delete steps
4. Check Plugin Trace Log for error messages
5. Verify the user context has System Administrator privileges

### Issue: Duplicate plugin steps created

**Solution**: This shouldn't happen if the code is working correctly. The service checks for existing steps before creating. If duplicates exist:
1. Manually delete duplicate steps
2. Check Plugin Trace Logs to identify the issue
3. Verify the query logic in PluginRegistrationService.EnsureStepExists()

### Issue: Steps not being removed when config is deleted

**Possible Causes**:
1. PreImage not configured on Delete step
2. Other translation configs exist for the same entity (expected behavior)
3. Error in the RemovePluginStepsIfNoConfigs method

**Solution**: Check Plugin Trace Log for the Delete operation to see detailed logging.

## Rollback Procedure

If you need to rollback this implementation:

1. **Disable PluginStepManager steps**:
   - In Plugin Registration Tool, locate each PluginStepManager step
   - Right-click → Unregister
2. **Manually register plugin steps**:
   - Register Retrieve and RetrieveMultiple steps for each entity that needs translation
   - Use PostOperation, Synchronous mode
3. **Remove new code** (optional):
   - Deploy previous version of the assembly without PluginStepManager

## Best Practices

1. **Test in Development First**: Always test in a dev/sandbox environment before production
2. **Backup**: Backup your solution before making changes
3. **Monitor Logs**: After deployment, monitor Plugin Trace Logs for the first few hours
4. **Document Changes**: Keep a record of when you deployed and what entities have translation configs
5. **Version Control**: Keep your plugin code in source control with clear versioning

## Security Considerations

1. **Privileged Operations**: Plugin step management requires System Administrator privileges
2. **Audit Trail**: All plugin step creation/deletion is logged in the audit trail
3. **Isolation Mode**: The plugin runs in sandbox mode for security isolation
4. **Input Validation**: All inputs are validated before processing
5. **Depth Checks**: Plugin only runs at depth 1 to prevent recursive calls

## Performance Considerations

1. **Caching**: The service caches SDK message IDs and filter IDs to reduce queries
2. **Batch Operations**: Multiple translation configs can be created efficiently
3. **Synchronous Operations**: Step management is synchronous; creating many configs at once will be sequential
4. **Cache Expiration**: Main plugin cache expires after 1 hour; new steps will be effective after cache refresh

## Support and Resources

- **Full Documentation**: See DYNAMIC_PLUGIN_REGISTRATION.md for complete technical details
- **Source Code**: Review PluginStepManager.cs and PluginRegistrationService.cs for implementation
- **Constants**: See Constants/PluginConstants.cs for all entity and field names
- **Plugin Trace Logs**: Enable in Power Platform Admin Center → Environments → Settings → Plugin trace log

## Deployment Checklist

Use this checklist for production deployment:

- [ ] Code built in Release mode
- [ ] Assembly signed with strong name key
- [ ] Tested in development/sandbox environment
- [ ] Backup of current solution created
- [ ] System Administrator user account identified for plugin context
- [ ] Plugin Registration Tool connected to target environment
- [ ] Assembly updated/registered
- [ ] PluginStepManager Create step registered with PreImage
- [ ] PluginStepManager Update step registered with PreImage
- [ ] PluginStepManager Delete step registered with PreImage
- [ ] All three steps verified in Plugin Registration Tool
- [ ] Test translation config created and verified
- [ ] Plugin Trace Logs monitored for errors
- [ ] Manual plugin steps cleaned up (if applicable)
- [ ] Documentation updated with deployment date

---

**Version**: 1.0
**Last Updated**: 2026-01-09
