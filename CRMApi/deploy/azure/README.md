# Deploy Pariksha to Azure

A starter setup for UAT and for a first production launch. It uses small, always-on services and costs a few tens of dollars a month. Prices change, so check the Azure pricing calculator before you start.

```
                 GitHub (main branch)
                    |  GitHub Actions: test, build, deploy
        +-----------+-------------------+
        v                               v
 Azure Static Web Apps            Azure Container Registry
 React app (CRMUI)                       |  image
        |                                v
        |  https, CORS             Azure App Service (Linux container)
        +----------------------->  .NET 10 API: Hangfire jobs, SignalR
                                         |  TLS                |  secrets
                                         v                     v
                      Azure Database for PostgreSQL     Azure Key Vault
                      Flexible Server (Burstable B1ms)
```

| Piece | Service | Why |
|---|---|---|
| API | App Service for Linux, Basic plan, always on | Hangfire (background jobs) runs inside the API, so it must never sleep. WebSockets are on for the live leaderboard (SignalR). |
| Database | PostgreSQL Flexible Server, Burstable B1ms | Plain PostgreSQL. The database scripts in `database/` run on it unchanged, except step 1, which has a hosted version. |
| React app | Static Web Apps, Free plan | Static files on a CDN. |
| Secrets | Key Vault | No secret lives in code or in GitHub. The API reads them through Key Vault references. |
| Images | Container Registry, Basic | Holds the API's Docker images. |

## Read this first

- **Set up Google sign-in.** The React app has a Google sign-in button, shown when it is built with `VITE_GOOGLE_CLIENT_ID`. It has not been tried with a real client id yet, so test it first. In Production the API does not offer the development login, and you must never run Development on the internet.
- **Start with one API instance.** Redis is switched off in this setup. Two or more instances need Redis first (see "Later").
- I wrote these steps from Azure's documented behaviour. I tested the database scripts on a local PostgreSQL 16 with a non-superuser admin, and checked the workflow files for syntax. I could not run the `az` commands or the workflows, so the first run may need a small fix. If a command fails, paste its error to me.

## What you need

- An Azure subscription, and a sign-in that can create resources.
- A GitHub account, and an empty **private** repository for this project.
- Your Gmail address, for `Seed__SuperAdminEmail` (the platform owner).
- pgAdmin (or `psql`) on your PC, to run the database scripts.
- **Azure Cloud Shell** for every `az` command: open https://portal.azure.com and click the `>_` icon, then choose **Bash**. Nothing to install. Cloud Shell forgets your variables when it times out, so paste step 1 again at the start of each session.

## 1. Choose your names

Paste this block, after changing `ID`. Names such as the app and the database server become web addresses, so they must be unique across Azure.

```bash
ID=abc123                  # 4 to 8 lowercase letters or digits that are yours
LOC=centralindia           # Pune. Others: southindia (Chennai), westindia (Mumbai)
RG=pariksha-rg
ACR=parikshaacr$ID         # letters and digits only
PLAN=pariksha-plan
API=pariksha-api-$ID       # https://pariksha-api-<ID>.azurewebsites.net
PG=pariksha-pg-$ID         # pariksha-pg-<ID>.postgres.database.azure.com
KV=pariksha-kv-$ID
WEB=pariksha-web-$ID
```

If a later step says a service is "not available" or "restricted" in `centralindia`, change `LOC` to another India region and start that step again. New subscriptions sometimes have limits in one region.

## 2. Resource group and container registry

```bash
az group create --name $RG --location $LOC
az acr create --resource-group $RG --name $ACR --sku Basic
```

## 3. The PostgreSQL server

```bash
# An admin password with upper case, lower case and digits (Azure insists on three kinds). SAVE IT NOW in your password manager.
PGPASS="$(openssl rand -base64 18 | tr -dc 'A-Za-z0-9')Aa1"
echo "$PGPASS"

az postgres flexible-server create --resource-group $RG --name $PG --location $LOC \
  --tier Burstable --sku-name Standard_B1ms --storage-size 32 --version 17 \
  --admin-user pariksha_admin --admin-password "$PGPASS" \
  --public-access None --yes

az postgres flexible-server db create --resource-group $RG --server-name $PG --database-name pariksha
```

