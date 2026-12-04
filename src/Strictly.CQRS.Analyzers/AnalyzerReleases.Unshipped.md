; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
STRICT001 | Strictly.CQRS | Warning | HandlerAnalyzer, handler declared in a different file than its request
STRICT002 | Strictly.CQRS | Error | HandlerAnalyzer, request must be exactly one command or one query
STRICT003 | Strictly.CQRS | Error | HandlerAnalyzer, request has more than one handler
