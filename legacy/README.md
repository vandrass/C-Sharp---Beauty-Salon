# Legacy WinForms app (reference only)

The original desktop app (.NET Framework 4.6.1, WinForms, MariaDB). It is kept for reference and as the source for the
data migration (backlog epic E7). New work happens in `src/` and `frontend/`; see the root README.

## What was cleaned up
- Build output, NuGet packages, `.vs/` and user files are no longer tracked.
- Generated report PDFs (customer data) and `md5_passwd.txt` were removed.
- `database/nails.sql` contains **fictional data only**. Names, phones (`052…`/`053…`) and emails (`@example.com`) were
  anonymized; IDs and relationships are unchanged so migration tests stay realistic.
- No credentials in source:
  - SMTP: read from the `SALON_SMTP_USER` / `SALON_SMTP_PASSWORD` environment variables (or `appSettings` in
    `App.config` locally; never commit real values).
  - PayPal: merchant button IDs were replaced with `YOUR_PAYPAL_BUTTON_ID` placeholders.
- SQL injection in the search screens was fixed with parameters.

> **Git history:** the first commit (`ca89a1a`) still contains the old Gmail app password and the original data.
> The password must be **revoked** in the Google account (Security → App passwords). That makes the leaked value
> useless. Rewriting history would require force-pushing `master`; see `docs/security.md`.

## Running it (Windows only)
1. Install Visual Studio 2022 (".NET desktop development"), MariaDB 10.4+ or MySQL 8, and
   [MySQL Connector/NET 8](https://dev.mysql.com/downloads/connector/net/) (the project references its install path).
2. Import the database: `mysql -u root < database/nails.sql`.
3. Open `Final project - Salon.sln`, restore NuGet packages and run.
4. Sign in with the sample accounts `admin` / `admin` (owner) or `secretary` / `admin`. These are **sample**
   credentials, stored as unsalted MD5 like the original app did. Never reuse them anywhere.

Known issues are listed in `docs/MODERNIZATION_PLAN.md` §2.3 (e.g. `yt_DesignUI.dll` comes from a separate project
that is not in this repository).
