
# Campus Bazaar

Campus Bazaar is a campus resource-sharing application for students, with an ASP.NET Core API, SQL Server persistence, a static frontend, and an optional ML/RAG service.

## Project Status

The repository contains an ASP.NET Core .NET 8 backend, a DSA library, a static HTML/JavaScript frontend, SQL Server scripts, and a FastAPI ML/RAG service.

## Technology Stack

- C#
- ASP.NET Core MVC
- .NET 8
- Visual Studio Community
- Git and GitHub

The backend uses SQL Server. Configure a connection string before running database-backed features.

## Project Structure

```text
Campus_Bazaar v1/
├── Controllers/
│   ├── HealthController.cs
│   └── HomeController.cs
├── Data/
├── DTOs/
├── Models/
├── Properties/
├── Services/
├── Views/
├── wwwroot/
├── Program.cs
└── Campus_Bazaar v1.csproj
```

## Prerequisites

- .NET 8 SDK
- Visual Studio 2022 or a compatible .NET development environment
- Git

## Run Locally

1. Clone the repository.
2. Open a terminal in the repository root.
3. Configure `DefaultConnection` for your SQL Server. In Development, the API generates a process-local JWT signing key if `Jwt:Key` is not set; existing sessions will expire when the API restarts. Outside Development, set `Jwt__Key` to a securely generated value of at least 32 bytes. Never commit it.
4. Restore dependencies:

   ```powershell
   dotnet restore ".\Campus_Bazaar.sln"
   ```

5. Build the solution:

   ```powershell
   dotnet build ".\Campus_Bazaar.sln"
   ```

6. Run the application:

   ```powershell
   dotnet run --project ".\Campus_Bazaar v1\Campus_Bazaar v1.csproj"
   ```

7. Open the local address printed in the terminal. The static student and admin sites are expected on ports 5500 and 5501; the API uses HTTP port 5195 and the ML service uses port 8000.
8. Start the optional AI/RAG service from `ml-service` with `py -m uvicorn app:app --host 127.0.0.1 --port 8000`. Set `GROQ_API_KEY` in the process environment to enable generated answers; without it, AI requests return an explicit service-unavailable error. The AI API requires an authenticated student session.

## Database Setup

For a new database, use this order: `01_CreateDatabase.sql`, `02_CreateTables.sql`, `03_AddConstraints.sql`, `05_SeedData.sql`, then `04_CreateIndexes.sql`. Apply the additive feature scripts after the core schema: `06_ActivityTracking.sql`, `07_Messaging.sql`, `08_Moderation.sql`, `09_Mentorship.sql`, `10_ReportingAndAdminAudit.sql`, `12_ChatMessages_24h.sql` (only if the legacy chat page uses it), `13_ResourceRatings.sql`, and `14_Announcements.sql`. Script `14_Announcements.sql` requires the core PKs from `03_AddConstraints.sql` and the department/user seed setup; it only creates the missing announcements table/index and does not replace existing data. On existing databases, apply `15_AllowPendingAccounts.sql` before enabling public registration; it allows the Pending account status while preserving the other valid statuses. Apply `16_StudentInvitations.sql` after the core Department table exists to enable class roster invitations. Apply `17_StudentCourseCatalog.sql` after the core Courses and Departments tables exist to add the upload-form course catalog to the DS department; it is safe to rerun and does not overwrite existing course records. The upload page presents a flat course-code list and fills the subject name automatically; the course's database record determines its department. `06_VerifyIntegrity.sql` and `11_PerformanceTuning.sql` are diagnostic scripts, not schema setup. The integrity script rolls back its temporary test writes and requires the four seeded program codes. Do not rerun `02_CreateTables.sql` on an existing database; it refuses to overwrite core tables. `03_AddConstraints.sql` is not repeatable, and `04_CreateIndexes.sql` drops/recreates named indexes, so review before rerunning either. The seed script contains an `ADMIN-01` row with a password hash, not a recoverable password; seed data does not prove which accounts exist in your database.


### Provision an Admin Account

Use the API's interactive provisioning command to create a new active admin account. It prompts for the ID, email, department, and password; the password is hidden while typing and stored as an ASP.NET Identity hash. It will not promote, overwrite, or reset an existing account. Confirm the displayed database target before proceeding. Run it from the repository root, and make sure the API is stopped so it cannot change the configured database while provisioning:

```powershell
dotnet run --project ".\Campus_Bazaar v1\Campus_Bazaar v1.csproj" --no-restore -- --provision-admin
```

Configure `ConnectionStrings__DefaultConnection` for the intended database first. This command makes a database change, so verify the server/database name and that you are authorized before confirming. It requires existing `dbo.Users` and `dbo.Departments` tables and an existing department code. The seeded `ADMIN-01` account may already occupy its ID/email; if so, choose another ID/email or ask the database administrator to manage the existing account. Never put a plaintext password in a SQL script, appsettings file, or source control.

