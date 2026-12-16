$ErrorActionPreference="Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)
$version=([xml](Get-Content src/ReleaseDesk.csproj -Raw)).Project.PropertyGroup.Version
$files=@("dist/ReleaseDesk-$version-win-x64.zip","dist/ReleaseDesk.exe")
if(!$env:RELEASE_SIGNING_KEY){throw "Missing signing key"}
if($env:RELEASE_SIGNING_KEY){
    $key=[Convert]::FromBase64String($env:RELEASE_SIGNING_KEY)
    $rsa=[Security.Cryptography.RSA]::Create()
    try{
        $read=0
        $rsa.ImportPkcs8PrivateKey($key,[ref]$read)
        $sig=$rsa.SignData([IO.File]::ReadAllBytes((Resolve-Path dist/ReleaseDesk.exe)),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        [IO.File]::WriteAllBytes((Join-Path $PWD 'dist/ReleaseDesk.exe.sig'),$sig)
    }finally{[array]::Clear($key,0,$key.Length);$rsa.Dispose()}
    & "$PSScriptRoot/verify.ps1" -Folder dist
    $files+='dist/ReleaseDesk.exe.sig'
}
$files | ForEach-Object { $f=Get-FileHash -LiteralPath $_ -Algorithm SHA256; $f.Hash.ToLowerInvariant()+'  '+(Split-Path -Leaf $f.Path) } | Set-Content dist/SHA256SUMS.txt -Encoding ascii

