# Dynamic Plugin Step Registration - Architecture Diagram

## System Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                         Dataverse Environment                        │
└─────────────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────────────┐
│                    Translation Configuration                          │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │ mlac_translationlookup (Translation Lookup Config)           │  │
│  │ - mlac_sourceentitylogicalname: "account"                    │  │
│  │ - mlac_lookupfieldlogicalname: "primarycontactid"            │  │
│  │ - mlac_targetentitylogicalname: "contact"                    │  │
│  └──────────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────────┘
                              │
                              │ CREATE/UPDATE/DELETE
                              ↓
┌─────────────────────────────────────────────────────────────────────┐
│                      PluginStepManager Plugin                        │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │ Registered on mlac_translationlookup:                        │  │
│  │ - Create (PostOperation, Sync)                               │  │
│  │ - Update (PostOperation, Sync, PreImage)                     │  │
│  │ - Delete (PostOperation, Sync, PreImage)                     │  │
│  └──────────────────────────────────────────────────────────────┘  │
│                              │                                       │
│                              │ Calls                                 │
│                              ↓                                       │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │ PluginRegistrationService                                     │  │
│  │ - EnsurePluginStepsExist()                                    │  │
│  │ - RemovePluginStepsIfNoConfigs()                              │  │
│  │ - GetPluginTypeId()                                           │  │
│  │ - GetMessageId()                                              │  │
│  │ - GetMessageFilterId()                                        │  │
│  └──────────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────────┘
                              │
                              │ Creates/Deletes
                              ↓
┌─────────────────────────────────────────────────────────────────────┐
│                  Plugin Step Registration (System)                   │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │ sdkmessageprocessingstep                                      │  │
│  │ - Name: "BilingualPlugin: Retrieve of account"               │  │
│  │ - Stage: PostOperation (40)                                   │  │
│  │ - Mode: Synchronous (0)                                       │  │
│  │ - PluginType: BilingualPlugin.BilingualTranslationPlugin                        │  │
│  │ - SdkMessage: Retrieve                                        │  │
│  │ - SdkMessageFilter: account                                   │  │
│  └──────────────────────────────────────────────────────────────┘  │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │ sdkmessageprocessingstep                                      │  │
│  │ - Name: "BilingualPlugin: RetrieveMultiple of account"       │  │
│  │ - Stage: PostOperation (40)                                   │  │
│  │ - Mode: Synchronous (0)                                       │  │
│  │ - PluginType: BilingualPlugin.BilingualTranslationPlugin                        │  │
│  │ - SdkMessage: RetrieveMultiple                                │  │
│  │ - SdkMessageFilter: account                                   │  │
│  └──────────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────────┘
                              │
                              │ Triggers on Data Retrieval
                              ↓
┌─────────────────────────────────────────────────────────────────────┐
│                      BilingualPlugin.BilingualTranslationPlugin                         │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │ Registered dynamically on entities with translation configs   │  │
│  │ - Retrieve (PostOperation, Sync)                              │  │
│  │ - RetrieveMultiple (PostOperation, Sync)                      │  │
│  │                                                                │  │
│  │ Translates lookup field display names based on user language  │  │
│  └──────────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────────┘
```

## Sequence Diagrams

### Create Flow

```
User                Translation Config       PluginStepManager       PluginRegistrationService    Dataverse
 │                         │                        │                         │                      │
 │──Create Config──────────>│                        │                         │                      │
 │                         │                        │                         │                      │
 │                         │──Trigger Create Event─>│                         │                      │
 │                         │                        │                         │                      │
 │                         │                        │──Get Source Entity──────>│                      │
 │                         │                        │                         │                      │
 │                         │                        │──EnsurePluginStepsExist─>│                      │
 │                         │                        │                         │                      │
 │                         │                        │                         │──Query PluginType───>│
 │                         │                        │                         │<─Return PluginTypeId─│
 │                         │                        │                         │                      │
 │                         │                        │                         │──Query Messages─────>│
 │                         │                        │                         │<─Return MessageIds───│
 │                         │                        │                         │                      │
 │                         │                        │                         │──Query Filters──────>│
 │                         │                        │                         │<─Return FilterIds────│
 │                         │                        │                         │                      │
 │                         │                        │                         │──Check Existing Step>│
 │                         │                        │                         │<─Not Found───────────│
 │                         │                        │                         │                      │
 │                         │                        │                         │──Create Step────────>│
 │                         │                        │                         │<─Success─────────────│
 │                         │                        │                         │                      │
 │                         │                        │                         │──Create Step────────>│
 │                         │                        │                         │   (RetrieveMultiple) │
 │                         │                        │                         │<─Success─────────────│
 │                         │                        │<────────────────────────│                      │
 │                         │<──Success──────────────│                         │                      │
 │<──Config Created────────│                        │                         │                      │
