# Deploy Pariksha on Azure: two containers and your own PostgreSQL server

This guide builds the setup you chose, from an empty Azure account:

- The React app (CRMUI) runs as a container.
- The API (CRMApi) runs as a container.
- PostgreSQL runs on a virtual machine of your own, with a 1 TiB data disk, on a private network that the internet cannot reach.

Follow the parts in order. Every command is meant to be pasted as it is. Anything you must change is written in capital letters or says "your".

```
                       GitHub (main branch)
                          |  GitHub Actions: test, build image, deploy
                          v
                 Azure Container Registry (holds the two images)
                          |  image pulled with the web app's own identity
            +-------------+--------------+
            v                            v
   Web app "UI" (nginx)         Web app "API" (.NET 10, Hangfire, SignalR)
   React files                  |  secrets from Key Vault
   one App Service plan         |  virtual network link (subnet snet-app, 10.20.1.0/26)
   (both apps share it)         v
                         +--------------------------- virtual network 10.20.0.0/16 ------+
                         |  Virtual machine "pariksha-db" (subnet snet-db, 10.20.2.4)     |
                         |  PostgreSQL 16, data on a 1 TiB Premium SSD, port 5432        |
                         |  backups: pgBackRest -> Blob storage                          |
                         +----------------------------------------------------------------+
   You reach the VM only by SSH, from your own PC's address.
```

| Piece | Azure service | Size |
|---|---|---|
| React app | App Service web app, Linux container (nginx) | shares the plan |
| API | App Service web app, Linux container | shares the plan |
| The plan | App Service plan | P1v3 (2 cores, 8 GB). B2 is the cheaper starter. |
| Database | Virtual machine, Ubuntu 24.04 | Standard_D4as_v5 (4 cores, 16 GB) |
| Database disk | Premium SSD | P30, 1 TiB (500 GB of data, with room to grow) |
| Backups | Blob storage | grows with the data |
| Images | Container Registry | Basic |
| Secrets | Key Vault | |

## What it costs

Prices below are Azure's published pay-as-you-go prices for Central India in US dollars, per month of 730 hours, checked in December 2026. They change, so check them again in the [Azure pricing calculator](https://azure.microsoft.com/pricing/calculator/) before you commit. Rupees are at about ₹95 per dollar. GST (18%) is added to the invoice in India. If you add your GSTIN to the billing profile you can claim it back as input tax credit.

| Line | USD per month |
|---|---|
| App Service plan P1v3 | 119.72 |
| Database VM, D4as_v5 | 81.03 |
| Data disk, P30 (1 TiB) | 135.17 |
| VM system disk, P4 (32 GiB) | 5.28 |
| Container Registry, Basic | 5.07 |
| Public IP address for the VM | 3.65 |
| Backup storage (allowance for about 700 GB) | 15.00 |
| **Total with P1v3 (recommended)** | **364.92, about ₹34,700, about ₹40,900 with GST** |
| Total with a B2 plan instead (starter) | 271.48, about ₹25,800, about ₹30,400 with GST |
| B2 plan and a 512 GiB P20 data disk (tight) | 209.53, about ₹19,900, about ₹23,500 with GST |

Not in the table: traffic out of Azure (the first 100 GB a month is free, then $0.12 per GB), logs, and the few cents a month for Key Vault. The database side is about 60% of the bill. A 500 GB database nearly fills a 512 GiB disk, which is why the table recommends 1 TiB.

## 1. Read this first

1. **Nobody can sign in on a live deployment yet.** The React app's Google sign-in button is not built: the app sends a placeholder to `/auth/google`. In Production the API does not offer the development login (it exists only when `ASPNETCORE_ENVIRONMENT=Development`, which you must never run on the internet). You can finish this guide and see the API, the database and the pages working, but real sign-in needs the Google button first. Google may also refuse an `azurewebsites.net` address, so plan to use a domain of your own (part 15).
2. **One React build serves one institute.** `VITE_TENANT_SLUG` is written into the build. Picking the institute from the web address is not built yet.
3. **A classroom behind one internet address will hit the sign-in limit.** The API allows 20 sign-ins, refreshes and sign-outs per minute from one address, so 100 students in one room take about five minutes to sign in. Worse, when the app asks for a new token and the API answers "too many requests", the app treats that like a rejected login and signs the student out, which could happen in the middle of an exam. I found this in the code and have not fixed it yet. Fix it before a real test with a full class.
4. **Start with one API instance.** Redis is off in this setup. Two or more API instances need Redis first (see "Later").
5. **You look after the database.** A VM does not patch itself, back itself up or grow its own disk. Parts 10 and 17 cover that. Managed PostgreSQL does these for you, at a higher price per month.
6. **What I tested and what I did not.** I ran the PostgreSQL steps (a data folder of its own, the tuning file, the access rule, and the four SQL scripts, which gave 214 functions and 9 procedures) on a local PostgreSQL 16. I checked the workflow files for syntax. I could not run the `az` commands, the formatting of the data disk, pgBackRest, the virtual network link, the Dockerfile or the nginx file, so the first run may need a small fix. If a command fails, paste its error to me.
7. **Capacity.** My estimate is about 1,000 students taking a test at the same time without trouble, and 2,000 to 3,000 as a stretch, limited by the API machine and not by the database. That is an estimate from reading the code, not a measurement. Run a load test before a big exam.

## 2. Create your Azure account

1. Go to https://azure.microsoft.com/free and choose **Start free**.
2. Sign in with a Microsoft account (or GitHub). Use an email address that your business will keep for years, because the whole deployment hangs from it.
3. Azure asks for a phone number and a credit or debit card (not a prepaid card) to check you are a person. It holds a small amount for a moment and gives it back.
4. Accept the agreement. You land in the portal at https://portal.azure.com.
5. Turn on 2-step verification for that Microsoft account at https://account.microsoft.com/security. Whoever gets into this account can delete your database.
6. The free account gives a $200 credit for 30 days. This setup costs more than that in a month, so treat the trial as the time to build and test, and upgrade to pay-as-you-go when you are ready (portal > Subscriptions > your subscription > Upgrade).
7. **GST.** In the portal, open **Cost Management + Billing**, find your billing profile and add your GSTIN to its tax details. Do it before the first invoice.
8. **Budget alert.** Cost Management + Billing > Cost Management > Budgets > Add. Set a monthly amount (for example $400) and alert emails at 50%, 80% and 100%.

