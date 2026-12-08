# Changelog

## 1.0.1

First stable release with Go to Definition support that works in every IDE.
`1.0.0` was published from the `0.2.0-preview` commit by mistake and still uses the `#line` mapping; use `1.0.1`.

- Each generated `Send` overload carries `[HandledBy(typeof(TheHandler))]` (new `HandledByAttribute` in Abstractions):
  F12 on `Send` opens the generated overload, and Ctrl+Click / F12 on the handler type right above it opens the handler.
  Works the same in Visual Studio, VS Code and Rider.
- Removed the `#line` mapping added in 0.2.0-preview: neither Rider nor the Roslyn language server (VS Code) follows it
  for Go to Definition, and it put absolute paths into generated code.

## 1.0.0

Same code as 0.2.0-preview.

## 0.3.0-preview (not published)


- Each generated `Send` overload carries `[HandledBy(typeof(TheHandler))]` (new `HandledByAttribute` in Abstractions):
  F12 on `Send` opens the generated overload, and Ctrl+Click / F12 on the handler type right above it opens the handler.
  Works the same in Visual Studio, VS Code and Rider.
- Removed the `#line` mapping added in 0.2.0-preview: neither Rider nor the Roslyn language server (VS Code) follows it
  for Go to Definition, and it put absolute paths into generated code.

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
