# SnapStack - Claude Code Guidelines

## Infrastructure

- **Runtime:** .NET 10
- **Platforms:** Windows and Linux (tested in CI); macOS expected to work

## Context

- The design, its decisions and known gaps live in `docs/plan.md`; keep it in sync with the code.
- `docs/history/` holds the original implementation plans; they are historical and not updated.
- This is a public open-source repository: never commit personal data (names, local paths, descriptions of
  anyone's photos, photos themselves). Evidence from real libraries goes into docs as counts and generic descriptions.

## .NET Development Principles

### SOLID

- **Single Responsibility:** Each class/method does one thing. Pipeline steps, strategies, and analyzers are separate classes.
- **Open/Closed:** Use interfaces and abstractions (e.g., `IGroupingStrategy`, `IMetadataReader`) so behavior is extended by adding new implementations, not modifying existing ones.
- **Liskov Substitution:** Any implementation of an interface must be fully interchangeable without breaking callers.
- **Interface Segregation:** Keep interfaces focused. Don't force implementers to depend on methods they don't use.
- **Dependency Inversion:** Depend on abstractions, not concretions. Use dependency injection throughout.

### KISS (Keep It Simple, Stupid)

- Prefer straightforward solutions over clever ones.
- If a feature can be done in 20 lines without a pattern, don't introduce a pattern.
- Avoid premature optimization — profile first, optimize second.
- Use built-in .NET APIs before reaching for external libraries.

### YAGNI (You Aren't Gonna Need It)

- Don't build features until they're needed.
- Don't add configuration options "just in case."
- Don't create abstractions for things that only have one implementation today — extract when the second use case arrives.
- Future considerations in the plan are explicitly deferred — don't implement them unless asked.

### General .NET Conventions

- Use `async/await` for I/O-bound operations.
- Use `CancellationToken` on all async methods.
- Prefer records for immutable data models.
- Use nullable reference types (`enable` in all projects).
- Follow standard C# naming: `PascalCase` for public members, `_camelCase` for private fields.
- Keep methods short — if it doesn't fit on a screen, break it up.
- Write meaningful exception messages. Don't swallow exceptions silently.
- Use `ILogger<T>` for logging, not `Console.WriteLine`.

### Testing

- Unit test each layer independently.
- Use descriptive test names: `MethodName_Scenario_ExpectedResult`.
- Test edge cases: missing metadata, corrupt files, empty directories.
- Don't mock what you don't own — wrap external libraries behind interfaces first.

### Code Quality

- No dead code. If it's not used, delete it.
- No commented-out code in commits.
- Don't add comments that restate what the code does — comment the *why* when it's non-obvious.
- Prefer explicit over implicit (e.g., named arguments for booleans).
