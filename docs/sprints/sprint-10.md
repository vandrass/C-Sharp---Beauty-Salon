# Sprint 10: Ready for go-live

**Goal:** customers get emails in their own language, dependencies are current, and the app sends a
Content-Security-Policy header ([ADR 0013](../adr/0013-i18n.md), [ADR 0014](../adr/0014-content-security-policy.md)).

## Done
| Story | Notes |
|---|---|
| E10-1 Emails in the customer's language | Customers have a preferred email language (front desk, or the customer's own choice in the portal). Accounts remember the language last picked in the app. The salon has a default language for everyone else. Every email exists in English, Hebrew (right to left) and Russian, with dates in that language ("вторник 5 мая"). Migration `EmailLanguage`: three new columns, nullable or with a default, so rolling back is safe |
| E10-2 Dependencies | .NET 10.0.16 packages, MailKit, Scalar, xUnit; Angular 22.3.3; Playwright, axe-core, typescript-eslint; newer GitHub Actions. Node moved to 24 LTS in CI and Docker. Dependabot now skips majors that leave the LTS lines (.NET 11, Node 25, SignalR client 11) and TypeScript majors (Angular decides) |
| E10-3 Content-Security-Policy | Only our own scripts run; the build's one inline script is allowed by its hash, computed at startup. Styles keep `'unsafe-inline'` (Angular and Material set styles at runtime). No violations on any page, SignalR still connects |

Also:
- Fixed an order-dependent integration test: the reminder test counted reminders across the shared test database,
  so billing tests booked a day earlier sometimes made it fail. It now checks its own appointment.
- The Material update labels the autocomplete list like its input, so one e2e test now finds the field by its
  combobox role.
- Emails got a viewport meta tag, so phones show them at the right size.

## Not done / moved
- **Receipt PDFs** stay English (the email around them is translated).
- **Native-speaker review** of the Hebrew and Russian texts (backlog, before go-live).
- **The superseded Dependabot PRs** (#2–#5, #7–#9, #11, #12, #23–#26, #29) are covered by this sprint or ignored by
  policy. Closing them is the owner's call.

## Review / demo
1. Open `/book` in **עברית**, sign up, and open the confirmation email from `.mail/`: Hebrew, right to left.
2. Book an appointment, then switch the app to **Русский**. The next booking email is in Russian.
3. As the owner, open a customer and set **Email language**. In **Settings**, set the salon's email language.
4. In the browser's developer tools, check the `Content-Security-Policy` response header on `/`.

## Retrospective
- **Went well:** the typed dictionaries from Sprint 9 had a server twin in a few hours. The same placeholder check
  now guards the email texts.
- **Went well:** running the browser suite on the updated packages caught a Material change before CI did.
- **To improve:** Dependabot PRs sat open for months and one of them (TypeScript 7) could never pass. Action: the
  ignore rules now encode the LTS policy, and dependency updates are a standing item in sprint planning.
- **To improve:** a test that counts rows across a shared database is order-dependent. Action: assert on data the
  test created (the `verify` skill already says so for e2e; the same goes for integration tests).
