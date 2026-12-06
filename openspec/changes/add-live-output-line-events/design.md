# Design

## Approach

The executor already receives the program output line-by-line through the `OutputDataReceived` / `ErrorDataReceived` callbacks of the underlying `System.Diagnostics.Process` and funnels every line through the private methods `EnqueueInformation` (standard-output) and `EnqueueError` (standard-error). These two methods are the single point at which a line is normalized (trimmed, empty lines dropped) and added to the collected output. They are therefore the natural place to raise a per-line event, which guarantees that the lines observed through the event are identical to the lines later available via `AllStdOutLines` / `AllStdErrLines`.

Two separate events (`StandardOutputLineReceivedEvent`, `StandardErrorLineReceivedEvent`) are used instead of one event with a stream-discriminator, because this mirrors the style of the existing `ExecutionFinishedEvent`, keeps each handler trivial, and lets a consumer wire the standard-output-stream and the standard-error-stream to different sinks (for example two different files) without branching.

## Backward compatibility

The change is strictly additive: a new delegate type and two new events are added; no existing type, member, signature or behavior changes. A caller that does not subscribe sees no difference at all (`?.Invoke` is a no-op when there is no subscriber).

## Thread-safety

The events are raised directly inside the `OutputDataReceived` / `ErrorDataReceived` callbacks, which run on an internal thread, not on the caller's thread. The standard-output-handler and the standard-error-handler can run concurrently to each other. The events are raised outside the executor's internal execution-lock so that a handler cannot deadlock the executor by calling back into it. This is documented on the events.

## Scope

The events are only raised when the corresponding stream is redirected (otherwise no data is received) and are not raised for a detached execution (a detached process is not owned by the executor and its output is not redirected). This matches the existing behavior of `AllStdOutLines` / `AllStdErrLines`.
