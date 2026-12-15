## Why

Applications which are built with the api-server of GRYLibrary offer access-tokens which users generate for clients.
Such a token can currently do everything the user can do.
The applications need a common way to declare what an action requires, so that a token can be restricted to reading and to data which is not sensitive.

## What Changes

- Add the attributes `ReadOnlyOperation` and `RetrievesSensitiveData` for actions of controllers.
- Add `AccessTokenPermissions` (the switches `IsAllowedToModify` and `IsAllowedToRetrieveSensitiveData`) and `AccessTokenPermissionCheck`, which decides whether a token with these permissions is permitted to call an action.

## Capabilities

### New Capabilities

- `api-server`: declaration of the requirements of an action and the check of the permissions of an access-token against them.

## Impact

- New public types in `GRYLibrary.Core.APIServer.Utilities`. No existing behavior changes: the attributes have no effect until an application evaluates them.