`--public-access None` makes a server that nobody can reach yet. You open it to two things below: your PC (to run the scripts) and the API.

Backups are on by default (7 days, point-in-time restore). Raise it when you go live: `az postgres flexible-server update --resource-group $RG --name $PG --backup-retention 14`.

## 4. The API's App Service

The app starts with a placeholder image. The first GitHub deployment (step 11) replaces it with yours.

```bash
az appservice plan create --resource-group $RG --name $PLAN --is-linux --sku B1 --location $LOC

az webapp create --resource-group $RG --plan $PLAN --name $API \
  --container-image-name mcr.microsoft.com/dotnet/samples:aspnetapp
# older Azure CLI versions call that option --deployment-container-image-name

az webapp update --resource-group $RG --name $API --https-only true

# Always on (Hangfire), WebSockets (SignalR), TLS 1.2 and up, no FTP, and a health check page.
az webapp config set --resource-group $RG --name $API \
  --always-on true --web-sockets-enabled true --http20-enabled true --min-tls-version 1.2 --ftps-state Disabled \
  --generic-configurations '{"healthCheckPath": "/api/v1/health", "acrUseManagedIdentityCreds": true}'

# The app gets an identity of its own. It pulls images from the registry and reads secrets with it, so no password is involved.
az webapp identity assign --resource-group $RG --name $API
PRINCIPAL=$(az webapp identity show --resource-group $RG --name $API --query principalId -o tsv)
az role assignment create --assignee-object-id $PRINCIPAL --assignee-principal-type ServicePrincipal \
  --role AcrPull --scope $(az acr show --name $ACR --query id -o tsv)
```

B1 has 1 core and 1.75 GB of memory, enough for UAT and a small launch. To grow: `az appservice plan update --resource-group $RG --name $PLAN --sku P1V3`.

## 5. Let the API and your PC reach the database

```bash
# The API. App Service calls out from a set of addresses; each gets one rule.
for ip in $(az webapp show --resource-group $RG --name $API --query possibleOutboundIpAddresses -o tsv | tr ',' ' '); do
  az postgres flexible-server firewall-rule create --resource-group $RG --name $PG \
    --rule-name "api-${ip//./-}" --start-ip-address $ip --end-ip-address $ip -o none
done

# Your PC. Find its public address (search "what is my IP"), then:
MYIP=203.0.113.7    # replace with yours
az postgres flexible-server firewall-rule create --resource-group $RG --name $PG \
  --rule-name my-pc --start-ip-address $MYIP --end-ip-address $MYIP
```

Run the loop again whenever you change the App Service plan's size or tier, because its outbound addresses can change. Delete the `my-pc` rule when you no longer need it, and update it when your home address changes. Private networking (a virtual network) is the stronger setup and a good step once you have real users.

## 6. Run the database scripts

On your PC, in pgAdmin. Add three server connections to `PG.postgres.database.azure.com` (find the exact name with `echo $PG.postgres.database.azure.com`), port 5432, database `pariksha`, **SSL mode: require**:

| Run | As | File | Notes |
|---|---|---|---|
| 1 | `pariksha_admin` (the password from step 3) | `database/hosted/01_roles_and_schema_hosted.sql` | First replace the two `CHANGE_ME` with passwords of your own (letters and digits). Keep the `pariksha_app` one for step 7. |
| 2 | `pariksha_migrator` | `database/02_tables.sql` | Once, on the empty database. |
| 3 | `pariksha_migrator` | `database/03_routines.sql` | Safe to run again whenever a routine changes. |

Do not commit the files with passwords or real details in them. The API makes the one platform row by itself on its first start. The first person who can sign in as staff is `Seed__SuperAdminEmail`.

The hosted step 1 is the same as `database/01_roles_and_schema.sql` plus one thing: a hosted server gives you an admin login that is not a superuser, so the script first makes that admin a member of the two roles it creates. I ran steps 1 to 4 against a PostgreSQL 16 whose admin was not a superuser. If step 1 prints a WARNING about the `public` schema, follow what it says.

