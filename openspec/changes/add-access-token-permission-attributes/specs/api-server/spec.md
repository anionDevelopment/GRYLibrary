## ADDED Requirements

### Requirement: An action declares what an access-token needs to call it

An action of a controller SHALL be treated as modifying data unless it is marked with `ReadOnlyOperation`, and it SHALL be
treated as returning sensitive data only if it is marked with `RetrievesSensitiveData`.

#### Scenario: An action without an attribute

- **WHEN** an action has neither of the two attributes
- **THEN** it is treated as modifying data and as not returning sensitive data

### Requirement: The permissions of an access-token are checked against the action

`AccessTokenPermissionCheck.IsPermitted` SHALL permit an action only if the access-token is allowed to modify whenever the
action modifies data and is allowed to retrieve sensitive data whenever the action returns sensitive data.

#### Scenario: A token which is not allowed to modify calls a modifying action

- **WHEN** the action is not marked with `ReadOnlyOperation` and the token has `IsAllowedToModify` = `false`
- **THEN** the action is not permitted

#### Scenario: A token which is not allowed to retrieve sensitive data calls an action which returns sensitive data

- **WHEN** the action is marked with `RetrievesSensitiveData` and the token has `IsAllowedToRetrieveSensitiveData` = `false`
- **THEN** the action is not permitted

#### Scenario: A token without any permission calls a read-only action which is not sensitive

- **WHEN** the action is marked with `ReadOnlyOperation` and not with `RetrievesSensitiveData`
- **THEN** the action is permitted
