<#
.SYNOPSIS
    One-time setup for running the Pariksha API on your PC.

.DESCRIPTION
    1. Creates .env (used by docker compose) with random passwords and a random JWT signing key.
       If .env already exists it is kept, and its values are reused.
    2. Stores the same values in dotnet user-secrets, so "dotnet run --project src/Pariksha.Api"
       connects to the docker database on localhost with no secret written to any file in git.

    Run it from the CRMApi folder:
        powershell -ExecutionPolicy Bypass -File scripts\setup-dev.ps1 -SuperAdminEmail you@gmail.com -GoogleClientId <id>

.PARAMETER SuperAdminEmail
    Your own Gmail address. A platform SuperAdmin with this email is created on first start.

.PARAMETER GoogleClientId
    The OAuth client id of the React app (Google Cloud console). Optional: without it, only the
    development login works.

.PARAMETER DemoAdminEmail
    Optional. A SECOND Gmail address, to be the admin of the demo institute so you can try the real
    Google sign-in as an institute admin. It must differ from SuperAdminEmail, because one Gmail can
    belong to only one account. Leave it out and the demo admin is demo.admin@example.com, which
    works with the development login.
#>
param(
    [Parameter(Mandatory = $true)] [string] $SuperAdminEmail,
    [string] $GoogleClientId = "",
    [string] $DemoAdminEmail = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $root ".env"
$apiProject = Join-Path $root "src\Pariksha.Api"

if (-not [string]::IsNullOrWhiteSpace($DemoAdminEmail) -and $DemoAdminEmail.Trim().ToLowerInvariant() -eq $SuperAdminEmail.Trim().ToLowerInvariant()) {
    throw "DemoAdminEmail must be a different Gmail address from SuperAdminEmail. One Gmail can belong to only one account."
}

function New-Secret([int] $length) {
    $bytes = New-Object byte[] 96
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    $text = [Convert]::ToBase64String($bytes) -replace "[^A-Za-z0-9]", ""
    return $text.Substring(0, $length)
}

function New-PaymentsKey() {
    # 32 random bytes as base64: the encryption key for the institutes' Razorpay secrets.
    $bytes = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    return [Convert]::ToBase64String($bytes)
}

function New-WebhookSecret() {
    # 32 random bytes as hex: the secret that signs WhatsApp delivery reports.
    $bytes = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    return ([BitConverter]::ToString($bytes) -replace "-", "").ToLowerInvariant()
}

function Read-EnvFile([string] $path) {
    $values = @{}
    foreach ($line in Get-Content $path) {
        if ($line -match "^\s*([A-Z0-9_]+)\s*=\s*(.*)$") { $values[$Matches[1]] = $Matches[2].Trim() }
    }
    return $values
}

if (Test-Path $envFile) {
    Write-Host ".env already exists. Keeping it and reusing its values."
    $values = Read-EnvFile $envFile
    if ([string]::IsNullOrWhiteSpace($values.PAYMENTS_KEY_1)) {
        # An .env from before online payments: add the key and leave every other line alone.
        $values.PAYMENTS_KEY_1 = New-PaymentsKey
        Add-Content -Path $envFile -Value @("PAYMENTS_KEY_1=$($values.PAYMENTS_KEY_1)", "PAYMENTS_CURRENT_KEY_VERSION=1", "PAYMENTS_PUBLIC_API_URL=http://localhost:5001") -Encoding ascii
        Write-Host "Added PAYMENTS_KEY_1 to .env. Keep a copy: without it the saved Razorpay secrets cannot be read."
    }
    if ([string]::IsNullOrWhiteSpace($values.WHATSAPP_WEBHOOK_SECRET)) {
        # An .env from before WhatsApp messaging: add the secret and leave every other line alone.
        $values.WHATSAPP_WEBHOOK_SECRET = New-WebhookSecret
        Add-Content -Path $envFile -Value @("WHATSAPP_WEBHOOK_SECRET=$($values.WHATSAPP_WEBHOOK_SECRET)") -Encoding ascii
        Write-Host "Added WHATSAPP_WEBHOOK_SECRET to .env."
    }
}
else {
    $values = @{
        POSTGRES_PASSWORD          = New-Secret 24
        PARIKSHA_MIGRATOR_PASSWORD = New-Secret 24
        PARIKSHA_APP_PASSWORD      = New-Secret 24
        JWT_SIGNING_KEY            = New-Secret 48
        PAYMENTS_KEY_1             = New-PaymentsKey
        WHATSAPP_WEBHOOK_SECRET    = New-WebhookSecret
        GOOGLE_CLIENT_ID           = $GoogleClientId
        SEED_SUPERADMIN_EMAIL      = $SuperAdminEmail
        API_ENVIRONMENT            = "Development"
        SEED_DEMO_DATA             = "true"
        SEED_DEMO_ADMIN_EMAIL      = $DemoAdminEmail
        AUTH_ENABLE_DEV_LOGIN      = "true"
        CORS_ORIGIN                = "http://localhost:5173"
    }

    $lines = @(
        "# Created by scripts/setup-dev.ps1. This file is ignored by git. Do not share it.",
        "POSTGRES_PASSWORD=$($values.POSTGRES_PASSWORD)",
        "PARIKSHA_MIGRATOR_PASSWORD=$($values.PARIKSHA_MIGRATOR_PASSWORD)",
        "PARIKSHA_APP_PASSWORD=$($values.PARIKSHA_APP_PASSWORD)",
        "JWT_SIGNING_KEY=$($values.JWT_SIGNING_KEY)",
        "PAYMENTS_KEY_1=$($values.PAYMENTS_KEY_1)",
        "PAYMENTS_CURRENT_KEY_VERSION=1",
        "PAYMENTS_PUBLIC_API_URL=http://localhost:5001",
        "WHATSAPP_WEBHOOK_SECRET=$($values.WHATSAPP_WEBHOOK_SECRET)",
        "GOOGLE_CLIENT_ID=$($values.GOOGLE_CLIENT_ID)",
        "SEED_SUPERADMIN_EMAIL=$($values.SEED_SUPERADMIN_EMAIL)",
        "API_ENVIRONMENT=$($values.API_ENVIRONMENT)",
        "SEED_DEMO_DATA=$($values.SEED_DEMO_DATA)",
        "SEED_DEMO_ADMIN_EMAIL=$($values.SEED_DEMO_ADMIN_EMAIL)",
        "AUTH_ENABLE_DEV_LOGIN=$($values.AUTH_ENABLE_DEV_LOGIN)",
        "CORS_ORIGIN=$($values.CORS_ORIGIN)"
    )
    Set-Content -Path $envFile -Value $lines -Encoding ascii
    Write-Host "Created $envFile"
}

# user-secrets: the same values, for "dotnet run" on your PC (the database is on localhost:5432).
$appPassword = $values.PARIKSHA_APP_PASSWORD

function Set-Secret([string] $name, [string] $value) {
    # An empty value is skipped: it keeps the setting unset, which is what the API expects.
    if ([string]::IsNullOrWhiteSpace($value)) { return }
    dotnet user-secrets set $name $value --project $apiProject | Out-Null
}

dotnet user-secrets init --project $apiProject | Out-Null
Set-Secret "Database:ConnectionString" "Host=localhost;Port=5432;Database=pariksha;Username=pariksha_app;Password=$appPassword"
Set-Secret "Jwt:SigningKey" $values.JWT_SIGNING_KEY
Set-Secret "Payments:Keys:1" $values.PAYMENTS_KEY_1
Set-Secret "WhatsApp:WebhookSecret" $values.WHATSAPP_WEBHOOK_SECRET
Set-Secret "Google:ClientId" $values.GOOGLE_CLIENT_ID
Set-Secret "Seed:SuperAdminEmail" $values.SEED_SUPERADMIN_EMAIL
Set-Secret "Seed:DemoData" $values.SEED_DEMO_DATA
Set-Secret "Seed:DemoAdminEmail" $values.SEED_DEMO_ADMIN_EMAIL
Set-Secret "Auth:EnableDevLogin" $values.AUTH_ENABLE_DEV_LOGIN

Write-Host ""
Write-Host "Done. Next:"
Write-Host "  1. docker compose up -d postgres redis      (starts the database and cache; the first start builds the tables and routines from the database folder)"
Write-Host "  2. dotnet run --project src/Pariksha.Api    (starts the API at http://localhost:5001)"
Write-Host "  3. Open http://localhost:5001/swagger"
Write-Host ""
Write-Host "Or run everything in docker:  docker compose up -d --build"
