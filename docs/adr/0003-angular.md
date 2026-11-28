# 0003. Angular for the frontend

- Status: accepted (supersedes the earlier Blazor and React proposals)
- Date: 2026-11-28

## Context
The developer comes from C#/.NET and wants a frontend that is common in .NET companies, with strong conventions.

## Decision
Angular 22: standalone components, signals, zoneless change detection, `OnPush`, reactive forms, Angular Material 3.
One folder per feature under `src/app/features`, shared infrastructure in `src/app/core`. Vitest for unit tests,
angular-eslint and Prettier for style.

## Consequences
- Dependency injection, services and TypeScript classes feel familiar to C# developers.
- Router, forms, HTTP client and testing are built in, so there are fewer libraries to choose.
- Fewer third-party calendar components than React; for the scheduling calendar evaluate FullCalendar (Angular
  package) or a custom CSS-grid day view.