```

### Delete Flow

```
User                Translation Config       PluginStepManager       PluginRegistrationService    Dataverse
 │                         │                        │                         │                      │
 │──Delete Config──────────>│                        │                         │                      │
 │                         │                        │                         │                      │
 │                         │──Trigger Delete Event──>│                         │                      │
 │                         │   (with PreImage)      │                         │                      │
 │                         │                        │                         │                      │
 │                         │                        │──Get Source Entity──────>│                      │
 │                         │                        │   (from PreImage)       │                      │
 │                         │                        │                         │                      │
 │                         │                        │──RemovePluginStepsIf────>│                      │
 │                         │                        │  NoConfigs               │                      │
 │                         │                        │                         │                      │
 │                         │                        │                         │──Query for Other────>│
 │                         │                        │                         │   Configs            │
 │                         │                        │                         │<─No Other Configs────│
 │                         │                        │                         │                      │
 │                         │                        │                         │──Query Plugin Steps─>│
 │                         │                        │                         │<─Return Steps────────│
 │                         │                        │                         │                      │
 │                         │                        │                         │──Delete Step 1──────>│
 │                         │                        │                         │<─Success─────────────│
 │                         │                        │                         │                      │
 │                         │                        │                         │──Delete Step 2──────>│
 │                         │                        │                         │<─Success─────────────│
 │                         │                        │<────────────────────────│                      │
 │                         │<──Success──────────────│                         │                      │
 │<──Config Deleted────────│                        │                         │                      │
```

### Update Flow (Source Entity Changed)

```
User              Translation Config    PluginStepManager    PluginRegistrationService    Dataverse
 │                       │                     │                      │                      │
 │──Update Config────────>│                     │                      │                      │
 │  (Change source entity)│                     │                      │                      │
 │                       │                     │                      │                      │
 │                       │──Trigger Update─────>│                      │                      │
 │                       │  Event with PreImage │                      │                      │
 │                       │                     │                      │                      │
 │                       │                     │──Get Old Entity──────>│                      │
 │                       │                     │  (from PreImage)     │                      │
 │                       │                     │                      │                      │
 │                       │                     │──Get New Entity──────>│                      │
 │                       │                     │  (from Target)       │                      │
 │                       │                     │                      │                      │
 │                       │                     │──RemovePluginStepsIf─>│                      │
 │                       │                     │  NoConfigs (old)     │                      │
 │                       │                     │                      │──Query/Delete Steps─>│
 │                       │                     │                      │<─Success─────────────│
 │                       │                     │                      │                      │
 │                       │                     │──EnsurePluginSteps───>│                      │
 │                       │                     │  Exist (new)         │                      │
 │                       │                     │                      │──Query/Create Steps─>│
 │                       │                     │                      │<─Success─────────────│
 │                       │                     │<─────────────────────│                      │
 │                       │<──Success───────────│                      │                      │
 │<──Config Updated──────│                     │                      │                      │
