param([switch]$Equipped)
$ErrorActionPreference='Stop'
$fxQaCase=if ($Equipped) { 'equipped' } else { 'unequipped' }
$fxQaRoot=(New-Item -ItemType Directory -Force "PokeChess/TestResults/TacticalPerks/training-network/$fxQaCase").FullName
$fxQaExe=(Resolve-Path 'PokeChess/Builds/TrainingMultiplayerQA/PokeChessTrainingQA.exe').Path
$fxQaPort=18763 + [int]$Equipped.IsPresent
$fxQaTokens=@([guid]::NewGuid().ToString('N'),[guid]::NewGuid().ToString('N'))
$fxQaMatch='perk-fx-loopback'
$fxQaReady=Join-Path $fxQaRoot 'server.ready'
$fxQaServerDoc=Join-Path $fxQaRoot 'server.json'
@{start=@{matchId=$fxQaMatch;players=@('fx-seat-a','fx-seat-b')};tokens=$fxQaTokens;port=$fxQaPort;readyPath=$fxQaReady;maxLifetimeSeconds=60;qaTraining=$true;qaEquipped=$Equipped.IsPresent} | ConvertTo-Json -Depth 4 | Set-Content $fxQaServerDoc
$fxQaProcesses=@()
try {
    $fxQaProcesses+=Start-Process -FilePath $fxQaExe -ArgumentList @('-batchmode','-nographics','-pokechess-server',('"' + $fxQaServerDoc + '"'),'-logFile',('"' + (Join-Path $fxQaRoot 'server.log') + '"')) -WindowStyle Hidden -PassThru
    $fxQaDeadline=(Get-Date).AddSeconds(25)
    while (!(Test-Path $fxQaReady)) {
        if ($fxQaProcesses[0].HasExited -or (Get-Date) -gt $fxQaDeadline) { throw 'Local server did not become ready.' }
        Start-Sleep -Milliseconds 200
    }
    for ($fxQaSeat=0;$fxQaSeat -lt 2;$fxQaSeat++) {
        $fxQaName=@('fx-seat-a','fx-seat-b')[$fxQaSeat]
        $fxQaConfig=Join-Path $fxQaRoot "$fxQaName.json"
        @{playerId=$fxQaName;token=$fxQaTokens[$fxQaSeat];matchId=$fxQaMatch;port=$fxQaPort;output=(Join-Path $fxQaRoot "$fxQaName-result.json");qaTraining=$true;qaEquipped=$Equipped.IsPresent;recipient=($fxQaSeat -eq 0)} | ConvertTo-Json | Set-Content $fxQaConfig
        $fxQaProcesses+=Start-Process -FilePath $fxQaExe -ArgumentList @('-screen-width','960','-screen-height','540','-screen-fullscreen','0','-pokechess-connection-probe',('"' + $fxQaConfig + '"'),'-logFile',('"' + (Join-Path $fxQaRoot "$fxQaName.log") + '"')) -WindowStyle Hidden -PassThru
    }
    $fxQaDeadline=(Get-Date).AddSeconds(50)
    while ((!$fxQaProcesses[1].HasExited -or !$fxQaProcesses[2].HasExited) -and (Get-Date) -lt $fxQaDeadline) { Start-Sleep -Milliseconds 250 }
    foreach($fxQaName in @('fx-seat-a','fx-seat-b')) {
        $fxQaReport=Get-Content -LiteralPath (Join-Path $fxQaRoot "$fxQaName-result.json") -ErrorAction SilentlyContinue
        Write-Output "$fxQaName $fxQaReport"
    }
} finally {
    foreach($fxQaProcess in $fxQaProcesses) { if (!$fxQaProcess.HasExited) { Stop-Process -Id $fxQaProcess.Id } }
    foreach($fxQaFile in @('server.ready','server.json','fx-seat-a.json','fx-seat-b.json')) {
        Remove-Item -LiteralPath (Join-Path $fxQaRoot $fxQaFile) -ErrorAction SilentlyContinue
    }
}

