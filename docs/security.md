# Security notes

## Secrets policy
- **No secrets in the repository.** Not in code, `appsettings*.json`, `App.config`, scripts, tests or docs.
- Where secrets live:
  | Environment | Where |
  |---|---|
  | Local development | `dotnet user-secrets` (`src/BeautySalon.Api`, id `beauty-salon-api`) or environment variables |
  | CI | Not needed. Tests use Testcontainers and throw-away credentials |
  | Staging / production | Render environment variables; GitHub **environment** secrets (`RENDER_DEPLOY_HOOK`) |
- The only credentials committed are **development defaults** for local throw-away databases and the seeded dev owner
  (`owner@salon.local` / `ChangeMe-Dev-123`). They are only used in `Development`; staging and production must set
  `Seed__OwnerPassword` to something else.
- CI runs **gitleaks** on every push and pull request. A new secret fails the build.

```bash
# Local secrets example (not committed):
cd src/BeautySalon.Api
dotnet user-secrets set "ConnectionStrings:Default" "Host=...;Password=..."
```

## If a secret is committed
1. **Revoke / rotate it first** (it is public the moment it is pushed; bots scan GitHub within minutes).
2. Remove it from the code and move it to configuration.
3. Decide whether to rewrite history (below). Rotation is what actually protects you; a history rewrite only
   removes the leftover.

## Known leak in history
The initial import (commit `ca89a1a`, the first commit of the repository) contains a Gmail **app password**
in `ReportForm.cs`, and real-looking personal data in `nails.sql` and report PDFs. The current tree is clean
(see `legacy/README.md`). `.gitleaks.toml` allow-lists that one commit so CI only fails on new leaks.

**Required:** revoke the app password in the Google account (Security → 2-Step Verification → App passwords).

**Optional: rewrite history.** This is destructive. Every commit hash changes, `master` must be force-pushed, open
pull requests and every clone must be reset, and GitHub may still serve the old commits from caches or forks until
GitHub Support purges them.

```bash
# On a fresh mirror clone, after merging all open PRs:
pip install git-filter-repo
git clone --mirror https://github.com/vandrass/C-Sharp---Beauty-Salon.git && cd C-Sharp---Beauty-Salon.git
printf 'regex:(?i)NetworkCredential\\("[^"]*", "[^"]*"\\)==>NetworkCredential("REMOVED", "REMOVED")\n' > ../replacements.txt
git filter-repo --replace-text ../replacements.txt \
  --path "Reports" --path "md5_passwd.txt" --invert-paths
git push --force --mirror   # requires temporarily allowing force-push on master
```
Then remove the `[allowlist]` commit from `.gitleaks.toml` (the old hash no longer exists).

## Application security (new app)
- Passwords: ASP.NET Core Identity (PBKDF2), lockout after 5 failures, login rate limited.
- Session: HttpOnly, Secure, `SameSite=Strict` cookie; SPA served from the same origin (ADR 0004).
- Authorization: every back-office endpoint requires a staff role (`backoffice`); writes need a permission policy
  (`catalog.manage`, `customers.manage`, `staff.manage`, `scheduling.manage`, `billing.*`, `settings.manage`,
  `reports.view`, `customers.privacy`). Stylists may only progress their own appointments (ADR 0009).
- Client portal (ADR 0011): customer accounts have only the `Customer` role. Back-office endpoints answer 403 to
  them, and portal endpoints only return the caller's own data. Sign-up and resend never reveal whether an email
  is registered. Accounts link to customer records only after email confirmation. The public catalog shows staff
  first names only and is rate-limited.
- Input: validated by the API (data annotations + domain rules); all SQL via EF Core parameters; `LIKE` wildcards
  escaped.
- Headers: `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy`, HSTS outside development, and a
  Content-Security-Policy that only runs our own scripts ([ADR 0014](adr/0014-content-security-policy.md)).
- Personal data: customers are archived, never deleted. On request the Owner can export a customer's data (JSON) or
  anonymize them (profile, appointment notes, invoice contact, queued emails; issued invoices keep the name). ADR 0009.
- Exports: CSV cells starting with `=`, `+`, `-` or `@` are prefixed with `'` (spreadsheet formula injection).
