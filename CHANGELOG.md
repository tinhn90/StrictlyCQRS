# Changelog

## 0.1.0-preview

First preview.

- `ICommand`, `ICommand<T>`, `IQuery<T>` with exactly one handler each; `INotification` with any number of handlers.
- `ISender` / `IPublisher` / `IMediator` with a MediatR-like `Send` and `Publish`.
- Pipeline behaviors in registration order; constraints (`IBaseCommand`, `IBaseQuery`) select which requests a behavior applies to.
- `AddStrictlyCqrs`: assembly scanning, startup validation (missing handler, duplicate handler, command-and-query).
- `LoggingBehavior` (durations, slow-request warnings).
- `Strictly.CQRS.FluentValidation`: `ValidationBehavior`.
- Source generator: a `Send` overload per request whose documentation links to the handler, so Go to Definition leads to it.
- Analyzers STRICT001 (handler in the same file as its request), STRICT002 (exactly one command or query), STRICT003 (exactly one handler).
