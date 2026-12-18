# engagement-service

Owns notifications and reviews, and the job that expires old posts.

## Who built what

The original EventBoard app was built by a team of 5 for a university course. It was one ASP.NET Core application with one database.
Splitting it into microservices, the CI/CD pipelines, the container images, the Helm/Kustomize configuration and the GitOps setup are the own work of Saharat Thanoi.
This repo does not claim any measured result (speed, uptime, load). It only shows how the pieces fit.

## What this service does

- Unread notifications, mark read, mark all read.
- Reviews of people (create and update).
- ExpiryChecker: every 30 seconds it asks event-service to expire posts that are past their date.
- Receives notification requests from event-service. A unique `SourceKey` stops duplicates.
- Database: `engagementdb`.

## How it fits

```
browser -> web -> user-service / event-service / engagement-service
```

- Users log in at user-service and get a JWT (RS256). The web keeps the token inside an encrypted cookie. The browser never sees it.
- The three APIs check the JWT with the public key only. Only user-service has the private key.
- Services call each other with a short-lived service token (HS256, 5 minutes). It is signed with `InternalAuth:Key`.

## Run it

| Task | Command |
|---|---|
| Everything on your laptop | use `gitops/local/docker-compose.yml` (see GETTING-STARTED.md) |
| Build only this service | `dotnet build src/EventBoard.EngagementService/EventBoard.EngagementService.csproj` |
| Run tests | `dotnet test tests/EventBoard.EngagementService.Tests/EventBoard.EngagementService.Tests.csproj` |
| Port in local development | http://localhost:5103 |

## Settings (environment variables)

| Name | Meaning |
|---|---|
| ConnectionStrings__DefaultConnection | PostgreSQL connection string (only for this service's own database) |
| Database__MigrateOnStartup | true applies migrations at start; Kubernetes sets false and runs a Job with --migrate-only |
| Jwt__PublicKeyPath | path of the public key PEM file used to check user tokens |
| InternalAuth__Key | shared secret for service tokens (at least 32 characters) |
| InternalAuth__ServiceName | name put in the service token |

## Database migrations

Migrations are not written by hand. Run the manual CI job `ef:scaffold` (it runs `dotnet ef migrations add`), download the artifact, commit the `Migrations/` folder, then push. Until this is done the migration tests fail on purpose.

## Pipeline

The pipeline comes from the shared `ci-templates` repo: lint, test, SonarQube Cloud, dependency check, image build, Trivy scan, then promote to dev, uat and a merge request for prod. "Promote" only changes the image tag in the gitops repo. Argo CD does the real deploy.
