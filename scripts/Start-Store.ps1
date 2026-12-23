# Local demo only. Never reuse the cluster or credentials of a live shop.
[CmdletBinding()]
param(
    [string]$PgBin = "$env:ProgramFiles\PostgreSQL\18\bin",
    [switch]$CreateAdmin,
    [switch]$Stop,
    [switch]$InitializeOnly,
    [switch]$TestCluster
)

$ErrorActionPreference = 'Stop'
$root = Join-Path $env:LOCALAPPDATA 'VNE\PublicDemo'
$port = 55442
if ($TestCluster) {
    $root = Join-Path $env:LOCALAPPDATA 'VNE\PublicTests'
    $port = 55443
}
$data = Join-Path $root 'data'
$ctl = Join-Path $PgBin 'pg_ctl.exe'
if (!(Test-Path $ctl)) { throw "PostgreSQL tools not found: $PgBin" }
function Assert-PostgresCommand([string]$operation) {
    if ($LASTEXITCODE -ne 0) { throw "$operation failed. Check $root and port $port." }
}
function New-LocalPassword {
    $bytes = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    return [Convert]::ToBase64String($bytes)
}
function Get-LocalPassword([string]$name) {
    $path = Join-Path $root "$name.xml"
    if (!(Test-Path $path)) {
        if (Test-Path "$data\PG_VERSION") { throw "Missing credential: $name" }
        ConvertTo-SecureString (New-LocalPassword) -AsPlainText -Force | Export-Clixml -Path $path
    }
    return [Net.NetworkCredential]::new('', (Import-Clixml $path)).Password
}

if ($Stop) {
    if (!(Test-Path "$data\postmaster.pid")) { return }
    & $ctl -D $data -m fast -w stop
    Assert-PostgresCommand 'Stop'
    return
}
New-Item -ItemType Directory -Force -Path $root | Out-Null
$password = Get-LocalPassword 'catalog'
if (!(Test-Path "$root\configured")) { $owner = Get-LocalPassword 'owner' }
if (!(Test-Path "$data\PG_VERSION")) {
    $pwFile = [IO.Path]::GetTempFileName()
    try {
        [IO.File]::WriteAllText($pwFile, $owner, [Text.Encoding]::ASCII)
        & "$PgBin\initdb.exe" -D $data -U vne_owner --encoding=UTF8 --locale=C --auth=scram-sha-256 "--pwfile=$pwFile"
        Assert-PostgresCommand 'Init'
    } finally { Remove-Item -LiteralPath $pwFile }
}
& $ctl -D $data status | Out-Null
if ($LASTEXITCODE -ne 0) {
    & $ctl -D $data -l "$root\postgres.log" -o "-h 127.0.0.1 -p $port" -w start
    Assert-PostgresCommand 'Start'
}
if (!(Test-Path "$root\configured")) {
    $oldPassword = $env:PGPASSWORD
    try {
        $env:PGPASSWORD = $owner
        # The application role owns only the disposable development database.
        @"
SELECT 'CREATE ROLE vne_app LOGIN' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname='vne_app') \gexec
ALTER ROLE vne_app PASSWORD '$password';
SELECT 'CREATE DATABASE vne_demo OWNER vne_app' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname='vne_demo') \gexec
REVOKE CONNECT ON DATABASE vne_demo FROM PUBLIC;
GRANT CONNECT ON DATABASE vne_demo TO vne_app;
"@ | & "$PgBin\psql.exe" -X -w -h 127.0.0.1 -p $port -U vne_owner -d postgres -v ON_ERROR_STOP=1
        Assert-PostgresCommand 'Provision'
        New-Item -ItemType File -Path "$root\configured" | Out-Null
    } finally { $env:PGPASSWORD = $oldPassword }
}
if ($InitializeOnly) { return }
$oldConnection = $env:ConnectionStrings__Postgres
$oldEmail = $env:Admin__Email
$oldAdminPassword = $env:Admin__Password
try {
    $env:ConnectionStrings__Postgres = "Host=127.0.0.1;Port=$port;Database=vne_demo;Username=vne_app;Password=$password;Include Error Detail=false"
    if ($CreateAdmin) {
        $email = Read-Host 'Admin email (unused address)'
        if ($email -notmatch '^[^@\s]+@[^@\s]+$') { throw 'Invalid email' }
        $secret = Read-Host 'New password (12-128 characters)' -AsSecureString
        if ($secret.Length -lt 12 -or $secret.Length -gt 128) { throw 'Invalid password length' }
        $env:Admin__Email = $email
        $env:Admin__Password = [Net.NetworkCredential]::new('', $secret).Password
    }
    $url = if ($TestCluster) { 'http://localhost:5238' } else { 'http://localhost:5180' }
    # Keep test binaries independent of a running portfolio instance on Windows.
    $buildArgs = if ($TestCluster) { @('--artifacts-path', "$PSScriptRoot\..\Store\bin\refactor") } else { @() }
    & dotnet run -c Release --project "$PSScriptRoot\..\Store" @buildArgs -- "--urls=$url"
} finally {
    $env:ConnectionStrings__Postgres = $oldConnection
    $env:Admin__Email = $oldEmail
    $env:Admin__Password = $oldAdminPassword
}
