# Dynamic Plugin Step Registration

## Overview

This implementation provides a dynamic plugin step management system that automatically registers and unregisters plugin steps based on translation configuration records. This approach significantly reduces overhead by only registering plugin steps for entities that actually have translation configurations.

## Architecture

### Components

1. **PluginStepManager.cs** - Main plugin that monitors translation configuration changes
2. **PluginRegistrationService.cs** - Service class that handles programmatic plugin step management
3. **PluginConstants.cs** (Enhanced) - Added constants for plugin registration entities and fields

### How It Works

```
Translation Config Created/Updated/Deleted
    ↓
PluginStepManager Plugin Triggered
    ↓
PluginRegistrationService Called
    ↓
Plugin Steps Registered/Unregistered Dynamically
```

## Plugin Registration Requirements

### PluginStepManager Plugin

The `PluginStepManager` plugin must be registered on the `mlac_translationlookup` entity with the following steps:

#### Step 1: Create (PostOperation, Synchronous)
- **Message**: Create
- **Entity**: mlac_translationlookup
- **Stage**: PostOperation (40)
- **Mode**: Synchronous
- **Rank**: 1
- **Images**: None required
- **Description**: Automatically creates Retrieve/RetrieveMultiple plugin steps when a new translation config is created

#### Step 2: Update (PostOperation, Synchronous)
- **Message**: Update
- **Entity**: mlac_translationlookup
- **Stage**: PostOperation (40)
- **Mode**: Synchronous
- **Rank**: 1
- **Filtering Attributes**: mlac_sourceentitylogicalname
- **Images**:
  - PreImage (required) - All fields
- **Description**: Manages plugin steps when the source entity is changed in a translation config

#### Step 3: Delete (PostOperation, Synchronous)
- **Message**: Delete
- **Entity**: mlac_translationlookup
- **Stage**: PostOperation (40)
- **Mode**: Synchronous
- **Rank**: 1
- **Images**:
  - PreImage (required) - All fields
- **Description**: Removes Retrieve/RetrieveMultiple plugin steps if no other translation configs exist for the entity

### Security Requirements

**CRITICAL**: The `PluginStepManager` plugin MUST be registered with a user account that has **System Administrator** privileges. This is because the plugin needs to:

1. Query and modify `sdkmessageprocessingstep` records
2. Query `sdkmessage`, `sdkmessagefilter`, and `plugintype` system entities
3. Create and delete plugin registration records

## Behavior Details

### Create Operation

When a new translation lookup configuration is created:

1. Plugin extracts the `mlac_sourceentitylogicalname` field value
2. Checks if Retrieve/RetrieveMultiple plugin steps already exist for that entity
3. If steps don't exist, creates them with the following specifications:
   - **Stage**: PostOperation (40)
   - **Mode**: Synchronous (0)
   - **Rank**: 1
   - **Plugin Type**: BilingualPlugin.BilingualTranslationPlugin

### Update Operation

When a translation lookup configuration is updated:

1. Plugin checks if the `mlac_sourceentitylogicalname` field was changed
2. If not changed, exits early (no action needed)
3. If changed:
   - Checks if other active configs exist for the OLD source entity
   - If no other configs exist, removes plugin steps for the OLD entity
   - Ensures plugin steps exist for the NEW source entity

### Delete Operation

When a translation lookup configuration is deleted:

1. Plugin retrieves the source entity from the PreImage
2. Queries for other active translation configs for that entity
3. If no other configs exist, removes the Retrieve/RetrieveMultiple plugin steps
4. If other configs still exist, keeps the plugin steps

## Key Features

### Performance Optimizations

1. **Caching**: The PluginRegistrationService caches SDK message IDs, plugin type IDs, and message filter IDs to reduce database queries
2. **Existence Checks**: Before creating steps, the service checks if they already exist to avoid duplicates
3. **Batch Operations**: Multiple related operations are performed efficiently

### Safety Mechanisms

1. **Depth Check**: Plugin only executes at depth 1 to prevent infinite loops
2. **Null Validation**: All inputs are validated before processing
3. **Error Handling**: Comprehensive try-catch blocks with detailed error messages
4. **Transaction Safety**: All operations are atomic and transactional

### Thread Safety

The implementation handles concurrent operations safely:
- Multiple users creating configs simultaneously
- Race conditions when checking if configs exist before deleting steps
- Cache consistency across plugin instances

## Error Handling

### Common Errors and Solutions

#### Error: "Plugin type not found: BilingualPlugin.BilingualTranslationPlugin"
**Cause**: The main bilingual plugin assembly is not registered in Dataverse
**Solution**: Register the BilingualPlugin assembly before registering the PluginStepManager

#### Error: "SDK Message Filter not found for entity: [entityname]"
**Cause**: The entity doesn't support Retrieve/RetrieveMultiple messages (unlikely for standard entities)
**Solution**: Verify the entity supports these messages; custom entities should support them by default

#### Error: "Failed to manage plugin steps... System Administrator privileges"
**Cause**: The plugin user account doesn't have sufficient privileges
**Solution**: Register the plugin with a System Administrator user account

