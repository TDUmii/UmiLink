#requires -Version 7.2
[CmdletBinding()]
param([switch]$Initialize,[switch]$VerifyOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$keys=Join-Path $HOME '.umilink-signing'
$protectedFile=Join-Path $keys 'official-release-v1.dpapi'
$publicFile=Join-Path $root 'art\update-public.txt'
$curve=[System.Security.Cryptography.ECCurve+NamedCurves]::nistP256
$signer=[System.Security.Cryptography.ECDsa]::Create($curve)
$sha=[System.Security.Cryptography.HashAlgorithmName]::SHA256
$format=[System.Security.Cryptography.DSASignatureFormat]::Rfc3279DerSequence
$scope=[System.Security.Cryptography.DataProtectionScope]::CurrentUser
function Get-UmiAsset([string]$Path) {
    $file=Get-Item -LiteralPath $Path -ErrorAction Stop
    if(!$file.Length -or $file.LinkType){throw 'Invalid asset'}
    [ordered]@{size=$file.Length;sha256=(Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()}
}
try{
    if($Initialize){
        if($VerifyOnly -or (Test-Path -LiteralPath $publicFile) -or (Test-Path -LiteralPath $protectedFile)){
            throw 'Refusing to replace an existing release identity.'
        }
        New-Item -ItemType Directory -Path $keys -Force|Out-Null
        $plain=$signer.ExportPkcs8PrivateKey()
        try{[IO.File]::WriteAllBytes($protectedFile,[Security.Cryptography.ProtectedData]::Protect($plain,$null,$scope))}
        finally{[Array]::Clear($plain,0,$plain.Length)}
        [IO.File]::WriteAllText($publicFile,[Convert]::ToBase64String($signer.ExportSubjectPublicKeyInfo()),[Text.Encoding]::ASCII)
        'Created the public update key. The signing key is protected outside the project.'
        return
    }
    $pinned=[IO.File]::ReadAllText($publicFile).Trim()
    $used=0
    if($VerifyOnly){
        $signer.ImportSubjectPublicKeyInfo([Convert]::FromBase64String($pinned),[ref]$used)
    }else{
        $plain=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($protectedFile),$null,$scope)
        try{$signer.ImportPkcs8PrivateKey($plain,[ref]$used)}
        finally{[Array]::Clear($plain,0,$plain.Length)}
        if([Convert]::ToBase64String($signer.ExportSubjectPublicKeyInfo()) -cne $pinned){throw 'Signing identity mismatch'}
    }
    $version=([IO.File]::ReadAllText("$root\package.json") | ConvertFrom-Json).version
    if($version -cnotmatch '^([1-9]\d{0,2})\.(0|[1-9]\d?)\.(0|[1-9]\d?)$'){throw 'Invalid version'}
    $code=([int]$Matches[1]*10000+[int]$Matches[2]*100+[int]$Matches[3])
    $manifest=([xml]([IO.File]::ReadAllText("$root\android\AndroidManifest.xml"))).manifest
    if($manifest.versionCode -ne "$code" -or $manifest.versionName -ne $version){throw 'Android version mismatch'}
    $out=Join-Path $root 'dist\public'
    $setup=Join-Path $out 'UmiLink-Setup-x64.exe'
    $zip=Join-Path $out 'UmiLink-Windows-x64.zip'
    $apk=Join-Path $out 'UmiLink.apk'
    $meta=Join-Path $out 'UmiLink.update.json'
    if(!$VerifyOnly){
        $proof=Get-Content -LiteralPath "$root\.local\apk\identity.json" -Raw |ConvertFrom-Json
        if($proof.signer -ne 'baa3e4b042cf300e4b30353c72d04a26427dac0d4eb9d7db2f8b069e4d37ea08' -or
            $proof.sha256 -ne (Get-UmiAsset "$root\dist\UmiLink-$version-android.apk").sha256){throw 'APK signer or file mismatch'}
        New-Item -ItemType Directory -Path $out -Force|Out-Null
        Copy-Item -LiteralPath "$root\dist\UmiLink-$version-Setup-x64.exe" -Destination $setup -Force
        Copy-Item -LiteralPath "$root\dist\UmiLink-$version-windows-x64.zip" -Destination $zip -Force
        Copy-Item -LiteralPath "$root\dist\UmiLink-$version-android.apk" -Destination $apk -Force
    }
    & "$PSScriptRoot\check-distribution.ps1" -Archive $zip -Android $apk
    $body=[ordered]@{schema=1;version=$version;code=$code;windows=(Get-UmiAsset $zip);android=(Get-UmiAsset $apk);setup=(Get-UmiAsset $setup)}
    $bytes=[Text.Encoding]::UTF8.GetBytes(($body|ConvertTo-Json -Compress))
    if(!$VerifyOnly){
        $envelope=[ordered]@{body=[Convert]::ToBase64String($bytes);signature=[Convert]::ToBase64String($signer.SignData($bytes,$sha,$format))}
        [IO.File]::WriteAllText($meta,($envelope|ConvertTo-Json -Compress),[Text.Encoding]::ASCII)
    }
    $signed=[IO.File]::ReadAllText($meta)|ConvertFrom-Json
    if([Convert]::ToBase64String($bytes) -cne $signed.body -or !$signer.VerifyData($bytes,[Convert]::FromBase64String($signed.signature),$sha,$format)){
        throw 'Invalid signature or artifact mismatch'
    }
    $sums=@($setup,$zip,$apk,$meta)|ForEach-Object { (Get-UmiAsset $_).sha256+'  '+[IO.Path]::GetFileName($_) }
    $sumFile=Join-Path $out 'SHA256SUMS.txt'
    if(!$VerifyOnly){$sums|Set-Content -LiteralPath $sumFile -Encoding ascii}
    if(Compare-Object -ReferenceObject $sums -DifferenceObject @(Get-Content -LiteralPath $sumFile)){throw 'Checksum file mismatch'}
    "Verified release signature and all three artifacts for $version"
    $sums
}finally{if($null -ne $signer){$signer.Dispose()}}
