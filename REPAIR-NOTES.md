# Campus Bazaar repair bundle notes

## Changes included

### Backend and invitation workflow
- `Campus_Bazaar v1/Controllers/StudentInvitationsController.cs`: accepts UTF-8 CSV and XLSX rosters, validates headers and registration/program consistency, limits imports to 500 rows and 5 MB, hashes single-use codes, and returns codes once for download.
- `Campus_Bazaar v1/Campus_Bazaar v1.csproj`: adds ClosedXML for XLSX workbook parsing.
- `Database/Scripts/16_StudentInvitations.sql`: idempotent setup, verifies core tables, ensures DepartmentId is uniquely referenceable before creating the FK, checks existing invitation table columns, and avoids deleting old data.
- `Database/Scripts/18_StudentInvitations_Diagnostics.sql`: read-only database/schema diagnostics.
- `Campus_Bazaar v1/Controllers/AuthController.cs`: returns actionable errors for missing/incompatible invitation schema and department relationship failures.
- `frontend/admin-students.html`: accepts `.csv` and `.xlsx` roster uploads.

### Other backend and integration repairs
- `Campus_Bazaar v1/Controllers/ChatController.cs`: fetches the newest N chat messages and returns them in chronological order.
- `frontend/upload.html`: calls authenticated ASP.NET endpoints for duplicate checking and document indexing rather than calling the private ML service directly.
- `frontend/dashboard.html`: checks ML/StudyBot health through the backend health proxy.
- `Campus_Bazaar v1/Controllers/AiAssistantController.cs`: reports when StudyBot is answering from general LLM knowledge and allows a longer request window.
- `Campus_Bazaar v1/appsettings*.json`: removes the committed development JWT signing key; Development now uses the existing process-local random-key fallback.

### StudyBot
- `ml-service/app.py` and `ml-service/src/rag_engine.py`: broaden the academic tutor instructions, preserve general-knowledge fallback when notes are missing or the vector index is unavailable, and avoid incorrectly labelling general answers as document-only answers.
- `GROQ_API_KEY` and `GROQ_MODEL` are configurable through environment variables.

### Deployment
- Adds Dockerfiles, `docker-compose.yml`, Nginx reverse proxy configuration, `.env.example`, `.dockerignore`, and `DEPLOYMENT.md`.
- The ML service is private to the Docker network; browser requests go through the ASP.NET API.
- SQL Server Developer edition in the compose file is for development/testing only, not production licensing.

## Validation performed
- Python syntax compilation passed for the changed ML modules.
- JavaScript syntax checks passed for changed JS config and inline scripts in the modified HTML pages.
- JSON, project XML, and Docker Compose YAML parsing passed.
- A .NET build, SQL Server execution, Docker image build, and live end-to-end tests were not run because the environment did not have the .NET SDK, SQL Server/sqlcmd, or Docker available.

## Before merging
1. Back up the database.
2. Confirm the API connection string points to the same database where SQL scripts are executed.
3. Run `Database/Scripts/18_StudentInvitations_Diagnostics.sql` and inspect the output.
4. Run `Database/Scripts/16_StudentInvitations.sql` after the core schema scripts. If it reports an incompatible legacy table, do not drop it; inspect and migrate it after backup.
5. Restore and build the solution with the .NET 8 SDK; resolve any environment-specific package restore issues.
6. Test roster import with a small CSV and XLSX file, then register a test student with the generated code and verify that a second redemption is rejected.
7. Rotate the previously committed JWT signing key. Removing it from current configuration does not erase it from Git history; invalidate the old key and consider purging the exposed value from repository history.
8. Choose a licensed production SQL Server/managed SQL service and configure HTTPS, backups, monitoring, and real secrets before public deployment.


## December 18 — course catalog, resource analytics and Azure readiness

- Added `GET /api/courses`, returning the database-backed course code, subject name and department.
- Added server-side `courseCode` filtering to the resource list/search APIs.
- Made the upload form's subject dropdown load the database catalog and group entries by department; bundled options remain as an offline fallback.
- Added a subject filter to the resource repository.
- Added live resource coverage metrics (published resource count, subjects covered, zero-resource subjects), a frequency-distribution chart, and a Top-K popularity panel backed by the existing DSA min-heap endpoint. The UI explains the method and complexity.
- Canonicalized the DSA code to `CSC200` in the seed script and added `19_CourseCatalogConsistency.sql` to migrate existing `CSC-200` references safely.
- Added Azure for Students deployment guidance, a configurable frontend API origin for separate Static Web Apps/API hosts, and a GitHub Actions .NET CI workflow.

## Validation for this update

- JavaScript syntax checks passed for inline scripts in `resources.html` and `upload.html` using Node.js.
- Python syntax checks passed for the ML service modules.
- JSON, YAML and the new CSS stylesheet were parsed successfully.
- **Not verified:** .NET compilation/tests, SQL Server migration execution, Docker image builds, live API/browser flows, Azure resource creation, Blob Storage integration, and production persistence. The local filesystem upload path and local FAISS index still need durable Azure storage before public upload is safe.

## Course catalog scope

The upload dropdown already contained 15 Data Science subjects. The API now reads all course rows present in `dbo.Courses`. The repository does not contain an authoritative full SE/BDA semester-wise subject list, so do not invent or treat sample seed rows as the official curriculum. Add verified course codes from the department's official study plan.
