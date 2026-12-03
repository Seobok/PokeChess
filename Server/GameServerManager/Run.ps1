$ErrorActionPreference='Stop'
$managerRoot=Join-Path $env:LOCALAPPDATA 'PokeChess/GameServerManager'
if(!(Test-Path -LiteralPath (Join-Path $managerRoot 'appsettings.json'))){throw 'Run Configure.ps1 first.'}
$pidFile=Join-Path $managerRoot 'manager.pid'
if(Test-Path -LiteralPath $pidFile){
    $runningId=0
    if([int]::TryParse((Get-Content -LiteralPath $pidFile -Raw).Trim(),[ref]$runningId)){
        $listener=Get-NetTCPConnection -State Listen -LocalPort 18443 -ErrorAction SilentlyContinue
        if($listener.OwningProcess -contains $runningId){Write-Output "GameServerManager is already listening on 18443 (PID $runningId).";return}
    }
}
$output=Join-Path $managerRoot 'app'
$dotnet=Join-Path $env:LOCALAPPDATA 'PokeChess/Dotnet/dotnet.exe'
if(!(Test-Path -LiteralPath $dotnet)){throw 'Install .NET 10 SDK into LocalAppData/PokeChess/Dotnet first.'}
& $dotnet publish (Join-Path $PSScriptRoot 'GameServerManager.csproj') -c Release --no-self-contained -o $output --nologo
if($LASTEXITCODE -ne 0){throw 'Manager publish failed.'}
# Foreground service: Ctrl+C stops the manager and its owned game servers.
Push-Location $managerRoot
try{& $dotnet (Join-Path $output 'GameServerManager.dll') --contentRoot $managerRoot}
finally{Pop-Location}
