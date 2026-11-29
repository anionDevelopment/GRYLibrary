# Spec Delta

## ADDED Requirements

### Requirement: Caller-defined environment-variables are passed to the child-process

The executor SHALL let the caller define environment-variables that are applied to the started child-process. Each defined variable SHALL create a new environment-entry for the child-process or override an inherited entry with the same name; environment-variables that are not defined SHALL stay inherited from the executor's process unchanged.

#### Scenario: A defined variable is visible in the child-process

- **WHEN** a program is executed with an environment-variable defined that is not present in the executor's environment
- **THEN** the started child-process sees that variable with the given value

#### Scenario: A defined variable overrides an inherited one

- **WHEN** a program is executed with an environment-variable defined whose name also exists in the executor's environment
- **THEN** the started child-process sees the defined value, not the inherited one

#### Scenario: Undefined variables stay inherited

- **WHEN** a program is executed with at least one environment-variable defined
- **THEN** the child-process still inherits all other environment-variables of the executor's process

### Requirement: Environment-variables are supported for every waiting-state

The executor SHALL apply caller-defined environment-variables to the child-process regardless of the waiting-state, so that synchronous, owned asynchronous and detached executions all start the child-process with the defined variables.

#### Scenario: Defined variables apply to a detached execution

- **WHEN** a program is executed detached with an environment-variable defined
- **THEN** the detached child-process is started with that variable in its environment

#### Scenario: No defined variables leaves the environment unchanged

- **WHEN** a program is executed without any defined environment-variable
- **THEN** the child-process is started with exactly the inherited environment, as before
