# 0004. Cookie authentication, same-origin SPA (BFF)

- Status: accepted
- Date: 2026-11-28

## Context
The legacy app stored unsalted MD5 password hashes and connected to the database directly from every PC.
JWTs kept in `localStorage` are exposed to any XSS.

## Decision
ASP.NET Core Identity (PBKDF2 hashing, lockout) with an HttpOnly, Secure, `SameSite=Strict` cookie. The Angular
app is served by the API from the same origin, so no tokens exist in JavaScript and no CORS is needed. Login is
rate limited. Endpoints depend on permission policies (`catalog.manage`), not on role names.

## Consequences
- Simple and secure for a browser-only app. `SameSite=Strict` is the CSRF defence; if the app ever needs
  cross-site embedding, add antiforgery tokens.
- A future mobile app would need token-based auth (add it then, alongside cookies).
- Legacy MD5 passwords are not migrated: users get a reset/invite link.
