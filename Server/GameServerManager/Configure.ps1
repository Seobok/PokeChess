param(
    [Parameter(Mandatory=$true)][guid]$EnvironmentId,
    [string[]]$AllowedStarters=@(),
    [bool]$AllowAnyRoomHost=$true,
    [string]$ProjectId='0b5ee0cc-e363-4a58-b58c-d79ab10fa31e',
    [switch]$EnableClient
)
$ErrorActionPreference='Stop'
if($EnvironmentId -eq [guid]::Empty){throw 'A real Unity environment ID is required.'}
if((!$AllowAnyRoomHost -and !$AllowedStarters.Count) -or ($AllowedStarters|Where-Object {$_ -notmatch '^[A-Za-z0-9_-]{1,128}$'})){throw 'Set actual allowed UGS player IDs or allow verified room hosts.'}
$managerRoot=Join-Path $env:LOCALAPPDATA 'PokeChess/GameServerManager'
New-Item -ItemType Directory -Force $managerRoot | Out-Null
# Private certificates and launch manifests are accessible only by this Windows user and SYSTEM.
$acl=Get-Acl -LiteralPath $managerRoot
$acl.SetAccessRuleProtection($true,$false)
$identity=[System.Security.Principal.WindowsIdentity]::GetCurrent().User
$acl.AddAccessRule([System.Security.AccessControl.FileSystemAccessRule]::new($identity,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
$acl.AddAccessRule([System.Security.AccessControl.FileSystemAccessRule]::new([System.Security.Principal.SecurityIdentifier]::new('S-1-5-18'),'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
Set-Acl -LiteralPath $managerRoot -AclObject $acl
$certPath=Join-Path $managerRoot 'server.pem'
$keyPath=Join-Path $managerRoot 'server.key'
$pfxPath=Join-Path $managerRoot 'server.pfx'
if(!(Test-Path -LiteralPath $pfxPath)){
    $rsa=[System.Security.Cryptography.RSA]::Create(2048)
    $request=[System.Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=175.197.85.70',$rsa,[System.Security.Cryptography.HashAlgorithmName]::SHA256,[System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $san=[System.Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
    $san.AddIpAddress([System.Net.IPAddress]::Parse('175.197.85.70'))
    $request.CertificateExtensions.Add($san.Build())
    $request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($true,$false,0,$true))
    $request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new([System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature -bor [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyEncipherment -bor [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyCertSign,$true))
    $cert=$request.CreateSelfSigned([DateTimeOffset]::UtcNow.AddMinutes(-5),[DateTimeOffset]::UtcNow.AddDays(90))
    [IO.File]::WriteAllText($certPath,$cert.ExportCertificatePem())
    [IO.File]::WriteAllText($keyPath,$rsa.ExportPkcs8PrivateKeyPem())
    [IO.File]::WriteAllBytes($pfxPath,$cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx))
    $cert.Dispose();$rsa.Dispose()
}
$certificate=[System.Security.Cryptography.X509Certificates.X509Certificate2]::new($pfxPath)
if($certificate.NotAfter -lt (Get-Date).AddDays(1)){throw 'Certificate expired or expiring; regenerate and redistribute the client pin.'}
$fingerprint=[Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($certificate.RawData))
$settings=@{
    Manager=@{ProjectId=$ProjectId;EnvironmentId=$EnvironmentId.ToString();GameVersion='1.0';RuleVersion='pokechess-alpha-v8-synergy-v12';Executable=(Join-Path $env:LOCALAPPDATA 'PokeChess/LocalServers/Build/PokeChessServer.exe');DataDirectory=(Join-Path $managerRoot 'matches');AdvertisedAddress='175.197.85.70';ListenAddress='0.0.0.0';ServerCertificatePath=$certPath;ServerPrivateKeyPath=$keyPath;FirstPort=17777;PortCount=4;MaxServers=2;AllowAnyRoomHost=$AllowAnyRoomHost;AllowedStarters=@($AllowedStarters)}
    Kestrel=@{Endpoints=@{Https=@{Url='https://0.0.0.0:18443';Certificate=@{Path=$pfxPath}}}}
    Logging=@{LogLevel=@{Default='Warning';'Microsoft.AspNetCore'='Warning'}}
}
$settings|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $managerRoot 'appsettings.json') -Encoding utf8
$public=@{apiUrl='https://175.197.85.70:18443';serverCommonName='175.197.85.70';caCertificate=[IO.File]::ReadAllText($certPath);apiCertificateSha256=$fingerprint}
$public|ConvertTo-Json -Depth 3|Set-Content -LiteralPath (Join-Path $managerRoot 'RemoteServerSettings.json') -Encoding utf8
if($EnableClient){
    $clientPath=Join-Path $PSScriptRoot '../../Assets/_Project/Resources/RemoteServerSettings.json'
    $public|ConvertTo-Json -Depth 3|Set-Content -LiteralPath $clientPath -Encoding utf8
}
$certificate.Dispose()
Write-Output "Configured $managerRoot. Private keys stay here; only RemoteServerSettings.json is distributable."
