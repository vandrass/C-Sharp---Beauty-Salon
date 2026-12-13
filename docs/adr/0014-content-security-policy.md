# 0014. Content-Security-Policy

- Status: accepted
- Date: 2026-12-13

## Context
The app handles customer contact details, appointments and payments. If an attacker manages to inject a script
(through a bug in our templates or a compromised dependency), the browser runs it with the signed-in user's
session. A Content-Security-Policy (CSP) header tells the browser which scripts and connections are allowed, so an
injected script is blocked even when the injection itself succeeds.

This became practical once fonts and icons were self-hosted (ADR 0012): the app loads nothing from other sites.

Two things in the built app need care:
- The Angular build inlines critical CSS and adds a small inline `<script>` that switches the full stylesheet on.
- Angular injects component styles at runtime, and Material sets `style` attributes on elements.

## Decision
The API sends this policy on every response except PDFs (the browser's PDF viewer) and the development-only API
explorer (`/scalar`, which loads from a CDN):

```
default-src 'self'; script-src 'self' 'sha256-…'; style-src 'self' 'unsafe-inline'; img-src 'self' data:;
font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'
```

- **Scripts:** only files from our origin, plus the inline scripts found in `wwwroot/index.html` at startup, each
  allowed by its SHA-256 hash (`Common/ContentSecurityPolicy.cs`). A new build changes the hash; the server picks
  it up on start, so there is nothing to update by hand. No `'unsafe-inline'` and no `'unsafe-eval'` for scripts.
- **Styles:** `'unsafe-inline'` is allowed. A per-request nonce would require rendering `index.html` on the server
  for every page load. CSS can't run code, so we accept this.
- **Connections:** `'self'` covers the API and the SignalR WebSocket on the same host.

## Consequences
- An injected `<script>`, an inline event handler (`onclick="…"`) or a script from another site doesn't run.
- Adding a third-party script, font, analytics or error-tracking service (e.g. Sentry) means adding its host to the
  policy in `ContentSecurityPolicy.cs`, deliberately.
- Browser console errors starting "Refused to …" point to a policy violation. The `verify` skill's browser check
  shows them.
- `frame-ancestors 'none'` repeats `X-Frame-Options: DENY` for modern browsers.
