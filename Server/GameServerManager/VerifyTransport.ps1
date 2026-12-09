param([ValidateSet(2,8)][int]$Players=2,[switch]$LargeCombat)
$ErrorActionPreference='Stop'
$qaRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../../outputs/remote-server-qa'))
New-Item -ItemType Directory -Force $qaRoot|Out-Null
$privateRoot=Join-Path $env:LOCALAPPDATA 'PokeChess/GameServerManager'
$exe=Join-Path $env:LOCALAPPDATA 'PokeChess/LocalServers/Build/PokeChessServer.exe'
$match=[guid]::NewGuid().ToString('N')
$tokens=@(1..$Players|ForEach-Object {[guid]::NewGuid().ToString('N')})
$roster=@(1..$Players|ForEach-Object {"probe-$_"})
$hashes=@($tokens|ForEach-Object {[Convert]::ToBase64String([System.Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($_)))})
$launch=Join-Path $qaRoot "$match.json"
@{start=@{matchId=$match;gameVersion='1.0';ruleVersion='pokechess-alpha-v8-synergy-v12';players=$roster};port=29778;tokens=$hashes;readyPath=($launch+'.ready');listenAddress='127.0.0.1';certificatePath=(Join-Path $privateRoot 'server.pem');privateKeyPath=(Join-Path $privateRoot 'server.key');admissionExpiresAt=[DateTimeOffset]::UtcNow.AddMinutes(2).ToUnixTimeSeconds();maxLifetimeSeconds=90;qaLargeCombat=[bool]$LargeCombat}|ConvertTo-Json -Depth 5|Set-Content $launch
$owned=@()
try {
    $server=Start-Process -FilePath $exe -ArgumentList "-batchmode -nographics -pokechess-server `"$launch`" -logFile `"$qaRoot/$match-server.log`"" -WindowStyle Hidden -PassThru
    $owned+=$server
    $end=(Get-Date).AddSeconds(30)
    while(!(Test-Path ($launch+'.ready'))){if($server.HasExited -or (Get-Date)-gt $end){throw 'Probe server failed to start'};Start-Sleep -Milliseconds 100}
    0..($Players-1)|ForEach-Object {
        $i=$_;$config=Join-Path $qaRoot "$match-client$i.json";$report=Join-Path $qaRoot "$match-report$i.json"
        @{matchId=$match;playerId=$roster[$i];token=$tokens[$i];port=29778;caPath=(Join-Path $privateRoot 'server.pem');output=$report;requireLargeCombat=[bool]$LargeCombat}|ConvertTo-Json|Set-Content $config
        $owned+=Start-Process -FilePath $exe -ArgumentList "-batchmode -nographics -pokechess-connection-probe `"$config`" -logFile `"$qaRoot/$match-client$i.log`"" -WindowStyle Hidden -PassThru
    }
    $end=(Get-Date).AddSeconds(55)
    while((Get-Date)-lt $end){if(@(0..($Players-1)|Where-Object {!(Test-Path "$qaRoot/$match-report$_.json")}).Count -eq 0){break};Start-Sleep -Milliseconds 200}
    foreach($i in 0..($Players-1)){$result=Get-Content "$qaRoot/$match-report$i.json" -Raw|ConvertFrom-Json;if(!$result.success){throw "Probe $i failed: $($result.message)"};Write-Output "PASS client $i : $($result.message)"}
    if($server.HasExited){throw 'Server exited during transport probe'}
    @{status='passed';matchId=$match;players=$Players;largeCombat=[bool]$LargeCombat;checks=@('DTLS certificate verification','client admission','owner snapshot isolation','BuyXP command and gold deduction','server remains alive')}|ConvertTo-Json|Set-Content (Join-Path $qaRoot 'verification.json')
} finally {
    foreach($process in $owned){if(!$process.HasExited){Stop-Process -Id $process.Id}}
    # Only this test's synthetic tokens are removed. Logs and non-secret reports remain.
    foreach($i in 0..($Players-1)){Remove-Item -LiteralPath (Join-Path $qaRoot "$match-client$i.json") -ErrorAction SilentlyContinue}
}