## 7. Key Vault and the secrets

```bash
az keyvault create --resource-group $RG --name $KV --location $LOC --enable-rbac-authorization true
KV_ID=$(az keyvault show --name $KV --query id -o tsv)

# You may write secrets; the API may read them.
ME=$(az ad signed-in-user show --query id -o tsv)
az role assignment create --assignee-object-id $ME --assignee-principal-type User --role "Key Vault Secrets Officer" --scope $KV_ID
az role assignment create --assignee-object-id $PRINCIPAL --assignee-principal-type ServicePrincipal --role "Key Vault Secrets User" --scope $KV_ID
```

New role assignments can take a few minutes. If the next commands say you are not authorised, wait and try again.

```bash
read -s -p "pariksha_app password (from step 6): " APPPW; echo

az keyvault secret set --vault-name $KV --name database-connection-string -o none \
  --value "Host=$PG.postgres.database.azure.com;Port=5432;Database=pariksha;Username=pariksha_app;Password=$APPPW;SSL Mode=VerifyFull"
az keyvault secret set --vault-name $KV --name jwt-signing-key -o none --value "$(openssl rand -base64 48)"
read -rs -p "Razorpay key secret: " RZPSECRET; echo
az keyvault secret set --vault-name $KV --name razorpay-key-secret -o none --value "$RZPSECRET"
read -rs -p "Razorpay webhook secret: " RZPHOOK; echo
az keyvault secret set --vault-name $KV --name razorpay-webhook-secret -o none --value "$RZPHOOK"
unset RZPSECRET RZPHOOK
az keyvault secret set --vault-name $KV --name whatsapp-webhook-secret -o none --value "$(openssl rand -hex 32)"
unset APPPW
```

- The Razorpay secrets come from Razorpay's dashboard: the key secret (API Keys) and the webhook secret (Webhooks).
- If the API later says it cannot verify the database's certificate, the quick fix is to change `SSL Mode=VerifyFull` to `SSL Mode=Require;Trust Server Certificate=true` in that secret. It still encrypts the connection but no longer checks who is on the other end.

## 8. The React app's host

```bash
az staticwebapp create --resource-group $RG --name $WEB --location eastasia --sku Free
WEB_HOST=$(az staticwebapp show --resource-group $RG --name $WEB --query defaultHostname -o tsv)
SWA_TOKEN=$(az staticwebapp secrets list --resource-group $RG --name $WEB --query properties.apiKey -o tsv)
echo "https://$WEB_HOST"
```

`eastasia` is only where Azure keeps the management record. The site itself is served from a CDN. You need `SWA_TOKEN` in step 10.

## 9. The API's settings

Everything below is a setting of the App Service. The secrets are Key Vault references: App Service reads the secret itself, and the value is never in the settings.

```bash
KVURI=https://$KV.vault.azure.net/secrets

az webapp config appsettings set --resource-group $RG --name $API -o none --settings \
  WEBSITES_PORT=8080 \
  ASPNETCORE_ENVIRONMENT=Production \
  ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
  Database__ConnectionString="@Microsoft.KeyVault(SecretUri=$KVURI/database-connection-string/)" \
  Jwt__SigningKey="@Microsoft.KeyVault(SecretUri=$KVURI/jwt-signing-key/)" \
  Payments__Razorpay__KeyId="<rzp_live_... from Razorpay's dashboard>" \
  Payments__Razorpay__KeySecret="@Microsoft.KeyVault(SecretUri=$KVURI/razorpay-key-secret/)" \
  Payments__Razorpay__WebhookSecret="@Microsoft.KeyVault(SecretUri=$KVURI/razorpay-webhook-secret/)" \
  Payments__PublicApiUrl="https://$API.azurewebsites.net" \
  WhatsApp__WebhookSecret="@Microsoft.KeyVault(SecretUri=$KVURI/whatsapp-webhook-secret/)" \
  Cors__AllowedOrigins__0="https://$WEB_HOST" \
  Seed__SuperAdminEmail="you@gmail.com" \
  Seed__DemoData=false \
  Auth__EnableDevLogin=false \
  Redis__Enabled=false \
  Hangfire__Enabled=true
```

