# Changelog

## 0.2.0-preview

- Go to Definition on a generated `Send` overload now opens the handler's `Handle` method directly: the generated
  declaration is mapped to it with a `#line` directive, the way Razor maps generated code back to `.razor` files.
  Works where the IDE honors `#line` mappings for navigation; elsewhere the generated overload still links to the handler.
- Shorter generated file.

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
