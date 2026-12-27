# Campus Bazaar deployment (Docker Compose)

This deployment layout runs the static student/admin portals, the ASP.NET Core API, the FastAPI StudyBot/ML service, and a SQL Server database. Nginx serves the frontend and reverse-proxies `/api/*` to the API. The ML service is private to the Docker network and is not exposed publicly.

## Important production note

The included SQL Server container uses **Developer edition**, which is for development/testing and is not licensed for production use. For a real public deployment, replace it with a properly licensed SQL Server instance or a managed SQL Server/Azure SQL database. Keep the same `ConnectionStrings__DefaultConnection` environment variable format. Do not expose SQL Server's port to the public internet.

## 1. Prepare the host

Install Docker Engine and the Docker Compose plugin. Clone the repository on the host. Ensure ports 80 (and 443 if you add TLS termination) are available.

Create the deployment environment file:

```bash
cp .env.example .env
```

Generate independent secrets and put them in `.env`:

```bash
openssl rand -base64 48
openssl rand -hex 32
```

Use one output for `JWT_KEY` and the other for `ML_INTERNAL_KEY`. Set a strong unique `SA_PASSWORD` and your real `GROQ_API_KEY`. Never commit `.env`.

Set `PUBLIC_ORIGIN` to the exact public origin when deploying, for example `https://campusbazaar.example.com`. Set `ENABLE_HTTPS_REDIRECTION=true` only after a TLS-terminating reverse proxy/load balancer is configured to forward `X-Forwarded-Proto: https`; leave it false for an HTTP-only local smoke test.

## 2. Build and start

```bash
docker compose build
docker compose up -d
```

The first ML startup may take several minutes because the sentence-transformer embedding model is downloaded. The ML data folder is mounted persistently at `ml-service/data`; uploaded course notes and the FAISS index therefore survive container recreation.

## 3. Initialize SQL Server

The database container starts empty. Connect to it from SSMS using:

- Server: `localhost,1433`
- Authentication: SQL Server Authentication
- Login: `sa`
- Password: the `SA_PASSWORD` value in `.env`

Run the repository scripts in this order against that server:

1. `Database/Scripts/01_CreateDatabase.sql`
2. `Database/Scripts/02_CreateTables.sql`
3. `Database/Scripts/03_AddConstraints.sql`
4. `Database/Scripts/05_SeedData.sql`
5. `Database/Scripts/04_CreateIndexes.sql`
6. Feature scripts `06_ActivityTracking.sql`, `07_Messaging.sql`, `08_Moderation.sql`, `09_Mentorship.sql`, `10_ReportingAndAdminAudit.sql`
7. `12_ChatMessages_24h.sql` only if the legacy chat schema requires it
8. `13_ResourceRatings.sql`, `14_Announcements.sql`, `15_AllowPendingAccounts.sql`, `16_StudentInvitations.sql`, `17_StudentCourseCatalog.sql`, and `19_CourseCatalogConsistency.sql`

Run diagnostic scripts `06_VerifyIntegrity.sql` and `11_PerformanceTuning.sql` separately; they are not setup scripts. Do not rerun non-idempotent core schema scripts on an existing database. Back up the database before schema changes.

If the API starts before SQL initialization, it may return database-unavailable errors until the scripts have been applied. Restart the API after initialization:

```bash
docker compose restart api
```

## 4. Provision the first administrator

After database initialization, run the repository's interactive provisioning command inside the API container:

```bash
docker compose exec api dotnet "Campus_Bazaar v1.dll" --provision-admin
```

If that command cannot find the application entry point in your deployment build, provision the administrator from a trusted development workstation using the same production connection string through a secure environment variable. Never put an admin password in a SQL file or source control.

## 5. Access and verify

- Student portal: `http://YOUR_HOST/`
- Admin portal: `http://YOUR_HOST/admin-login.html`
- API health: `http://YOUR_HOST/api/health`
- StudyBot health: `http://YOUR_HOST/api/ai/health`

The browser talks only to the same-origin `/api` path. The API talks to `http://ml-service:8000` over the private Docker network. Do not expose port 8000 publicly.

## 6. StudyBot configuration

StudyBot requires `GROQ_API_KEY` in `.env`. The service uses uploaded documents as supporting context when relevant and otherwise answers academic questions from the configured LLM. If the vector index is unavailable, general academic answers remain available; note-based retrieval will be temporarily unavailable. Current UET policies, schedules, staff contacts, or other live institutional facts must still be checked against official notices.

## 7. Backups and operational requirements

Back up the SQL Server volume and `ml-service/data` regularly. Also back up `runtime/storage`, which contains uploaded marketplace resources. Configure HTTPS at a trusted reverse proxy/load balancer before public launch, then set `ENABLE_HTTPS_REDIRECTION=true`. Restrict inbound access to ports 80/443; SQL Server should remain private. Rotate `JWT_KEY`, `ML_INTERNAL_KEY`, database credentials, and provider keys if they are exposed.

## 8. Known deployment boundaries

- The included compose stack is a self-hosted baseline, not a one-click managed-cloud deployment.
- The SQL Server Developer container is for non-production use only.
- Add HTTPS certificates and domain DNS at the host/reverse-proxy layer before public release.
- Configure monitoring, log retention, backups, and a production database before accepting real student data.


## Azure student deployment path

For a no-credit-card student subscription, use Azure for Students and follow [`deploy/azure/README.md`](deploy/azure/README.md). Do not use the standard Azure Free Account signup if you cannot provide a payment card. The Azure student credit and free service quotas are limited.

**Do not publicly enable uploads on Azure yet:** the current API and ML vector index rely on local container files. Move uploaded resources to durable object storage and make the vector index restart-safe before treating a Container Apps deployment as reliable.