Change `you@gmail.com` to your own Gmail first. The platform owner account is created with it the first time the API starts. It must be a different Gmail from the institute admin's.

What the less obvious ones do:

- `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` makes the API see the visitor's real address and `https`, not the address of Azure's front door. The rate limiter and the audit log need that.
- `Cors__AllowedOrigins__0` is the only address allowed to call the API from a browser. It must match the address in the browser exactly: `https`, no slash at the end. When you add a custom domain (step 12), change it.
- `Payments__PublicApiUrl` is the first part of the webhook address for Razorpay.
- Add `Google__ClientId` here once you have the OAuth client id from the Google Cloud console.

In the portal, **App Service > Settings > Environment variables** shows each Key Vault reference with a green tick when it resolves. A red cross means the role assignment from step 7 has not arrived yet, or the secret name is wrong.

## 10. Let GitHub deploy for you

Sign-in from GitHub uses OpenID Connect, so no Azure password is stored in GitHub. Replace `OWNER/REPO` with your GitHub account and repository name.

```bash
GH=OWNER/REPO
APP_ID=$(az ad app create --display-name pariksha-github-deploy --query appId -o tsv)
az ad sp create --id $APP_ID -o none
SUB=$(az account show --query id -o tsv)

az role assignment create --assignee $APP_ID --role Contributor --scope /subscriptions/$SUB/resourceGroups/$RG -o none
az role assignment create --assignee $APP_ID --role AcrPush --scope $(az acr show --name $ACR --query id -o tsv) -o none

az ad app federated-credential create --id $APP_ID --parameters "{\"name\":\"github-main\",\"issuer\":\"https://token.actions.githubusercontent.com\",\"subject\":\"repo:$GH:ref:refs/heads/main\",\"audiences\":[\"api://AzureADTokenExchange\"]}"

echo "AZURE_CLIENT_ID=$APP_ID"
echo "AZURE_TENANT_ID=$(az account show --query tenantId -o tsv)"
echo "AZURE_SUBSCRIPTION_ID=$SUB"
echo "ACR_NAME=$ACR"
echo "API_APP_NAME=$API"
echo "VITE_API_BASE_URL=https://$API.azurewebsites.net/api/v1"
echo "SWA token: $SWA_TOKEN"
```

If `az ad app create` says you lack permission, your Azure sign-in cannot register applications. Tell me and I will give you the publish-profile alternative.

In GitHub, open your repository > **Settings > Secrets and variables > Actions** and add:

| Where | Name | Value |
|---|---|---|
| Secrets | `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | from the echo lines above |
| Secrets | `AZURE_STATIC_WEB_APPS_API_TOKEN` | the SWA token |
| Variables | `ACR_NAME`, `API_APP_NAME` | from the echo lines |
| Variables | `VITE_API_BASE_URL` | from the echo line |
| Variables | `VITE_GOOGLE_CLIENT_ID` | your Google client id, the same as `Google__ClientId` in the API |

## 11. Put the code on GitHub and deploy

The folder `C:\workspace\ExamsApp` is not a git repository yet. In PowerShell:

```powershell
cd C:\workspace\ExamsApp
git init -b main
git add .
git status        # read the list: no .env, no passwords, no node_modules, no bin or obj folders
git commit -m "Pariksha: first commit"
git remote add origin https://github.com/OWNER/REPO.git
git push -u origin main
```

The push starts both workflows (**Actions** tab): `Deploy API` (tests, builds the image, deploys, then checks `/api/v1/health/ready`) and `Deploy UI`. The first API run takes several minutes. When both are green:

- `https://<API>.azurewebsites.net/api/v1/health/ready` answers `{"status":"ready", ...}`.
- `https://<WEB_HOST>` shows the landing page.

From then on, every push to `main` that changes `CRMApi` or `CRMUI` deploys that part. To go back to an earlier version, run `Deploy API` on the older commit, or set the App Service image to an older tag in the registry.

## 12. Your own domain

Do this in the portal. Azure shows the DNS records to add at your domain provider and then issues the certificate for you, free.