```

## Component Relationships

```
┌────────────────────────────────────────────────────────────────────┐
│                         Plugin Assembly                             │
│                                                                     │
│  ┌───────────────────┐          ┌──────────────────────┐          │
│  │  PluginBase.cs    │          │ PluginConstants.cs   │          │
│  │  (Base Class)     │          │ (Constants/Config)   │          │
│  └─────────┬─────────┘          └──────────────────────┘          │
│            │                                                        │
│            │ Inherits                                              │
│            │                                                        │
│  ┌─────────┴─────────────────────────────────────┐                │
│  │                                                │                │
│  │                                                │                │
│  ┌─────────▼─────────┐          ┌────────────────▼──────────────┐ │
│  │ BilingualTranslationPlugin.cs        │          │ PluginStepManager.cs          │ │
│  │ (Main Translation │          │ (Step Management)             │ │
│  │  Plugin)          │          │                               │ │
│  └───────────────────┘          └────────────┬──────────────────┘ │
│                                               │                    │
│                                               │ Uses               │
│  ┌────────────────────────────────────────────┼───────────────┐   │
│  │                                            │               │   │
│  │                Services Layer              │               │   │
│  │  ┌──────────────────────────┐   ┌─────────▼─────────────┐ │   │
│  │  │ ConfigurationService.cs  │   │ PluginRegistration    │ │   │
│  │  │ (Config Management)      │   │ Service.cs            │ │   │
│  │  └──────────────────────────┘   │ (Step Management)     │ │   │
│  │                                  └───────────────────────┘ │   │
│  │  ┌──────────────────────────┐                             │   │
│  │  │ LanguageService.cs       │                             │   │
│  │  │ (Language Detection)     │                             │   │
│  │  └──────────────────────────┘                             │   │
│  │                                                            │   │
│  │  ┌──────────────────────────┐                             │   │
│  │  │ TranslationService.cs    │                             │   │
│  │  │ (Translation Logic)      │                             │   │
│  │  └──────────────────────────┘                             │   │
│  └────────────────────────────────────────────────────────────┘   │
│                                                                     │
│  ┌──────────────────────────────────────────────────────────────┐ │
│  │                    Models Layer                               │ │
│  │  ┌──────────────────────┐   ┌───────────────────────────┐   │ │
│  │  │ TranslationTable     │   │ TranslationLookup         │   │ │
│  │  │ Config.cs            │   │ Config.cs                 │   │ │
│  │  └──────────────────────┘   └───────────────────────────┘   │ │
│  └──────────────────────────────────────────────────────────────┘ │
│                                                                     │
│  ┌──────────────────────────────────────────────────────────────┐ │
│  │                    Helpers Layer                              │ │
│  │  ┌──────────────────────┐                                    │ │
│  │  │ CacheManager.cs      │                                    │ │
│  │  │ (Caching)            │                                    │ │
│  │  └──────────────────────┘                                    │ │
│  └──────────────────────────────────────────────────────────────┘ │
└────────────────────────────────────────────────────────────────────┘
```

## Data Flow

```
┌────────────────────────────────────────────────────────────────────┐
│                    Runtime Execution Flow                           │
└────────────────────────────────────────────────────────────────────┘

1. Configuration Phase
   ─────────────────────
   User creates translation config
           │
           ▼
   PluginStepManager executes
           │
           ▼
   PluginRegistrationService queries system tables
           │
           ▼
   Plugin steps created in sdkmessageprocessingstep
           │
           ▼
   Configuration complete

2. Translation Phase
   ──────────────────
   User retrieves record (e.g., account)
           │
           ▼
   Dataverse triggers Retrieve message
           │
           ▼
   BilingualTranslationPlugin executes (PostOperation)
           │
           ▼
   ConfigurationService loads configs from cache
           │
           ▼
   LanguageService detects user language
           │
           ▼
   TranslationService translates lookup fields
           │
           ▼
   Modified entity returned to user

3. Cleanup Phase
   ──────────────
   User deletes translation config
           │
           ▼
   PluginStepManager executes
           │
           ▼
   PluginRegistrationService checks for other configs
           │
           ├─ Other configs exist → Keep steps
           │
           └─ No other configs → Delete steps
                   │
                   ▼
           Cleanup complete
```

## Security Model

```
┌────────────────────────────────────────────────────────────────────┐
│                         Security Layers                             │
└────────────────────────────────────────────────────────────────────┘

┌────────────────────────────────────────────────────────────────────┐
│ PluginStepManager                                                   │
│ ┌────────────────────────────────────────────────────────────────┐ │
│ │ Execution Context: System Administrator User                   │ │
│ │ Required for: sdkmessageprocessingstep CRUD operations         │ │
│ └────────────────────────────────────────────────────────────────┘ │
└────────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌────────────────────────────────────────────────────────────────────┐
│ BilingualTranslationPlugin (Main Translation Plugin)                                   │
│ ┌────────────────────────────────────────────────────────────────┐ │
│ │ Execution Context: Calling User                                │ │
│ │ Permissions: Read access to source and target entities         │ │
│ │ Sandbox Mode: Isolation for security                           │ │
│ └────────────────────────────────────────────────────────────────┘ │
└────────────────────────────────────────────────────────────────────┘
```

---

**Version**: 1.0
**Last Updated**: 2026-01-09
