# Campus Bazaar — Azure deployment (student / no-credit-card path)

## Subscription

Use **Azure for Students**, not the standard Azure Free Account. Microsoft currently advertises Azure for Students without a credit card, with $100 credit valid for 12 months and annual renewal while eligible. Eligibility requires age 18+, full-time enrollment at an accredited institution, and academic verification. See https://azure.microsoft.com/en-us/free/students.

The $100 credit is limited. Azure for Students is not unlimited free production hosting. Track the credit and service grants in Cost Management. Do not upgrade to Pay-As-You-Go if the no-card requirement is strict.

## Recommended service split

- Frontend: Azure Static Web Apps Free.
- ASP.NET Core API: Azure Container Apps Consumption.
- Python ML service: Azure Container Apps Consumption; configure scale-to-zero and conservative CPU/memory.
- Database: Azure SQL Database serverless, staying within the currently advertised student/free allowance.
- Uploaded files: Azure Blob Storage.
- Container images: GitHub Container Registry (GHCR) to avoid depending on a paid Azure Container Registry tier.

Azure's free amounts and regional availability can change. Confirm the exact plan, region, and estimated cost in the portal before creating each resource.

## Deployment blocker to resolve before public launch

The current `ResourcesController` writes files to the container's local filesystem. Container instances are replaceable and their writable layer is not a durable document store. **Do not use local container storage for student uploads in production.** Implement and configure an Azure Blob Storage provider (or another durable object store) and migrate existing uploaded files before enabling public uploads.

The ML service currently stores its FAISS index and upload-derived chunks locally as well. For a restart-safe deployment, persist/rebuild the index from durable source documents or move the index to durable storage. Do not assume container-local FAISS files survive a revision replacement or scale-to-zero cycle.

## Configuration required

Set secrets in the platform's secret store, not in Git:

- `ConnectionStrings__DefaultConnection`
- `Jwt__Key` (random secret, at least 32 bytes)
- `PythonAnalytics__BaseUrl` (internal ML Container App URL)
- `GROQ_API_KEY` (ML service only)
- `ML_INTERNAL_KEY` (same value on API and ML service)
- `Cors__AllowedOrigins__0` (deployed Static Web App origin)
- `Storage__Provider=AzureBlob` and Azure Blob connection/managed identity settings after Blob storage provider is implemented.

Do not put secrets in `appsettings.json`, frontend JavaScript, GitHub source, or client-side environment variables.

## Deployment order

1. Create/verify the Azure for Students subscription.
2. Create a resource group in a region that offers all selected services.
3. Create Azure SQL Database within the applicable free allowance; run database scripts in documented order, including `19_CourseCatalogConsistency.sql` after the base schema and seed data.
4. Configure durable Blob Storage and migrate the resource files before public uploads.
5. Deploy the ML container; configure `GROQ_API_KEY`, `ML_INTERNAL_KEY`, and persistent/rebuildable vector-index strategy.
6. Deploy the API container; configure database, JWT, ML URL, internal key, CORS and storage.
7. Deploy the static frontend; set `window.CAMPUS_BAZAAR_API_URL` in `frontend/js/deployment-config.js` to the API's HTTPS origin before publishing (no trailing slash).
8. Test registration, invitation redemption, upload, download, admin export, StudyBot, CORS and restart persistence.
9. Configure budget alerts and periodically review actual consumption. A budget alert is not a hard spending cap.

## Current validation status

This repository can be statically inspected in this environment, but the .NET SDK, Docker Engine and a SQL Server instance are not available here. Therefore a successful `dotnet build`, Docker image build, SQL migration run, and live Azure deployment have **not** been verified. Run the local CI workflow and the test checklist before deploying.
