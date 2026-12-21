# Development Workflows

Target: Engineers working on portal-sync (function app). Covers branch strategy, CI/CD triggers, and typical development flows.

## Branch Strategy & Triggers

### Feature Development feature/*, bugfix/*, hotfix/*
- **build-and-test.yml** checks changed paths on push. Changes under `src/` build and test the .NET 11 app; changes under `terraform/` trigger a Dev plan. Neither deploys.

### Pull Requests

**PR Verify** (`pr-verify.yml`) runs on source events only. **PR Controls** (`pr-controls.yml`) handles label additions and calls the same jobs only for eligible requests. Copilot branches follow the same rules as other branches.

| Event | Build and reporting | Terraform and deployment |
| --- | --- | --- |
| Non-draft `opened`, `synchronize`, `reopened`, `ready_for_review` | Required `build-and-test` and test summary | After a successful build, plan Dev by default. With `deploy-dev`, apply and deploy Dev instead (not for Dependabot). Also plan Prd if `run-prd-plan` is present. |
| Add `run-prd-plan` | Verify current source validation only; no build or test summary | Plan Prd only, even if `deploy-dev` is present. Never apply. |
| Add `deploy-dev` to a non-Dependabot PR | Fresh Dev deployment build and tests, no PR test summary | Apply Dev and deploy the Function App using this run's artifact. No Prd plan, even if `run-prd-plan` is present. |
| Draft, other label additions, adding `deploy-dev` to a Dependabot PR, or any label removal | No work | None |

The plan-only verifier has only `actions: read`, no checkout and no cloud access. It waits up to 15 minutes for the latest source attempt's `build-and-test` to succeed for this PR head and exact tested merge. A skipped, failed, pending or stale check is not evidence. It never falls back to an earlier success. If the merge changed, revalidate the PR before requesting another plan.

Partial re-runs keep earlier job outputs, so a label-requested Prd plan runs only with verification from the same PR Controls attempt. To retry, re-run **all** PR Controls jobs; re-running only failed or individual plan jobs fails before Terraform. Every Prd plan, including source-event plans, first rechecks that the PR is open and non-draft and still has `run-prd-plan`. It also confirms that the head and tested merge match. If the PR cannot be read or anything has changed, the plan fails without cloud access. Removing the label starts no work but invalidates queued plans.

Label events and feature pushes do not replace the required source check or cancel a pending or running source build. Only superseded source builds are auto-cancelled. PR Terraform and deployment jobs queue in the shared Dev and Prd concurrency groups.

### Main Branch on merge
- **deploy-prd.yml** runs on pushes to `main` changing `src/**` or `terraform/**`. It selects build, Terraform, Function App and APIM stages according to changes and environment state. CI and documentation changes alone do not deploy.

### Scheduled & On-Demand
- **codequality.yml**: SonarCloud and DevOps Secure Scanning on Mondays at 02:30 UTC, pushes to `main` and non-draft source PR events targeting `main`.
- **deploy-dev.yml**: Manual Dev build, apply and deployment.
- **deploy-prd.yml**: Wednesday 07:00 UTC maintenance skips Dev. Manual dispatch supports standard promotion or production app-only `maps-bootstrap` from `main`.
- **destroy-development.yml**: Daily Dev teardown at 23:20 UTC or manual dispatch.
- **destroy-environment.yml**: Manual dispatch targeting Dev or Prd.

## Standard Developer Flow

### Local Development
```bash
# Standard validation sequence
cd src/XtremeIdiots.Portal.Sync.App
dotnet clean
dotnet build
dotnet test --filter "FullyQualifiedName!~IntegrationTests"
```

### Feature Branch → PR → Merge Flow

```mermaid
graph TD
    A[Create feature branch] --> B[Make commits]
    B --> C{Push to feature/bugfix/hotfix}
    C --> D[Path-based checks]
    D --> E[Open PR to main]
    E --> F[pr-verify triggers]
    F --> G[Build & Test]
    G --> H[Default Dev plan]
    H --> I{Add run-prd-plan?}
    I -->|Yes| V[Verify exact merge validation]
    V -->|Success| J[Prd plan only]
    I -->|No| K[Review & Approve]
    J --> K
    K --> L[Merge PR]
    L --> M{Source or Terraform changed?}
    M -->|Yes| N[Selected Dev and Prd stages]
    M -->|No| O[No deployment]

    style D fill:#e1f5ff
    style F fill:#e1f5ff
    style M fill:#ffe1e1
```

## Copilot Agent Flow

- **copilot-setup-steps.yml** configures .NET 11 without checking out the repository. Use the [PR event matrix](#pull-requests) for validation and plans.

## Composite Actions (frasermolyneux/actions)

- **dotnet-func-ci**: Build and test function app
- **verify-pr-validation**: Check existing source validation before a label-only Prd plan
- **terraform-plan** / **terraform-plan-and-apply**: Init, plan, and optionally apply
- **deploy-function-app**: Deploy Azure Function App

## Environment Secrets

OIDC authentication uses GitHub environment variables (not secrets):
- `AZURE_CLIENT_ID`: Service principal app ID
- `AZURE_TENANT_ID`: Azure AD tenant
- `AZURE_SUBSCRIPTION_ID`: Target subscription

Defined in **Development** and **Production** environments within GitHub repository settings.