1. **Static Web Apps > your app > Custom domains** (for example `app.yourdomain.in`).
2. **App Service > your API > Custom domains** (for example `api.yourdomain.in`), then add an **App Service Managed Certificate**.
3. Then change three things: the `Cors__AllowedOrigins__0` and `Payments__PublicApiUrl` app settings, and the `VITE_API_BASE_URL` GitHub variable. Run `Deploy UI` again.

## Before real users

- [ ] The Google sign-in button, in the React app. Without it nobody can sign in.
- [ ] A Google OAuth client for your real domain, and `Google__ClientId` set.
- [ ] Razorpay: the live key id, key secret and webhook secret are set (`Payments__Razorpay__...`). `GET /api/v1/crm/payment-settings`, signed in as an Admin, shows the webhook address.
- [ ] `Seed__DemoData` and `Auth__EnableDevLogin` are `false` (step 9 does it). Never set `ASPNETCORE_ENVIRONMENT` to Development here.
- [ ] Backups: retention raised (step 3), and one restore tried: `az postgres flexible-server restore` into a new server, then delete the new server.
- [ ] A budget alert: portal > Cost Management > Budgets.
- [ ] Remove the `my-pc` database firewall rule.
- [ ] QuestPDF licence check for your kind of use (it makes the PDF receipts).

## Running it

```bash
az webapp log config --resource-group $RG --name $API --docker-container-logging filesystem
az webapp log tail   --resource-group $RG --name $API          # live log, Ctrl+C to stop
az webapp restart    --resource-group $RG --name $API
az postgres flexible-server stop  --resource-group $RG --name $PG   # UAT only: stops the database billing for compute
az postgres flexible-server start --resource-group $RG --name $PG   # Azure starts it again by itself after 7 days
```

**Applying a changed routine** (a `routines/*.sql` file): run `build.ps1`, then run the new `03_routines.sql` as `pariksha_migrator`. The API notices on its next call. A changed table needs a new numbered file in `database/tables/`, run once (see `database/README.md`).

**Before a scheduled test with many students:** scale up the plan a few minutes before (`--sku P1V3`) and back down after. Scaling out to several instances needs Redis (below).

## Later

- **More than one API instance.** Create Azure Managed Redis, then set `Redis__Enabled=true` and `Redis__ConnectionString` (a Key Vault secret) and scale out. Redis carries the live-leaderboard messages and the shared cache between instances. I have not set Redis up on Azure yet.
- **Private database access** through a virtual network, so the database has no public address.
- **Application Insights** for traces and alerts.
- **Staging slot** on a Standard plan, to deploy without a pause.

## If something goes wrong

| What you see | Likely cause |
|---|---|
| Actions: `AADSTS70021` or "no matching federated identity" | The `GH` value in step 10 differs from the repository, or the branch is not `main`. Create the credential again. |
| `health/ready` stays 503 or the site shows "Application Error" | `az webapp log tail`. The API prints the reason on start-up: a wrong password (`28P01`), a missing database (`3D000`), or database scripts not run. |
| Log says it could not verify the certificate | See the note in step 7. |
| Browser console: CORS error | `Cors__AllowedOrigins__0` is not exactly the address in the browser bar. Settings change restarts the app. |
| Key Vault reference shows a red cross | Wait a few minutes after step 7, check the secret name, and that the app's identity has **Key Vault Secrets User**. |
| `az postgres ... create` says the location is not available | Try another `LOC` (step 1). |

## Search engines: settings of the UI web app

The UI container is a Node server (no longer nginx) that renders the public pages for search engines. Set these app settings on the UI web app:

| Setting | Value |
|---|---|
| `SITE_URL` | The public address, for example `https://www.your-domain.in`. Without it there are no canonical links and no sitemap. |
| `API_BASE_URL` | The API address, ending in `/api/v1`. Left out, the address the app was built with is used. |
| `GOOGLE_SITE_VERIFICATION` | The code from Search Console's "HTML tag" check. Not needed if you verify the domain by DNS. |
| `WEBSITES_PORT` | `8080` |

The server asks the API for the public series at most once a minute, all from one address. After the first deployment open `/robots.txt`, `/sitemap.xml` and a wrong address (it must answer 404).
