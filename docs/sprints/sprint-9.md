# Sprint 9: Design refresh and languages

**Goal:** a calmer, more elegant look for the client portal and the back office, accessible to WCAG 2.2 AA, and
the whole app in Hebrew (right to left) and Russian as well as English
([ADR 0012](../adr/0012-design-system.md), [ADR 0013](../adr/0013-i18n.md)).

Three pull requests: #21 (design), #22 (languages, part 1: sign-in and the client portal), #23 (languages, part 2:
the back office).

## Done
| Story | Notes |
|---|---|
| E9-1 Design system | "Soft & elegant": plum, rose-gold, warm cream. Playfair Display / Frank Ruhl Libre headings, Inter / Noto Sans Hebrew text, all self-hosted. Tokens for spacing, radius and shadow. Living style guide at `/styleguide` instead of Storybook |
| E9-2 Client portal look | Hero with salon details, service cards, day and time pickers sized for thumbs, a sticky booking summary |
| E9-3 Back-office polish | Calendar density (comfortable / compact, remembered per browser), consistent empty states, dashboard tiles |
| E9-4 Accessibility | axe-core runs in CI on public and back-office pages, light and dark mode. Fixed: chart roles, label-in-name on the account button, calendar column roles, dark-mode "Paid" contrast, a 24px tap target |
| E9-5 Hebrew and Russian | Typed dictionaries (≈ 600 texts per language). Language picker in every layout. Right-to-left layout via logical CSS. Locale-aware dates, money, durations, chart numbers and paginator. Server error codes translated |

Also:
- Time ranges ("09:00–17:00") are isolated left to right, so they don't flip in Hebrew.
- Shared labels (appointment statuses, payment methods, weekdays, roles) are translated once, where they are defined.
- A unit test keeps the dictionaries honest: same keys, no empty texts, every plural form Russian and Hebrew need,
  and the same `{placeholders}` as English.

## Not done / moved
- **Emails and PDF receipts** stay in English. Sending them in the customer's language needs the language stored
  with the account (backlog, "Later").
- **The `/styleguide` page** stays English: it is a developer tool.
- **Native-speaker review** of the Hebrew and Russian texts before go-live (backlog).
- **Illustrations** for empty states need a designer or a licensed set ("Later").

## Review / demo
1. Open `/book` on a phone, then switch to **עברית** with the globe button. The page mirrors and the dates read
   "יום ראשון, 6 בדצמבר".
2. Sign in as the owner in **Русский**. Check the dashboard ("Доброе утро"), the calendar, an invoice and a report.
3. Enter a wrong password in each language; the message is translated.
4. Toggle dark mode in the OS and open `/styleguide`.

## Retrospective
- **Went well:** typed keys turned translation into a compile-time check. A missing Hebrew text or a typo in a
  key fails the build, not the user.
- **Went well:** running axe in Hebrew found a real issue (a phone link below the 24px target) that the English
  run could not see.
- **To improve:** about 600 strings took most of the sprint. Next time, put new UI text in `en.ts` from the start
  (the `add-feature` skill now says so) rather than translating afterwards.
- **To improve:** right-to-left problems hide in places a type check can't see, such as time ranges flipping.
  Action: the `verify` skill checks one page in Hebrew at phone width.