A trial or new subscription can have a small limit on virtual-machine cores in a region. The VM in this guide needs 4 cores of the D-family. You check the limit in part 3 and ask for more if needed.

## 3. Open Cloud Shell and choose your names

Every `az` command in this guide runs in **Azure Cloud Shell**, so nothing needs installing:

1. In the portal, click the `>_` icon in the top bar.
2. Choose **Bash**.
3. If it asks about storage, choose **No storage account required**, pick your subscription and click Apply.

Cloud Shell forgets your variables when it times out. Keep the block below in a text file on your PC and paste it again at the start of each session. Change `ID` to 4 to 8 lowercase letters or digits of your own. Several of these names become web addresses, so they must be unique across Azure.

```bash
ID=abc123                   # yours: 4 to 8 lowercase letters or digits
LOC=centralindia            # Pune. Others: southindia (Chennai), westindia (Mumbai)
RG=pariksha-rg
VNET=pariksha-vnet
NSG=pariksha-db-nsg
VM=pariksha-db
DB_IP=10.20.2.4             # the VM's private address, fixed below
ACR=parikshaacr$ID          # letters and digits only
SA=parikshabkp$ID           # the backup storage account
KV=pariksha-kv-$ID
PLAN=pariksha-plan
PLAN_SKU=P1V3               # P1V3 recommended. B2 for the cheaper starter.
API=pariksha-api-$ID        # https://pariksha-api-<ID>.azurewebsites.net
UI=pariksha-ui-$ID          # https://pariksha-ui-<ID>.azurewebsites.net
```

Check that you are in the right subscription, and that the VM size is allowed and you have enough cores:

```bash
az account show --query "{name:name, id:id}" -o table

# The size must say "None" under Restrictions.
az vm list-skus --location $LOC --size Standard_D4as_v5 --resource-type virtualMachines -o table

# You need at least 4 free cores in the DASv5 line and in Total Regional vCPUs.
az vm list-usage --location $LOC -o table | grep -iE "Total Regional vCPUs|DASv5"
```

If the size is restricted or the cores are too few, open the portal's **Help + support > Create a support request > Service and subscription limits (quotas)** and ask for 8 cores of "Standard DASv5 Family" in your region, or upgrade the subscription (part 2) and try again. If the region itself does not offer the size, change `LOC` to another India region.

## 4. The network and its firewall

The database VM lives on a private network. Only two things may talk to it: your PC over SSH, and the API over port 5432.

First find the public address of **your PC**: open a browser on it and search "what is my IP". Do not use Cloud Shell for this, because Cloud Shell has a different address. Home and office connections change their address now and then. When yours changes you will update the SSH rule (part 17).

```bash
MYIP=203.0.113.7            # replace with your PC's public address

az group create --name $RG --location $LOC -o none

# One network. snet-app is for the API (handed over to App Service). snet-db is for the database VM.
az network vnet create --resource-group $RG --name $VNET --location $LOC \
  --address-prefixes 10.20.0.0/16 --subnet-name snet-app --subnet-prefixes 10.20.1.0/26 -o none
az network vnet subnet update --resource-group $RG --vnet-name $VNET --name snet-app \
  --delegations Microsoft.Web/serverFarms -o none
az network vnet subnet create --resource-group $RG --vnet-name $VNET --name snet-db \
  --address-prefixes 10.20.2.0/27 -o none

# The firewall of the database subnet.
az network nsg create --resource-group $RG --name $NSG --location $LOC -o none
az network nsg rule create --resource-group $RG --nsg-name $NSG --name allow-ssh-from-my-pc \
  --priority 100 --direction Inbound --access Allow --protocol Tcp \
  --source-address-prefixes $MYIP --destination-port-ranges 22 -o none
az network nsg rule create --resource-group $RG --nsg-name $NSG --name allow-postgres-from-api \
  --priority 110 --direction Inbound --access Allow --protocol Tcp \
  --source-address-prefixes 10.20.1.0/26 --destination-port-ranges 5432 -o none
# Azure lets everything inside a network talk to everything else by default. This rule closes that: only the two rules above get in.
az network nsg rule create --resource-group $RG --nsg-name $NSG --name deny-the-rest-of-the-network \
  --priority 4000 --direction Inbound --access Deny --protocol '*' \
  --source-address-prefixes VirtualNetwork --destination-port-ranges '*' -o none
az network vnet subnet update --resource-group $RG --vnet-name $VNET --name snet-db \
  --network-security-group $NSG -o none
```

The delegation tells Azure that App Service may put the API's outgoing connections on `snet-app`.

## 5. The container registry

```bash
az acr create --resource-group $RG --name $ACR --sku Basic -o none
```

The registry's admin login stays off. The web apps pull images with their own identity (part 11) and GitHub pushes with a sign-in that holds no password (part 13).

## 6. The database VM

### 6.1 An SSH key, on your PC

Open **PowerShell** on your PC (not Cloud Shell):

```powershell
mkdir $HOME\.ssh -Force
ssh-keygen -t ed25519 -f $HOME\.ssh\pariksha_vm -C "pariksha-db"
Get-Content $HOME\.ssh\pariksha_vm.pub
```

Give the key a passphrase when it asks. The last command prints one line that starts with `ssh-ed25519`. The file `pariksha_vm` (without `.pub`) is your private key: keep it on your PC and never paste it anywhere. If Windows says `ssh-keygen` is not found, turn on **OpenSSH Client** in Settings > Apps > Optional features.

### 6.2 Create the VM

Back in Cloud Shell. Paste the line from the PC between the quotes:

```bash
SSHKEY='ssh-ed25519 AAAA...your-public-key... pariksha-db'

az vm create --resource-group $RG --name $VM --location $LOC \
  --image Canonical:ubuntu-24_04-lts:server:latest \
  --size Standard_D4as_v5 \
  --admin-username azureuser --authentication-type ssh --ssh-key-values "$SSHKEY" \
  --vnet-name $VNET --subnet snet-db --private-ip-address $DB_IP \
  --public-ip-address ${VM}-ip --public-ip-sku Standard --public-ip-address-allocation static \
  --nsg "" \
  --storage-sku Premium_LRS --os-disk-size-gb 32 \
  --data-disk-sizes-gb 1024 --data-disk-caching None --data-disk-delete-option Detach \
  -o table

DB_PUBLIC_IP=$(az vm show --resource-group $RG --name $VM -d --query publicIps -o tsv)
echo "SSH address of the VM: $DB_PUBLIC_IP"
```

What the options do:

- `--nsg ""` stops Azure from making a second firewall on the VM. The subnet's firewall from part 4 does the job.
- The public address is only for SSH from your PC. The firewall closes every other port to the internet.
- `--data-disk-delete-option Detach` means that deleting the VM later does not delete the data disk with it.
- `--data-disk-caching None` is the safe starting point for a database.

## 7. Connect to the VM and prepare the data disk

In PowerShell on your PC (use the address printed above):

```powershell
ssh -i $HOME\.ssh\pariksha_vm azureuser@20.0.0.1
```

Answer `yes` to the question about the host. Every command in parts 7 to 10 that is not marked "PowerShell" or "Cloud Shell" runs **on the VM**, in this SSH window.

The data disk shows up under a fixed name. Check that it is the 1 TiB one and has nothing on it:

```bash
lsblk -o NAME,SIZE,TYPE,MOUNTPOINT
ls -l /dev/disk/azure/scsi1/
sudo blkid /dev/disk/azure/scsi1/lun0 || echo "No filesystem on the data disk: good, go on."
```

The `blkid` command must print nothing but that sentence. If it prints a filesystem, stop and tell me.

Format it, and mount it by its ID so that it comes back after every restart:

```bash
sudo mkfs.ext4 -m 0 -L pgdata /dev/disk/azure/scsi1/lun0
sudo mkdir -p /pgdata
DISK_UUID=$(sudo blkid -s UUID -o value /dev/disk/azure/scsi1/lun0)
echo "UUID=$DISK_UUID /pgdata ext4 defaults,noatime,nofail 0 2" | sudo tee -a /etc/fstab
sudo systemctl daemon-reload
sudo mount /pgdata
df -h /pgdata
```

`df` should show a size of about 1 TB. `nofail` lets the VM start even if the disk is missing, so that you can still log in and fix it. PostgreSQL itself will refuse to start without the disk (below), which is what you want.

## 8. Install and set up PostgreSQL 16

Ubuntu 24.04 carries PostgreSQL 16, which is one of the two versions this project was tested on, so no extra package source is needed.

```bash
sudo apt-get update
sudo apt-get install -y postgresql-common
# Do not let the installer make a default database in /var/lib. We make ours on the data disk.
sudo sed -i 's/^#\?create_main_cluster.*/create_main_cluster = false/' /etc/postgresql-common/createcluster.conf
sudo apt-get install -y postgresql-16 pgbackrest
pg_lsclusters      # prints only the header line: there is no cluster yet
```

Create the database cluster on the data disk, with checksums on (they catch a damaged disk page), in UTF-8:

```bash
sudo mkdir -p /pgdata/16
sudo chown postgres:postgres /pgdata/16
sudo pg_createcluster 16 main --datadir=/pgdata/16/main --locale=C.UTF-8 --encoding=UTF8 -- --data-checksums
```

Starting values for 4 cores and 16 GB. They are sensible defaults, not measured ones: tune them later from real numbers, not from guesses.

```bash
sudo tee /etc/postgresql/16/main/conf.d/10-pariksha.conf > /dev/null <<'CONF'
# Pariksha: starting values for a 4 core / 16 GB machine with an SSD data disk.
listen_addresses = 'localhost,10.20.2.4'
max_connections = 200
shared_buffers = 4GB
effective_cache_size = 11GB
maintenance_work_mem = 1GB
work_mem = 16MB
wal_buffers = 16MB
checkpoint_timeout = 15min
checkpoint_completion_target = 0.9
max_wal_size = 8GB
min_wal_size = 2GB
random_page_cost = 1.1
effective_io_concurrency = 200
autovacuum_vacuum_scale_factor = 0.05
autovacuum_analyze_scale_factor = 0.02
log_min_duration_statement = 500
log_checkpoints = on
log_lock_waits = on
track_io_timing = on
CONF
```

Allow the API in, and only the API: one rule that needs TLS, a password, and a connection from the API subnet, for the login `pariksha_app`, to the database `pariksha`. Your own work goes through SSH, so the migrator login is not allowed from the network at all.

```bash
echo 'hostssl  pariksha  pariksha_app  10.20.1.0/26  scram-sha-256' | sudo tee -a /etc/postgresql/16/main/pg_hba.conf
```

Make PostgreSQL wait for the data disk, then start it:

```bash
sudo mkdir -p /etc/systemd/system/postgresql@16-main.service.d
printf '[Unit]\nRequiresMountsFor=/pgdata\n' | sudo tee /etc/systemd/system/postgresql@16-main.service.d/mounts.conf
sudo systemctl daemon-reload
sudo systemctl enable postgresql
sudo systemctl start postgresql@16-main
pg_lsclusters
sudo -u postgres psql -Atc "show data_directory" -c "show data_checksums" -c "show ssl" -c "show shared_buffers" -c "show listen_addresses"
```

`pg_lsclusters` should say `online`. The last command should print `/pgdata/16/main`, `on`, `on`, `4GB` and `localhost,10.20.2.4`.

The connection is encrypted with the certificate Ubuntu makes for the machine. It is self-signed, so the API's connection string will say `Trust Server Certificate=true` (part 12): the traffic is encrypted, and nobody can reach the VM from outside the private network anyway.

## 9. Create the database and run the SQL scripts

All the SQL lives in `CRMApi/database/`. You run four files, in this order, on the VM:

