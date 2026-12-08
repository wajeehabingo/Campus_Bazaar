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
Run scripts against `(localdb)\MSSQLLocalDB` in sequence using defensive/idempotent conventions (`PascalCase`, `SYSUTCDATETIME()`, explicit `PK`/`FK`/`CK`/`DF` constraints):

1. Database creation (`01_CreateDatabase.sql`) — creates `CampusBazaarDb`.
2. Core & feature tables (`02_CreateTables.sql` and subsequent schema/feature scripts) — creates `Departments`, `Users`, `Courses`, `Resources`, activity/messaging/moderation tables, `Mentors`, `ResourceReports`, and `AdminAuditLogs`.
3. Constraints (`03_AddConstraints.sql`) — enforces primary keys, foreign keys, unique constraints, check constraints, and defaults.
4. Indexes (`04_CreateIndexes.sql`) — adds nonclustered indexes on foreign keys and lookup columns.
5. Seed data (`05_SeedData.sql`) — populates baseline academic departments (`DS`, `SE`, `BDA`, `ACP`), courses, users, sample resources, and directory/lookup records.
6. Integrity verification (`06_VerifyIntegrity.sql`) — validates department seed coverage (`DS`, `SE`, `BDA`, `ACP`), foreign key enforcement, unique constraint enforcement, check/default behavior, and referential actions[cite: 13].
7. Performance tuning (`11_PerformanceTuning.sql`) — inspects indexes, execution plans, and I/O/timing statistics for search, filtering, and reporting queries[cite: 13].

## Running Scripts in SSMS
1. Open SSMS and connect to `(localdb)\MSSQLLocalDB`.
2. Open each script from `Database/Scripts/` in order.
3. Ensure `CampusBazaarDb` is selected (or `USE [CampusBazaarDb];` runs first) and press **F5** to execute.
4. For query plan analysis, toggle **Include Actual Execution Plan** (**Ctrl + M**) before running heavy queries[cite: 13].

## Troubleshooting & Team Handoff Notes
- **LocalDB not started:** Run `sqllocaldb info MSSQLLocalDB` and `sqllocaldb start MSSQLLocalDB` in PowerShell if SSMS cannot connect.
- **Schema or DTO questions:** Coordinate schema changes or mapping notes with the Backend team, and share any integration findings or slow-query logs during testing[cite: 13].