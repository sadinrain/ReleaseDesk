param([string]$Folder='dist')
$ErrorActionPreference='Stop'
$rsa=[Security.Cryptography.RSA]::Create()
try{
    $rsa.ImportFromPem((Get-Content "$PSScriptRoot/../src/UpdatePublicKey.txt" -Raw))
    $bin=[IO.File]::ReadAllBytes((Resolve-Path "$Folder/ReleaseDesk.exe"))
    $sig=[IO.File]::ReadAllBytes((Resolve-Path "$Folder/ReleaseDesk.exe.sig"))
    if(!$rsa.VerifyData($bin,$sig,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)){throw 'Invalid signature'}
    Write-Host 'Verified ReleaseDesk.exe'
}finally{$rsa.Dispose()}
