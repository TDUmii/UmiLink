[CmdletBinding()]
param([string]$Sdk,[string]$Jdk,[switch]$PackageOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$localSdk=Join-Path $root '.local\dotnet10'
if(Test-Path -LiteralPath "$localSdk\dotnet.exe"){
    $env:DOTNET_ROOT=$localSdk
    $env:Path="$localSdk;$env:Path"
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
function Invoke-UmiTool([string]$Name,[string[]]$Arguments){
    if(Get-Command rtk -ErrorAction SilentlyContinue){& rtk $Name @Arguments}
    else{& $Name @Arguments}
    if($LASTEXITCODE -ne 0){throw "Failed $Name $Arguments"}
}
$version=(Get-Content package.json -Raw | ConvertFrom-Json).version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
$hostVersion=([xml](Get-Content host\UmiLink.csproj -Raw)).Project.PropertyGroup.Version
$androidManifest=([xml](Get-Content android\AndroidManifest.xml -Raw)).manifest
$androidVersion=$androidManifest.versionName
$parts=$version.Split('.')
if([int]$androidManifest.versionCode -ne ([int]$parts[0]*10000+[int]$parts[1]*100+[int]$parts[2])){throw 'Android versionCode mismatch'}
if($hostVersion -ne $version -or $androidVersion -ne $version){throw 'Version mismatch'}
if(!$PackageOnly){
    Invoke-UmiTool cargo @('test','--release','--locked','--manifest-path','native/Cargo.toml')
    Invoke-UmiTool cargo @('build','--release','--locked','--manifest-path','native/Cargo.toml')
    if(!(Test-Path -LiteralPath 'native/target/release/umi_sensors.dll')){throw 'Missing x64 Windows sensor library'}
    Invoke-UmiTool npm @('run','build')
    & .\scripts\android.ps1 -Sdk $Sdk -Jdk $Jdk
    $apkHash=(Get-FileHash -LiteralPath 'dist/UmiLink.apk' -Algorithm SHA256).Hash
    Invoke-UmiTool dotnet @('restore','tests/UmiLink.Tests.csproj','--locked-mode','--nologo')
    Invoke-UmiTool dotnet @('test','tests/UmiLink.Tests.csproj','-c','Release','--no-restore','--nologo')
    Invoke-UmiTool npm @('test')
    Invoke-UmiTool dotnet @('publish','host/UmiLink.csproj','-c','Release','-r','win-x64','--self-contained','true',
        '-p:PublishSingleFile=true','-p:IncludeNativeLibrariesForSelfExtract=true','-p:EnableCompressionInSingleFile=true',
        '-p:DebugType=None','-p:DebugSymbols=false','-p:RestoreLockedMode=true',"-p:UmiAndroidSha256=$apkHash",'-o','.local/publish','--nologo')
    if(Test-Path -LiteralPath '.local/publish/umi_sensors.dll'){throw 'Sensor DLL was not bundled'}
    $apkHash |Set-Content -LiteralPath '.local/publish/app.digest' -Encoding ascii
}
if((Get-Content -LiteralPath '.local/publish/app.digest' -Raw).Trim() -ne (Get-FileHash -LiteralPath 'dist/UmiLink.apk' -Algorithm SHA256).Hash){throw 'APK/Windows pairing mismatch'}
if((Get-Item -LiteralPath '.local/publish/UmiLink.exe').VersionInfo.ProductVersion -ne $version){throw 'Wrong Windows build version'}
$stage=Join-Path $root ".local\bundle-$([Guid]::NewGuid().ToString('N'))"
$pkg=Join-Path $stage 'Umi Link'
$legal=Join-Path $pkg 'Notices'
New-Item -ItemType Directory -Path "$legal\dotnet","$legal\WebView2","$pkg\docs","$pkg\docs\preview","$root\dist" -Force |Out-Null
Copy-Item -LiteralPath .local\publish\UmiLink.exe,dist\UmiLink.apk,README.md,CHANGELOG.md,THIRD-PARTY.md,SECURITY.md -Destination $pkg
Copy-Item -LiteralPath art\umi.ico -Destination "$pkg\UmiLink.ico"
Copy-Item -LiteralPath docs\HUONG-DAN.md,docs\KIEM-THU.md -Destination "$pkg\docs"
Copy-Item -LiteralPath docs\preview\android.png,docs\preview\android-reader.png,docs\preview\android-schedule.png,docs\preview\android-drawer.png,docs\preview\android-activity.png,docs\preview\android-command.png,docs\preview\android-modes.png,docs\preview\android-reply.png,docs\preview\android-request.png,docs\preview\android-connection.png,docs\preview\android-power.png,docs\preview\windows.png,docs\preview\windows-devices.png,docs\preview\windows-internet.png -Destination "$pkg\docs\preview"
Copy-Item -LiteralPath docs\preview\android-connect.png,docs\preview\android-pair.png,docs\preview\android-security.png,docs\preview\android-storage.png,docs\preview\android-updates.png,docs\preview\windows-android.png,docs\preview\windows-pair.png,docs\preview\windows-qr.png,docs\preview\windows-updates.png -Destination "$pkg\docs\preview"
Copy-Item -LiteralPath docs\preview\android-computers.png,docs\preview\android-pins.png,docs\preview\android-budget.png,docs\preview\android-media.png,docs\preview\android-manage.png,docs\preview\windows-available.png -Destination "$pkg\docs\preview"
Copy-Item -LiteralPath docs\preview\windows-monitor.png,docs\preview\windows-remote-guide.png,docs\preview\android-monitor.png,docs\preview\android-monitor-wide.png,docs\preview\android-monitor-wave.png,docs\preview\android-monitor-type.png,docs\preview\android-monitor-clock.png,docs\preview\android-monitor-led.png -Destination "$pkg\docs\preview"
Copy-Item -LiteralPath docs\preview\android-monitor-settings.png,docs\preview\android-monitor-grid.png,docs\preview\windows-remote-ready.png -Destination "$pkg\docs\preview"
Copy-Item -LiteralPath docs\preview\android-yoga.png,docs\preview\android-yoga-sleep.png -Destination "$pkg\docs\preview"
Copy-Item -LiteralPath docs\preview\android-slash.png,docs\preview\android-mentions.png,docs\preview\android-finished.png -Destination "$pkg\docs\preview"
Copy-Item -LiteralPath www\notices.txt -Destination "$legal\interface.txt"
New-Item -ItemType Directory -Path "$pkg\android" -Force | Out-Null
Copy-Item -LiteralPath android\NOTICES.txt -Destination "$pkg\android\NOTICES.txt"
Copy-Item -LiteralPath node_modules\playwright\LICENSE -Destination "$legal\Apache-2.0.txt"
$assets=Get-Content host\obj\project.assets.json -Raw |ConvertFrom-Json -AsHashtable
$packages=$assets.packageFolders.Keys |Select-Object -First 1
$runtime=$assets.project.frameworks.Values.downloadDependencies | Where-Object name -EQ 'Microsoft.NETCore.App.Runtime.win-x64' | Select-Object -First 1
if(!$runtime -or $runtime.version -notmatch '\[([0-9.]+),'){throw 'Missing .NET license source'}
$mit=Get-Content -LiteralPath (Join-Path $packages "microsoft.netcore.app.runtime.win-x64\$($Matches[1])\LICENSE.TXT") -Raw
$license=$mit.Substring($mit.IndexOf('Permission is hereby granted'))
$index=@("Umi Link $version · Windows dependencies","")
foreach($kv in $assets.libraries.GetEnumerator()){
    $l=$kv.Value
    $where=Join-Path $packages $l.path
    if($kv.Key -like 'Microsoft.NET.ILLink.Tasks/*'){continue}
    $spec=Get-ChildItem $where -File -Filter *.nuspec |Select-Object -First 1
    if(!$spec){throw "Missing NuGet package $($kv.Key)"}
    $meta=([xml](Get-Content $spec.FullName -Raw)).package.metadata
    $index+=@($kv.Key,"$($meta.authors) $($meta.copyright)","$($meta.license.'#text')","https://www.nuget.org/packages/$($kv.Key)")
    if($meta.license.'#text' -eq 'MIT' -and !(Test-Path "$where\LICENSE.TXT")){$index+=$license}
    $index+=""
    $target=if($kv.Key -like 'Microsoft.Web.WebView2/*'){"$legal\WebView2"}else{"$legal\dotnet\$($meta.id)"}
    foreach($file in Get-ChildItem $where -File|Where-Object Name -Match '^(LICENSE|NOTICE|THIRD-PARTY-NOTICES)(\.txt|\.md)?$'){
        New-Item -Path $target -ItemType Directory -Force|Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target
    }
}
foreach($framework in $assets.project.frameworks.Values){
    foreach($dep in $framework.downloadDependencies){
        if($dep.name -notin @('Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64','Microsoft.Windows.SDK.NET.Ref')){continue}
        if($dep.version -notmatch '\[([0-9.]+),'){continue}
        $n=$dep.name;$v=$Matches[1];$index+=@("$n $v","https://www.nuget.org/packages/$n/$v",'')
        $target="$legal\dotnet\$n"
        foreach($file in Get-ChildItem "$packages\$n\$v" -File|Where-Object Name -Match '^(LICENSE|NOTICE|THIRD-PARTY-NOTICES)(\.txt|\.md)?$'){
            New-Item -Path $target -ItemType Directory -Force|Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $target
        }
    }
}
$index | Set-Content -LiteralPath "$legal\dependencies.txt" -Encoding utf8
$files=Get-ChildItem -LiteralPath $pkg -Recurse -File
if($files.Where({$_.Name -match '\.(dat|key|json|log|sqlite|p12|dpapi|pfx|dmp|pdb)$' -or $_.Name -match '^(adb|scrcpy|codex|Harness)\.exe$'}).Count){throw 'Unexpected file in package'}
$zip=Join-Path $root "dist\UmiLink-$version-windows-x64.zip"
$apk=Join-Path $root "dist\UmiLink-$version-android.apk"
Copy-Item -LiteralPath "$pkg\UmiLink.apk" -Destination $apk -Force
$pending="$stage\UmiLink.zip"
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage+'\Umi Link',$pending,[IO.Compression.CompressionLevel]::Fastest,$true)
Copy-Item -LiteralPath $pending -Destination $zip -Force
& "$PSScriptRoot\check-distribution.ps1" -Archive $zip -Android $apk
& "$PSScriptRoot\build-setup.ps1" -PackageRoot $pkg
$setup=Join-Path $root "dist\UmiLink-$version-Setup-x64.exe"
$sum=Join-Path $root 'dist\SHA256SUMS.txt'
@($setup,$zip,$apk)| ForEach-Object { ((Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_)) } |Set-Content -LiteralPath $sum -Encoding ascii
[IO.Compression.ZipFile]::ExtractToDirectory($zip,"$stage\verify")
foreach($file in $files){
    $name=$file.FullName.Substring($pkg.Length+1)
    if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath "$stage\verify\Umi Link\$name").Hash){throw "ZIP mismatch $name"}
}
$pkg|Set-Content -LiteralPath '.local\last-package.txt' -Encoding utf8
"Verified $($files.Count) files after extraction."
Get-Content $sum
