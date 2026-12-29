# Pariksha

A test-series portal with a built-in CRM for coaching institutes in India. One institute is one tenant.

| Folder | What it is | Run it |
| --- | --- | --- |
| `CRMUI` | React 18 + TypeScript + Vite frontend. Uses mock data until the API is connected | `cd CRMUI`, `npm install`, `npm run dev` (http://localhost:5173) |
| `CRMApi` | ASP.NET Core backend on .NET 10 (Dapper, PostgreSQL, Redis, Hangfire, SignalR) | `cd CRMApi`, `dotnet run` (https://localhost:7001/api/v1/health) |

Each folder has its own README with the details.
To point the frontend at the API, set `VITE_USE_MOCK_API=false` in `CRMUI/.env.local`.

## Deploying

Two Azure guides, for two different setups:

- [`CRMApi/deploy/azure-vm/README.md`](CRMApi/deploy/azure-vm/README.md): the React app and the API as two containers on App Service, and PostgreSQL on a virtual machine of your own with a 1 TiB data disk and pgBackRest backups. This is the guide to follow for the 4 core / 16 GB, 500 GB database plan.
- [`CRMApi/deploy/azure/README.md`](CRMApi/deploy/azure/README.md): a smaller starter on Azure's managed PostgreSQL, with the React app on Static Web Apps (hosted-PostgreSQL scripts in `CRMApi/database/hosted`).

The build-and-deploy workflows (`api-deploy.yml` and `ui-deploy.yml`) go in `.github/workflows`. Each guide has its own `ui-deploy.yml`: use the one that came with the guide you follow (the virtual-machine guide builds the React app into a container, the starter guide deploys it to Static Web Apps). The container setup for the React app is `CRMUI/Dockerfile` and `CRMUI/nginx.conf`.