To update the login ID, email, and password for one existing active admin without changing their role, status, name, or department, stop the API and run:

```powershell
dotnet run --project ".\Campus_Bazaar v1\Campus_Bazaar v1.csproj" -- --update-admin-credentials
```

The command asks for the existing Admin ID/email, new ID/email, and new password, displays the configured database target, and requires the exact confirmation `UPDATE ADMIN CREDENTIALS`. The password is hidden during entry and stored only as an ASP.NET Identity hash. This does not create an account or modify other users. For class testing, apply `16_StudentInvitations.sql`,
then use Admin > Student Directory > Import Class Roster to upload a UTF-8 CSV or XLSX workbook with `Reg No`, `Names`, and `Program Code` columns. The API validates registration/program consistency, stores each unique invitation code as an ASP.NET Identity hash, and returns each code only once in the downloaded CSV; codes expire after 30 days. Keep that download private and distribute each student's code individually. Re-importing an unused roster entry rotates its invitation code. Students register with their own registration number, one-time code, email, and chosen password; the roster supplies their verified name/program and a valid code activates the account immediately. The permanent password is also stored only as an ASP.NET Identity hash. An existing student account with the same registration number and program can redeem its roster code to synchronize its roster name, set its email/password, and become Active; Suspended accounts stay suspended, and accounts with a different program or non-student role cannot be claimed. Admin access requires an active admin account.



## Repairing the ML Vector Index

Vector index and metadata are now saved together as one atomic bundle. If an older installation reports a vector/metadata count mismatch, stop the ML service and run `py .\rebuild_vector_index.py` from the `ml-service` directory. The tool asks for explicit confirmation, validates the stored text chunks, writes a new bundle, and preserves the original legacy files. If its metadata checks fail, restore a known-good backup or rebuild from original trusted documents; do not delete the index files as a workaround.

## Deployment

A Docker Compose deployment layout for the frontend, ASP.NET Core API, ML/StudyBot service, and SQL Server is provided in `docker-compose.yml` and `DEPLOYMENT.md`. The bundled SQL Server Developer container is for development/testing only; use a properly licensed or managed SQL Server database for production.

## Health Endpoint

The backend provides a basic health-check endpoint:

```http
GET /api/health
```

Example response:

```json
{
  "status": "Healthy",
  "application": "Campus Bazaar"
}
```

The endpoint returns HTTP 200 when the application is running and the request is handled successfully.

## Development Notes

- Keep generated build output such as `bin/` and `obj/` out of version control.
- Do not commit passwords, API keys, or other secrets.
- Keep documentation aligned with implemented APIs and deployment configuration. Never commit production secrets or database credentials.

## Contributors

See the repository's Git history for individual contributions.
# Campus Bazaar — Frontend Handoff & Structure

Developed by **Member 1 (Frontend & User Experience)** for the Institute of Data Science, UET Lahore.

## Folder Overview
- `/assets`: Avatars and visual elements.
- `/css`: Base styling (`style.css`), navy/yellow theme, and transition animations.
- `/js`: Client-side logic (`main.js`) and API integration bridge (`api.js`).
- Pages: `home page.html`, `login.html`, `register.html`, `dashboard.html`, `profile.html`, `resources.html`, `resource-details.html`, `upload.html`, `chat.html`, `ai-assistant.html`.

## Integration Contract
- Connects to the ASP.NET Core backend at `http://localhost:5195/api`.
- Uses `GET /api/resources` for resource discovery and `POST /api/ai/ask` for AI requests. The backend proxies AI requests to the ML/RAG service at port 8000.
- Supports Loading, Success, Empty, and Error states.



## Subject catalogue and resource analytics

The upload form and resource browser read the subject catalogue from `GET /api/courses`. Courses are grouped by department, and resource search accepts `courseCode` as a filter. Apply `Database/Scripts/19_CourseCatalogConsistency.sql` after the existing database seed scripts to normalize the DSA course code and ensure the current DS subject list. The current catalog is the list already present in the project; add verified SE/BDA course codes only from the department's official course outline.

The resource page includes live descriptive analytics: resources per subject, subject coverage gaps, and a top-K popularity ranking. The popularity endpoint uses the DSA module's size-K min-heap (O(n log K) time, O(K) extra space). These are explainable, data-backed features rather than decorative mock metrics.

For the no-credit-card Azure student deployment path, see `deploy/azure/README.md`. Public deployment is not ready until local document storage and the ML vector index are made restart-safe using durable storage.


Before merging or deploying, follow [`VALIDATION-CHECKLIST.md`](VALIDATION-CHECKLIST.md). Static checks are not a substitute for a .NET build, SQL migration run, and end-to-end tests.