### Logging and Diagnostics

All operations are logged via ITracingService with the prefix `[PluginStepManager]` or `[PluginRegistrationService]`. To troubleshoot:

1. Enable plugin trace logs in Power Platform admin center
2. Reproduce the issue
3. Download and review the plugin trace log
4. Look for error messages with detailed stack traces

## Testing Strategy

### Unit Testing Approach

1. **Mock Services**: Mock IOrganizationService to test logic without database
2. **Test Scenarios**:
   - Creating first config for an entity
   - Creating second config for same entity (should not duplicate steps)
   - Updating source entity field
   - Deleting last config for an entity (should remove steps)
   - Deleting config when others exist (should keep steps)

### Integration Testing Approach

1. **Test in Development Environment First**
2. **Test Scenarios**:
   - Create a translation lookup config and verify steps are created
   - Create another config for same entity and verify no duplicates
   - Update the source entity and verify old steps removed, new steps created
   - Delete one config and verify steps remain
   - Delete last config and verify steps are removed

### Verification Queries

To verify plugin steps were created/deleted correctly:

```javascript
// FetchXML to check for steps
<fetch>
  <entity name="sdkmessageprocessingstep">
    <attribute name="name" />
    <attribute name="stage" />
    <attribute name="mode" />
    <link-entity name="sdkmessagefilter" from="sdkmessagefilterid" to="sdkmessagefilterid">
      <attribute name="primaryobjecttypecode" />
    </link-entity>
    <link-entity name="sdkmessage" from="sdkmessageid" to="sdkmessageid">
      <attribute name="name" />
    </link-entity>
    <link-entity name="plugintype" from="plugintypeid" to="plugintypeid">
      <filter>
        <condition attribute="typename" operator="eq" value="BilingualPlugin.BilingualTranslationPlugin" />
      </filter>
    </link-entity>
  </entity>
</fetch>
```

## Migration Path

### From Static Registration to Dynamic Registration

If you currently have plugin steps registered manually on all entities:

1. **Deploy the new code**: Update the assembly with PluginStepManager and PluginRegistrationService
2. **Register PluginStepManager**: Follow the registration requirements above
3. **Test in dev**: Create a test translation config and verify steps are created
4. **Clean up manual steps**:
   - Query all manually registered steps for BilingualPlugin.BilingualTranslationPlugin
   - For entities WITHOUT translation configs, delete the steps
   - For entities WITH translation configs, leave them (or delete and let system recreate)
5. **Deploy to production**: Follow same process in production environment

## Maintenance

### Adding Support for Additional Messages

To extend this to support other messages (e.g., Update, Create):

1. Update `PluginRegistrationService.EnsurePluginStepsExist()` to include new messages
2. Add new message constants to `PluginConstants.cs`
3. Update the main bilingual plugin to handle the new messages

### Monitoring

Recommended monitoring:

1. **Track plugin failures**: Monitor plugin trace logs for PluginStepManager errors
2. **Audit step creation**: Periodically verify that all entities with translation configs have proper steps
3. **Performance metrics**: Monitor execution time of PluginStepManager operations

## Best Practices

1. **Always use PreImage**: For Update and Delete operations, always configure PreImage to access previous values
2. **Test in sandbox first**: Test all changes in a development/sandbox environment before production
3. **Document custom behavior**: If you customize this implementation, document the changes
4. **Version control**: Keep plugin code in version control with clear commit messages
5. **Backup before deployment**: Always backup the environment before deploying plugin changes

## Limitations and Considerations

1. **System Administrator Required**: The plugin must run with elevated privileges
2. **Synchronous Only**: Plugin step management is synchronous; creating many steps at once may impact performance
3. **Single Plugin Type**: Currently hardcoded to manage steps for BilingualPlugin.BilingualTranslationPlugin only
4. **No Rollback**: If step creation fails, partial changes may remain (though unlikely)
5. **Cache Timing**: The main bilingual plugin's cache needs to be refreshed after new steps are added (current implementation has 1-hour cache expiration)

## Future Enhancements

Potential improvements for future versions:

1. **Bulk Operations**: Support for bulk create/delete of translation configs
2. **Custom Configuration**: Allow configuration of stage, mode, and rank via settings
3. **Multi-Plugin Support**: Support managing steps for multiple plugin types
4. **Async Operations**: Consider using async steps for non-critical operations
5. **Health Checks**: Add automated health check to verify all entities with configs have proper steps
6. **Audit Logging**: Create custom entity to track all plugin step management operations

## Support and Troubleshooting

For issues or questions:

1. Check the plugin trace logs for detailed error messages
2. Verify the PluginStepManager is registered correctly with all required images
3. Confirm the plugin user has System Administrator privileges
4. Ensure the BilingualPlugin assembly is registered and up-to-date
5. Review this documentation for common error scenarios

---

**Version**: 1.0
**Last Updated**: 2026-01-09
**Author**: Bilingual Plugin Development Team
