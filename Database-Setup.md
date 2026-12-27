# Campus Bazaar — Database Setup & Execution Guide

This guide documents how to set up, populate, verify, and tune **`CampusBazaarDb`** on SQL Server LocalDB (`(localdb)\MSSQLLocalDB`) for the **Campus Bazaar** project.

## Prerequisites
- **SQL Server Express LocalDB** (`(localdb)\MSSQLLocalDB`) installed and running.
- **SQL Server Management Studio (SSMS)** (or `sqlcmd` in PowerShell).
- **Git** with access to the `Campus_Bazaar` repository on branch `feature/database-foundation`.

## Academic Departments Standard
Core academic departments standardized across `dbo.Departments` and seed scripts:
- **`DS`** — Data Science
- **`SE`** — Software Engineering
- **`BDA`** — Business Data Analytics
- **`ACP`** — Applied Computing

## Script Execution Order
Run scripts against `(localdb)\MSSQLLocalDB` in the following order for a fresh database:

1. `01_CreateDatabase.sql` — creates `CampusBazaarDb`.
2. `02_CreateTables.sql` — creates core tables.
3. `03_AddConstraints.sql` — adds primary keys, foreign keys, unique constraints, checks, and defaults.
4. `04_CreateIndexes.sql` — adds indexes.
5. `05_SeedData.sql` — inserts baseline departments, courses, users, and sample records.
6. Feature schema scripts: `06_ActivityTracking.sql`, `07_Messaging.sql`, `08_Moderation.sql`, `09_Mentorship.sql`, `10_ReportingAndAdminAudit.sql`.
7. `12_ChatMessages_24h.sql` where required by the current chat schema.
8. `13_ResourceRatings.sql`, `14_Announcements.sql`, and `15_AllowPendingAccounts.sql`.
9. `16_StudentInvitations.sql` — creates/validates the invitation workflow schema.
10. `17_StudentCourseCatalog.sql` — adds the current DS course catalog.
11. `19_CourseCatalogConsistency.sql` — normalizes the DSA code to `CSC200` and safely redirects any resources attached to the legacy `CSC-200` course row. Back up the database before running it.

Run diagnostics and tuning separately after setup: `18_StudentInvitations_Diagnostics.sql`, `06_VerifyIntegrity.sql`, and `11_PerformanceTuning.sql`. Do not rerun non-idempotent core schema scripts on an existing database. For an existing database, back it up and apply only the migration/feature scripts appropriate to its current schema.

## Running Scripts in SSMS
1. Open SSMS and connect to `(localdb)\MSSQLLocalDB`.
2. Open each script from `Database/Scripts/` in order.
3. Ensure `CampusBazaarDb` is selected (or `USE [CampusBazaarDb];` runs first) and press **F5** to execute.
4. For query plan analysis, toggle **Include Actual Execution Plan** (**Ctrl + M**) before running heavy queries[cite: 13].

## Troubleshooting & Team Handoff Notes
- **LocalDB not started:** Run `sqllocaldb info MSSQLLocalDB` and `sqllocaldb start MSSQLLocalDB` in PowerShell if SSMS cannot connect.
- **Schema or DTO questions:** Coordinate schema changes or mapping notes with the Backend team, and share any integration findings or slow-query logs during testing[cite: 13].