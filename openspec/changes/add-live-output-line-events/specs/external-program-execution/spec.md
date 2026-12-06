# Spec Delta

## ADDED Requirements

### Requirement: The executor raises a per-line event while the program is still running

The executor SHALL raise a public event for each line received on the standard-output-stream and a public event for each line received on the standard-error-stream, at the moment the line is received while the program is still running. Each raised line SHALL equal the line that is also added to the executor's collected output, so that the lines observed through the events equal the lines available after the execution has finished.

#### Scenario: Each standard-output-line is reported while running

- **WHEN** a program that writes several lines to its standard-output-stream is executed with the standard-output-stream redirected and a handler subscribed to the standard-output-line event
- **THEN** the handler is called once for each line, in the order the lines were written, and the reported lines equal the executor's collected standard-output-lines

#### Scenario: Each standard-error-line is reported while running

- **WHEN** a program that writes several lines to its standard-error-stream is executed with the standard-error-stream redirected and a handler subscribed to the standard-error-line event
- **THEN** the handler is called once for each line, in the order the lines were written, and the reported lines equal the executor's collected standard-error-lines

#### Scenario: Not subscribing keeps the existing behavior

- **WHEN** a program is executed without any handler subscribed to the per-line events
- **THEN** the execution behaves exactly as before and the collected output is unchanged
