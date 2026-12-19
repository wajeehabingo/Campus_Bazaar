# Campus Bazaar validation checklist

This checklist separates static checks from runtime checks. Do not mark a feature complete just because its files exist.

## 1. Build and automated tests (run on a machine with .NET 8 SDK)

From the repository root:

```powershell
dotnet restore .\Campus_Bazaar.sln
dotnet build .\Campus_Bazaar.sln --configuration Release
dotnet test .\Campus_Bazaar.sln --configuration Release
```

The GitHub Actions workflow `.github/workflows/dotnet-ci.yml` runs the same restore/build/test sequence on pushes and pull requests.

## 2. Database migration

1. Back up `CampusBazaarDb`.
2. Confirm `dbo.Departments`, `dbo.Courses`, and `dbo.Resources` exist.
3. Run `17_StudentCourseCatalog.sql`.
4. Run `19_CourseCatalogConsistency.sql`.
5. Verify `CSC200` exists once, `CSC-200` does not exist, and resources previously attached to either DSA row still point to the surviving `CSC200` course.
6. Run `SELECT CourseCode, CourseName, DepartmentId FROM dbo.Courses ORDER BY DepartmentId, CourseCode;` and compare the list with the department's official study plan.

## 3. Course catalog and resource browsing

1. Start the API and open `resources.html`.
2. Confirm the Subject filter loads course codes grouped by department.
3. Select `CSC200`; only resources for the DSA course should remain.
4. Clear the subject filter and test department, file type, category, keyword, and sort filters together.
5. Open `upload.html`; confirm the same database-backed course list appears in the upload dropdown and selecting a course fills the subject name.
6. Stop the API and reload upload.html; the bundled dropdown should remain available as a fallback.

## 4. Resource Intelligence panel

1. Compare the Published resources metric with `SELECT COUNT(*) FROM dbo.Resources WHERE Status = 'Published';`.
2. Compare subject counts with a grouped query joining `Resources`, `Courses`, and `Departments`.
3. Confirm zero-resource subjects are based on the course catalog, not a fabricated sample count.
4. Download a resource, refresh the page, and verify the Top-K list reflects persisted download counts.
5. Explain to the instructor: frequency distribution, percentage share, coverage gaps, and size-K min-heap complexity O(n log K) time / O(K) extra space.

## 5. Existing end-to-end workflows

- Admin: import a small CSV roster and an XLSX roster; confirm invalid rows are reported.
- Invitations: redeem a newly generated code once; confirm a second redemption is rejected.
- Authentication: test correct/incorrect passwords, pending/suspended accounts, and student/admin authorization.
- Resources: upload, list, search, download, and delete with the correct permissions.
- StudyBot: ask a question absent from all uploaded notes; then ask a question answerable from an uploaded note and verify the source/mode label.
- Chat: load a conversation with more than the default page size and verify the latest messages are returned in chronological order.

## 6. Azure-specific checks before public launch

- Replace local resource-file storage with Azure Blob Storage and verify files survive a new Container Apps revision and scale-to-zero cycle.
- Make the ML vector index restart-safe; verify StudyBot still retrieves indexed notes after container replacement.
- Set `window.CAMPUS_BAZAAR_API_URL` in `frontend/js/deployment-config.js` to the deployed API origin.
- Set API CORS to the exact Static Web Apps origin.
- Put JWT, SQL, Groq, and internal service keys in platform secrets only.
- Verify the selected plans remain within Azure for Students quotas; do not enable Pay-As-You-Go if a payment card is not acceptable.
- Test registration, invitation redemption, upload, download, admin export, StudyBot, CORS, backups, and restart persistence against the deployed environment.
