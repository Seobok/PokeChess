# Run from an elevated PowerShell on the server PC after checking router forwarding.
$ErrorActionPreference='Stop'
if(!(Get-NetFirewallRule -Name 'PokeChess-Manager-HTTPS' -ErrorAction SilentlyContinue)){
    New-NetFirewallRule -Name 'PokeChess-Manager-HTTPS' -DisplayName 'PokeChess Manager HTTPS' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 18443 -Profile Private,Public -LocalAddress 192.168.0.10 -Program (Join-Path $env:LOCALAPPDATA 'PokeChess/Dotnet/dotnet.exe')
}
if(!(Get-NetFirewallRule -Name 'PokeChess-Games-DTLS' -ErrorAction SilentlyContinue)){
    New-NetFirewallRule -Name 'PokeChess-Games-DTLS' -DisplayName 'PokeChess Games DTLS' -Direction Inbound -Action Allow -Protocol UDP -LocalPort '17777-17780' -Program (Join-Path $env:LOCALAPPDATA 'PokeChess/LocalServers/Build/PokeChessServer.exe') -Profile Private,Public -LocalAddress 192.168.0.10
}