| Step | File | Run as | What it does |
|---|---|---|---|
| 1 | `01_roles_and_schema.sql` | `postgres` (the superuser) | Makes the two logins `pariksha_migrator` (owns the tables, you use it) and `pariksha_app` (the API uses it) |
| 2 | `02_tables.sql` | `pariksha_migrator` | The tables. Once, on the empty database. |
| 3 | `03_routines.sql` | `pariksha_migrator` | The stored functions and procedures. Safe to run again whenever a routine changes. |
| 4 | `hosted/04_first_institute.sql` | `pariksha_migrator` | The first institute and its admin |

The API never changes the database by itself. At start-up it only checks that these scripts were run, and it stops with a clear message if they were not.

### 9.1 Copy the files to the VM

In PowerShell on your PC (use the VM's address, and keep the colon at the end):

```powershell
cd C:\workspace\ExamsApp\CRMApi\database
scp -i $HOME\.ssh\pariksha_vm 01_roles_and_schema.sql 02_tables.sql 03_routines.sql hosted\04_first_institute.sql azureuser@YOUR_VM_ADDRESS:
```

On the VM:

```bash
mkdir -p ~/sql && mv ~/0*.sql ~/sql/ && ls -l ~/sql
```

### 9.2 Step 1: the two logins

The file refuses to run while a `CHANGE_ME` password is left in it. This makes two long random passwords, puts them in the file and shows them once.

```bash
cd ~/sql
MIGPW=$(openssl rand -hex 16); APPPW=$(openssl rand -hex 16)
sed -i "s/\(v_migrator_password *constant text := \)'CHANGE_ME'/\1'$MIGPW'/; s/\(v_app_password *constant text := \)'CHANGE_ME'/\1'$APPPW'/" 01_roles_and_schema.sql
grep -c "'CHANGE_ME'" 01_roles_and_schema.sql      # must print 0
echo "pariksha_migrator: $MIGPW"
echo "pariksha_app:      $APPPW"
unset MIGPW APPPW
```

**Copy both passwords into your password manager now.** They are not stored anywhere else, and you need `pariksha_app`'s in part 12.

```bash
sudo -u postgres psql -v ON_ERROR_STOP=1 -c "create database pariksha;"
sudo -u postgres psql -d pariksha -v ON_ERROR_STOP=1 -q < ~/sql/01_roles_and_schema.sql && echo "step 1 done"
```

### 9.3 Steps 2 and 3: tables and routines

```bash
read -rs -p "pariksha_migrator password: " PGPASSWORD; echo; export PGPASSWORD
M="psql -h 127.0.0.1 -U pariksha_migrator -d pariksha -X -q -v ON_ERROR_STOP=1"
$M -f ~/sql/02_tables.sql > /dev/null && echo "step 2 done"
$M -f ~/sql/03_routines.sql > /dev/null && echo "step 3 done"
$M -Atc "select count(*) filter (where prokind='f') || ' functions, ' || count(*) filter (where prokind='p') || ' procedures' from pg_proc p join pg_namespace n on n.oid = p.pronamespace where n.nspname = 'public' and (proname like 'fn\_%' or proname like 'sp\_%')"
```

The last line should print `214 functions, 9 procedures` (223 in all; the number grows when I add routines). The `read` line asks for the password without showing it and keeps it out of the shell history.

### 9.4 Step 4: the first institute

```bash
nano ~/sql/04_first_institute.sql
```

Near the top, change the ten `CHANGE_ME` values (keep the quotes): `v_slug` (the institute's short name, for example `sharma-classes`: lower case, digits and hyphens, 3 to 40 characters), `v_name`, `v_legal_name`, `v_admin_name`, `v_admin_email` (the Google account the institute's admin will sign in with, not the same as your platform-owner email), `v_contact_email`, `v_address_line1`, `v_city`, `v_state_code` (the two-digit GST state code, with the leading zero, such as `27` for Maharashtra), and `v_pincode`. Save with Ctrl+O, Enter, Ctrl+X. **Write the slug down**: the React app needs it in part 13.

```bash
$M -f ~/sql/04_first_institute.sql
$M -Atc "select slug, status from tenants"
```

You should see a notice saying the institute was created, and then its slug with `active`. Running the file a second time for the same slug or email stops with the message "That slug or admin email is already in use" and changes nothing.

### 9.5 Check the API's login, then clean up

```bash
unset PGPASSWORD
read -rs -p "pariksha_app password: " PGPASSWORD; echo; export PGPASSWORD
psql "host=127.0.0.1 user=pariksha_app dbname=pariksha sslmode=require" -Atc "select fn_db_ping()"
unset PGPASSWORD
shred -u ~/sql/01_roles_and_schema.sql ~/sql/04_first_institute.sql
```

The first command should print `1`. The last line deletes the two files that now hold passwords and personal details. Keep `02_tables.sql` and `03_routines.sql` if you like: they hold none.

### 9.6 Reaching the database from your PC (pgAdmin)

The database has no public port, so you go through an SSH tunnel. In PowerShell, leave this window open while you work:

```powershell
ssh -i $HOME\.ssh\pariksha_vm -L 5433:127.0.0.1:5432 -N azureuser@YOUR_VM_ADDRESS
```

In pgAdmin, add a server with host `localhost`, port `5433`, database `pariksha`, user `pariksha_migrator`. Close the tunnel with Ctrl+C when you are done.

## 10. Backups

A VM's disk is not a backup. This part sends backups and the write-ahead log (the record of every change) to Blob storage with pgBackRest, so that you can restore to a point in time, for example "five minutes before someone deleted the wrong thing". Backups are encrypted before they leave the VM.

I could not run this part. It follows pgBackRest's documented settings for Azure. Run the checks at the end of it, and do the restore drill in 10.4 before you put real data in.

### 10.1 Storage for the backups (Cloud Shell)

```bash
az storage account create --resource-group $RG --name $SA --location $LOC \
  --sku Standard_LRS --kind StorageV2 --access-tier Hot \
  --https-only true --min-tls-version TLS1_2 --allow-blob-public-access false -o none
az storage container create --account-name $SA --name pgbackrest --auth-mode key -o none
SAKEY=$(az storage account keys list --resource-group $RG --account-name $SA --query "[0].value" -o tsv)
echo "Storage account: $SA"
echo "Key: $SAKEY"
```

`Standard_LRS` keeps three copies inside one Azure data centre area. It does not survive the loss of the whole region. If that matters to you, create the account as `Standard_GRS` instead (it costs more) and check the price in the calculator.

### 10.2 pgBackRest on the VM

Make the passphrase that encrypts the backups, and **save it outside Azure** (password manager, and a printed copy somewhere safe). Without it the backups cannot be read, and nobody can recover it.

```bash
openssl rand -base64 32
sudo nano /etc/pgbackrest/pgbackrest.conf
```

Replace the file's content with this, filling in the three values (the storage account name and key from 10.1, and the passphrase):

```ini
[global]
repo1-type=azure
repo1-path=/pariksha
repo1-azure-account=YOUR_STORAGE_ACCOUNT_NAME
repo1-azure-container=pgbackrest
repo1-azure-key=PASTE_THE_STORAGE_KEY
repo1-azure-key-type=shared
repo1-cipher-type=aes-256-cbc
repo1-cipher-pass=PASTE_THE_PASSPHRASE
repo1-retention-full=2
repo1-retention-diff=6
compress-type=zst
process-max=2
start-fast=y
log-level-console=info

[pariksha]
pg1-path=/pgdata/16/main
```

Lock the file (it holds two secrets), create the backup set, and switch on archiving of the write-ahead log:

```bash
sudo chown postgres:postgres /etc/pgbackrest/pgbackrest.conf
sudo chmod 640 /etc/pgbackrest/pgbackrest.conf
sudo -u postgres pgbackrest --stanza=pariksha stanza-create

sudo tee /etc/postgresql/16/main/conf.d/20-archive.conf > /dev/null <<'CONF'
archive_mode = on
archive_command = 'pgbackrest --stanza=pariksha archive-push %p'
CONF
sudo systemctl restart postgresql@16-main

sudo -u postgres pgbackrest --stanza=pariksha check
sudo -u postgres pgbackrest --stanza=pariksha --type=full backup
sudo -u postgres pgbackrest --stanza=pariksha info
```

`check` must finish without an error, and `info` must list one full backup.

### 10.3 Schedule it

```bash
sudo tee /etc/cron.d/pgbackrest > /dev/null <<'CRON'
# Times are UTC. 20:30 UTC is 02:00 the next morning in India.
30 20 * * 0   postgres  pgbackrest --stanza=pariksha --type=full backup
30 20 * * 1-6 postgres  pgbackrest --stanza=pariksha --type=diff backup
CRON
```

That is a full backup every week and a difference backup on the other days, keeping the last two full backups. The first full backup of 500 GB will take a good while, so start it outside exam hours.

If the backups stop (the storage is unreachable, the key was rotated), the write-ahead log piles up on the data disk and can fill it, and PostgreSQL then stops. So look at `pgbackrest info` and `df -h /pgdata` every week at first (part 17).

### 10.4 The restore drill

Do it now, while the database is small, so that you know the key, the passphrase and the steps all work. This stops the database for a minute:

```bash
sudo systemctl stop postgresql@16-main
sudo -u postgres pgbackrest --stanza=pariksha --delta restore
sudo systemctl start postgresql@16-main
sudo -u postgres psql -d pariksha -Atc "select count(*) from tenants"
```

The last command should print `1`. To go back to a moment in time instead of the end of the log, add the time (India time is +05:30):

```bash
sudo -u postgres pgbackrest --stanza=pariksha --delta --type=time --target="2027-01-15 14:30:00+05:30" --target-action=promote restore
```

If the VM itself is lost: create a new VM like part 6 (attach the old data disk if it survived, or make a new one), install PostgreSQL and pgBackRest as in parts 7 to 8 without creating a cluster, put the same `pgbackrest.conf` in place, and run `pgbackrest --stanza=pariksha restore`. Repeat a restore on a spare VM every few months: a backup you have never restored is only a hope.

## 11. The two web apps

One App Service plan holds both web apps. They start with a small placeholder image. The first GitHub deployment (part 14) replaces it with yours.

```bash
az appservice plan create --resource-group $RG --name $PLAN --is-linux --sku $PLAN_SKU --location $LOC -o none

ACR_ID=$(az acr show --name $ACR --query id -o tsv)

for APP in $API $UI; do
  az webapp create --resource-group $RG --plan $PLAN --name $APP \
    --container-image-name mcr.microsoft.com/dotnet/samples:aspnetapp -o none
  # older Azure CLI versions call that option --deployment-container-image-name
  az webapp update --resource-group $RG --name $APP --https-only true -o none
  az webapp config set --resource-group $RG --name $APP \
    --always-on true --http20-enabled true --min-tls-version 1.2 --ftps-state Disabled \
    --generic-configurations '{"acrUseManagedIdentityCreds": true}' -o none
  # Each app gets an identity of its own. It pulls images from the registry with it, so no password is involved.
  az webapp identity assign --resource-group $RG --name $APP -o none
  PID=$(az webapp identity show --resource-group $RG --name $APP --query principalId -o tsv)
  az role assignment create --assignee-object-id $PID --assignee-principal-type ServicePrincipal \
    --role AcrPull --scope $ACR_ID -o none
done

# The API needs WebSockets (the live leaderboard) and a link into the private network, to reach the database.
az webapp config set --resource-group $RG --name $API --web-sockets-enabled true -o none
az webapp vnet-integration add --resource-group $RG --name $API --vnet $VNET --subnet snet-app -o none

# The nginx container of the React app listens on 8080.
az webapp config appsettings set --resource-group $RG --name $UI --settings WEBSITES_PORT=8080 -o none
```

Notes:

- **Always on** keeps the apps loaded. The API needs it, because Hangfire (the background jobs) runs inside the API and sleeps when the app sleeps.
- The web apps get addresses like `https://pariksha-api-abc123.azurewebsites.net`. Azure also offers longer "unique" host names for new apps, but this command makes the classic ones, which the workflow files expect.
- By default only traffic to private addresses (such as 10.20.2.4) goes through the network link. Calls to Google, Razorpay and so on leave directly, which is what you want.
- If `az role assignment create` says the principal does not exist, wait a minute and run the loop's last two lines again for that app.
- On a trial subscription Azure may refuse a P1V3 plan. Then set `PLAN_SKU=B2`, run this part again, and move to P1V3 when you upgrade.

## 12. Key Vault, secrets and the API's settings

```bash
az keyvault create --resource-group $RG --name $KV --location $LOC --enable-rbac-authorization true -o none
KV_ID=$(az keyvault show --name $KV --query id -o tsv)

# You may write secrets; the API may read them.
ME=$(az ad signed-in-user show --query id -o tsv)
az role assignment create --assignee-object-id $ME --assignee-principal-type User \
  --role "Key Vault Secrets Officer" --scope $KV_ID -o none
API_PID=$(az webapp identity show --resource-group $RG --name $API --query principalId -o tsv)
az role assignment create --assignee-object-id $API_PID --assignee-principal-type ServicePrincipal \
  --role "Key Vault Secrets User" --scope $KV_ID -o none
```

If `az ad signed-in-user show` fails, give yourself the role in the portal instead: Key Vault > Access control (IAM) > Add role assignment > **Key Vault Secrets Officer** > your account. New role assignments can take a few minutes to start working. If the next commands say you are not authorised, wait and try again.

```bash
read -rs -p "pariksha_app password (from part 9): " APPPW; echo

az keyvault secret set --vault-name $KV --name database-connection-string -o none \
  --value "Host=$DB_IP;Port=5432;Database=pariksha;Username=pariksha_app;Password=$APPPW;SSL Mode=Require;Trust Server Certificate=true;Maximum Pool Size=50"
az keyvault secret set --vault-name $KV --name jwt-signing-key -o none --value "$(openssl rand -base64 48)"
az keyvault secret set --vault-name $KV --name payments-key-1 -o none --value "$(openssl rand -base64 32)"
az keyvault secret set --vault-name $KV --name whatsapp-webhook-secret -o none --value "$(openssl rand -hex 32)"
unset APPPW
```

**Keep a copy of `payments-key-1`** in your password manager: `az keyvault secret show --vault-name $KV --name payments-key-1 --query value -o tsv`. It encrypts the Razorpay secrets that institutes save. If it is lost, those secrets can never be read again and every institute must enter them again.

`Maximum Pool Size=50` caps how many database connections one API instance may hold, so that the database's 200 connections are never used up.

Now the API's settings. The secrets are Key Vault references: App Service reads the secret itself, and the value is never stored in the settings. Put your own Gmail in the first line. The platform-owner account is created from it the first time the API starts. It must be a different Gmail from the institute admin's.

```bash
ADMIN_EMAIL=you@gmail.com
KVURI=https://$KV.vault.azure.net/secrets

az webapp config appsettings set --resource-group $RG --name $API -o none --settings \
  WEBSITES_PORT=8080 \
  ASPNETCORE_ENVIRONMENT=Production \
  ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
  Database__ConnectionString="@Microsoft.KeyVault(SecretUri=$KVURI/database-connection-string/)" \
  Jwt__SigningKey="@Microsoft.KeyVault(SecretUri=$KVURI/jwt-signing-key/)" \
  Payments__Keys__1="@Microsoft.KeyVault(SecretUri=$KVURI/payments-key-1/)" \
  Payments__CurrentKeyVersion=1 \
  Payments__PublicApiUrl="https://$API.azurewebsites.net" \
  WhatsApp__WebhookSecret="@Microsoft.KeyVault(SecretUri=$KVURI/whatsapp-webhook-secret/)" \
  Cors__AllowedOrigins__0="https://$UI.azurewebsites.net" \
  Seed__SuperAdminEmail="$ADMIN_EMAIL" \
  Seed__DemoData=false \
  Auth__EnableDevLogin=false \
  Redis__Enabled=false \
  Hangfire__Enabled=true
```

What the less obvious ones do:

- `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` makes the API see each visitor's real address and `https`, not the address of Azure's front door. The rate limiter and the audit log need that.
- `Cors__AllowedOrigins__0` is the only address allowed to call the API from a browser. It must equal the address in the browser's bar exactly: `https`, no slash at the end. Change it when you add a domain (part 15).
- `Payments__PublicApiUrl` is the first part of the webhook address shown to each institute admin for Razorpay.
- Add `Google__ClientId` here once you have the OAuth client id from the Google Cloud console.
- `Seed__DemoData=false` and `Auth__EnableDevLogin=false` keep demo data and the developer login out of production.

In the portal, **your API web app > Settings > Environment variables** shows each Key Vault reference with a green tick when it resolves. A red cross means the role assignment above has not arrived yet, or the secret name is wrong.

## 13. Let GitHub deploy for you

You need an empty **private** repository on GitHub (github.com > New repository > Private, with no README).

### 13.1 The two workflow files

GitHub reads its workflows from a folder named `.github/workflows`. I was not allowed to write into that folder from here, so I sent you the two files separately: `api-deploy.yml` and `ui-deploy.yml`. Save them on your PC at:

```
C:\workspace\ExamsApp\.github\workflows\api-deploy.yml
C:\workspace\ExamsApp\.github\workflows\ui-deploy.yml
```

`Deploy API` runs the unit tests, builds the API image, pushes it to your registry and deploys it. `Deploy UI` builds the React app inside an image and deploys that. Each image is tagged with the commit, so you can go back to an older version.

### 13.2 Let GitHub sign in to Azure without a password

Sign-in uses OpenID Connect, so no Azure password is stored in GitHub. In Cloud Shell, with your own GitHub user name and repository name:

```bash
GH=OWNER/REPO               # for example: sharma/pariksha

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
echo "UI_APP_NAME=$UI"
echo "VITE_API_BASE_URL=https://$API.azurewebsites.net/api/v1"
```

If `az ad app create` says you lack permission, your Azure sign-in cannot register applications. Tell me and I will give you the other way (a publish profile).

In GitHub, open your repository > **Settings > Secrets and variables > Actions** and add:

| Tab | Name | Value |
|---|---|---|
| Secrets | `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | the echo lines above |
| Variables | `ACR_NAME`, `API_APP_NAME`, `UI_APP_NAME` | the echo lines above |
| Variables | `VITE_API_BASE_URL` | the echo line above |
| Variables | `VITE_TENANT_SLUG` | the slug you chose in part 9.4 |

The two `VITE_` values are written into the web app's JavaScript when it is built, which anyone can read in the browser, so they are variables and not secrets. Nothing secret ever goes into the React app.

### 13.3 Put the code on GitHub

The folder `C:\workspace\ExamsApp` is not a git repository yet. In PowerShell:

```powershell
cd C:\workspace\ExamsApp
git init -b main
git add .
git status
```

Read the list that `git status` prints before you go on. It must show no `.env` file, no password, no `node_modules`, and no `bin` or `obj` folders. If anything like that is there, stop and tell me. Then:

```powershell
git commit -m "Pariksha: first commit"
git remote add origin https://github.com/OWNER/REPO.git
git push -u origin main
```

## 14. First deployment and check

The push starts both workflows. Open the repository's **Actions** tab and watch `Deploy API` (tests, builds, deploys, then asks `/api/v1/health/ready` until it answers) and `Deploy UI`. The first API run takes several minutes. When both are green, in Cloud Shell:

```bash
curl -s https://$API.azurewebsites.net/api/v1/health/ready ; echo
curl -s https://$UI.azurewebsites.net/healthz
```

The first should answer with `ready`, which means the API started and reached PostgreSQL. The second answers `ok`. Open `https://pariksha-ui-<ID>.azurewebsites.net` in a browser to see the landing page.

Now switch on the health checks and the log:

```bash
az webapp config set --resource-group $RG --name $API --generic-configurations '{"healthCheckPath": "/api/v1/health"}' -o none
az webapp config set --resource-group $RG --name $UI --generic-configurations '{"healthCheckPath": "/healthz"}' -o none
az webapp log config --resource-group $RG --name $API --docker-container-logging filesystem -o none
az webapp log tail --resource-group $RG --name $API       # live log, Ctrl+C to stop
```

With one instance a health check only reports. It starts to protect you when you add a second instance.

You can see everything, but you cannot sign in yet (part 1, point 1).

From now on, every push to `main` that changes `CRMApi` deploys the API, and every push that changes `CRMUI` deploys the web app. To go back, run the workflow again on an older commit (Actions > the workflow > Run workflow), or set the web app's image to an older tag.

## 15. Your own domain and HTTPS

Google sign-in and real users both want addresses like `app.yourdomain.in` and `api.yourdomain.in`. You need to own a domain and be able to add DNS records at the company that holds it. Azure gives the certificates free.

1. In Cloud Shell, get the check codes Azure wants to see in DNS:

   ```bash
   az webapp show --resource-group $RG --name $UI  --query customDomainVerificationId -o tsv
   az webapp show --resource-group $RG --name $API --query customDomainVerificationId -o tsv
   ```

2. At your DNS provider add four records (use your own domain):

   | Type | Name | Value |
   |---|---|---|
   | CNAME | `app` | `pariksha-ui-<ID>.azurewebsites.net` |
   | CNAME | `api` | `pariksha-api-<ID>.azurewebsites.net` |
   | TXT | `asuid.app` | the first code |
   | TXT | `asuid.api` | the second code |

3. Wait a few minutes, then bind each name and get its free certificate:

   ```bash
   UI_HOST=app.yourdomain.in
   API_HOST=api.yourdomain.in

   bind_domain() {   # $1 = the web app's name, $2 = the domain name
     az webapp config hostname add --resource-group $RG --webapp-name "$1" --hostname "$2" -o none
     THUMB=$(az webapp config ssl create --resource-group $RG --name "$1" --hostname "$2" --query thumbprint -o tsv)
     az webapp config ssl bind --resource-group $RG --name "$1" --certificate-thumbprint "$THUMB" --ssl-type SNI -o none
   }
   bind_domain $UI $UI_HOST
   bind_domain $API $API_HOST
   ```

   The portal does the same with a guide: your web app > **Custom domains > Add custom domain**, then **Add binding** with an **App Service Managed Certificate**.

4. Tell the API and the web app about the new addresses:

   ```bash
   az webapp config appsettings set --resource-group $RG --name $API -o none --settings \
     Cors__AllowedOrigins__0="https://$UI_HOST" \
     Payments__PublicApiUrl="https://$API_HOST"
   ```

   In GitHub, change the variable `VITE_API_BASE_URL` to `https://api.yourdomain.in/api/v1`, then run **Deploy UI** again (Actions > Deploy UI > Run workflow), because that value is built into the files.

5. In the Google Cloud console, add `https://app.yourdomain.in` as an authorised origin of your OAuth client.

## 16. Before real users

- [ ] The Google sign-in button, in the React app. Without it nobody can sign in.
- [ ] A Google OAuth client for your real domain, and `Google__ClientId` set on the API.
- [ ] The sign-in limit and the sign-out on "too many requests" (part 1, point 3), fixed, and a load test with as many students as you expect.
- [ ] Razorpay: each institute's admin enters its own keys on the payment settings screen. The live webhook address is `Payments__PublicApiUrl` plus the path that screen shows.
- [ ] `Seed__DemoData` and `Auth__EnableDevLogin` are `false` (part 12 does it). Never set `ASPNETCORE_ENVIRONMENT` to Development here.
- [ ] The restore drill (10.4) done once, with the encryption passphrase and `payments-key-1` saved outside Azure.
- [ ] A reboot test: restart the VM (`sudo reboot`) and check that the disk is mounted and `pg_lsclusters` says `online` again.
- [ ] The budget alert and your GSTIN (part 2).
- [ ] The SSH rule allows only your own address, and the VM has no password login (it was made with a key only).
- [ ] A written note of where each secret lives: the two database passwords, the backup passphrase, the storage key, `payments-key-1`.
- [ ] QuestPDF licence check for your kind of use (it makes the PDF receipts).

## 17. Running it

**Look at these once a week at first** (on the VM):

```bash
pg_lsclusters
df -h /pgdata /
sudo -u postgres pgbackrest --stanza=pariksha info
sudo -u postgres psql -Atc "select last_archived_time, last_failed_time from pg_stat_archiver"
```

The newest backup should be less than a day old, the disk should not be above about 80%, and `last_failed_time` should be empty or older than `last_archived_time`.

**From Cloud Shell:**

```bash
az webapp log tail --resource-group $RG --name $API                 # live log, Ctrl+C to stop
az webapp restart  --resource-group $RG --name $API
az appservice plan update --resource-group $RG --name $PLAN --sku P2V3     # more API power: both apps move together
az network nsg rule update --resource-group $RG --nsg-name $NSG --name allow-ssh-from-my-pc --source-address-prefixes NEW_ADDRESS
```

**A changed routine** (a file in `database/routines/`): on your PC run `build.ps1` in `CRMApi\database`, copy the new `03_routines.sql` to the VM as in 9.1, and run it as `pariksha_migrator` like step 3 in 9.3. The API notices on its next call. A changed table needs a new numbered file in `database/tables/`, run once (see `database/README.md`).

**Before a scheduled test with many students:** scale the plan up a few minutes before, and back down after. Scaling out to several API instances needs Redis (see "Later").

**Patching.** Ubuntu installs security updates by itself. Some updates (the kernel) only take effect after a reboot, so once a month, outside exam hours, run `sudo apt-get update && sudo apt-get -y upgrade` and `sudo reboot`, then check `pg_lsclusters`.

**A bigger data disk.** The disk can be made larger, never smaller. Each size is a step up in price:

```bash
DISK=$(az vm show --resource-group $RG --name $VM --query "storageProfile.dataDisks[0].name" -o tsv)
az disk update --resource-group $RG --name $DISK --size-gb 2048
```

If Azure says the VM must be stopped first, run `az vm deallocate` first and `az vm start` after. Then, on the VM, `sudo resize2fs /dev/disk/azure/scsi1/lun0` makes the filesystem use the new space.

**Pausing a UAT setup.** `az vm deallocate --resource-group $RG --name $VM` stops the VM's compute charge (the disks and the public address still bill), and `az vm start` brings it back; the database comes up by itself. An App Service plan bills while it exists, even if the apps are stopped, so scale it down to B1 for a long pause.

## Later

- **More than one API instance.** Create Azure Managed Redis, then set `Redis__Enabled=true` and `Redis__ConnectionString` (as a Key Vault secret) and scale out. Redis carries the live-leaderboard messages and the shared cache between instances. I have not set Redis up on Azure yet.
- **A second database server.** One VM is one point of failure. A restore of 500 GB takes roughly an hour or more, and the site is down meanwhile. A streaming replica on a second VM, or Azure's managed PostgreSQL with zone redundancy, shortens that.
- **Application Insights** for traces and alerts.
- **A staging slot** on the App Service plan, to deploy without a pause.
- **A firewall on the backup storage account**, so that only the VM's address can reach it.

## 18. If something goes wrong

| What you see | Likely cause |
|---|---|
| `az vm create` says quota exceeded or the size is not available | Part 3: ask for more cores, upgrade the subscription, or try another region. |
| The data disk is not under `/pgdata` after a reboot | `sudo mount -a` and `df -h /pgdata`. Check `/etc/fstab` has the line from part 7. |
| PostgreSQL will not start | `sudo journalctl -u postgresql@16-main -n 50`, and `sudo tail -50 /var/log/postgresql/postgresql-16-main.log`. Usually the disk is not mounted or a setting in `conf.d` has a typo. |
| Actions: `AADSTS70021` or "no matching federated identity" | The `GH` value in 13.2 differs from the repository, or the branch is not `main`. Create the credential again. |
| Actions: `AuthorizationFailed` | The deploy identity lacks Contributor on the resource group or AcrPush on the registry (13.2). |
| A web app shows "Application Error", or still shows the placeholder | `WEBSITES_PORT` must be `8080` on both apps. Check which image runs: `az webapp config container show --resource-group $RG --name $API`. |
| The log says the image could not be pulled | The AcrPull role has not arrived yet (wait a few minutes), or `acrUseManagedIdentityCreds` is not true (part 11). |
| `health/ready` stays 503 | `az webapp log tail`. The API prints the reason at start-up. `28P01` is a wrong password. A time-out means the API cannot reach `10.20.2.4:5432`: check the network link (part 11), the firewall rule (part 4) and `listen_addresses` (part 8). `no pg_hba.conf entry` means the rule in part 8 is missing or has the wrong subnet. `3D000` is a missing database. A message that the database is not initialised means the SQL scripts were not run (part 9). |
| The log complains about the certificate | The connection string must include `SSL Mode=Require;Trust Server Certificate=true` (part 12). |
| SSH times out | Your PC's address changed. Update the rule (part 17). |
| The disk fills up | The backups stopped and the write-ahead log is piling up. `sudo -u postgres pgbackrest --stanza=pariksha check`, then fix the cause (storage key, passphrase, network). |
| Browser console shows a CORS error | `Cors__AllowedOrigins__0` is not exactly the address in the browser's bar. Changing a setting restarts the app. |
| A Key Vault reference shows a red cross | Wait a few minutes after part 12, check the secret name, and check that the app's identity has **Key Vault Secrets User**. |
| Sign-in does not work | Expected until the Google button exists (part 1, point 1). |

## 19. Clean up

Deleting the resource group deletes everything in it: both web apps, the VM, **the data disk and the backups**. Only do this when you are sure.

```bash
az group delete --name $RG --yes --no-wait
az ad app delete --id $APP_ID                      # the GitHub sign-in made in part 13
az group exists --name $RG                         # wait until this prints false, then:
az keyvault purge --name $KV --location $LOC       # a deleted Key Vault keeps its name for 90 days unless you purge it
```

Delete the three GitHub secrets and the variables too, and the SSH key on your PC if you no longer need it.
