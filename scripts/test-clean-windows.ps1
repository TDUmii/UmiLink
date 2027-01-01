#requires -Version 7.2
# Manual release acceptance test. Never install, start or remove a copy on a developer's desktop.
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
if(!$IsWindows -or $env:UMI_CI_RUNNER -ne 'github-hosted' -or $env:GITHUB_REPOSITORY -cne 'TDUmii/UmiLink' -or
   $env:GITHUB_REF -ne 'refs/heads/main' -or $env:GITHUB_EVENT_NAME -ne 'workflow_dispatch'){
    throw 'Only run this check on a disposable GitHub-hosted Windows runner.'
}
$root=Split-Path -Parent $PSScriptRoot
$version=(Get-Content -LiteralPath "$root/package.json" -Raw|ConvertFrom-Json).version
if($version -cnotmatch '^[1-9]\d{0,2}\.\d{1,2}\.\d{1,2}$'){throw 'Invalid version'}
$profileDir=Join-Path ([Environment]::GetFolderPath('UserProfile')) '.umilink'
$install=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\Umi Link'
$uninstall='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\UmiLink.Desktop_is1'
foreach($path in $profileDir,$install,$uninstall,"$HOME\.umilink-signing","$HOME\.cockpit_tools"){
    if(Test-Path -LiteralPath $path){throw 'Expected a clean Windows profile.'}
}
if(Get-Process -Name UmiLink -ErrorAction SilentlyContinue){throw 'Umi Link was already running'}
$downloads=New-Item -ItemType Directory -Path "$root/dist/public"
foreach($file in 'UmiLink.update.json','SHA256SUMS.txt','UmiLink.apk','UmiLink-Windows-x64.zip','UmiLink-Setup-x64.exe'){
    Invoke-WebRequest -Uri "https://github.com/TDUmii/UmiLink/releases/download/v$version/$file" -OutFile (Join-Path $downloads $file) -MaximumRetryCount 2 -TimeoutSec 120
}
& "$PSScriptRoot/sign-update.ps1" -VerifyOnly
$archive=[IO.Compression.ZipFile]::OpenRead((Join-Path $downloads 'UmiLink-Windows-x64.zip'))
try {
    $installer=Join-Path $downloads 'UmiLink-Setup-x64.exe'
    $setup=Start-Process -FilePath $installer -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/NOCLOSEAPPLICATIONS' -WindowStyle Hidden -Wait -PassThru
    if($setup.ExitCode -or (Test-Path -LiteralPath $profileDir)){throw 'The installer failed or seeded personal state.'}
    $reg=Get-ItemProperty -LiteralPath $uninstall
    if($reg.DisplayVersion -ne $version -or $reg.InstallLocation.TrimEnd('\') -ne $install){throw 'Expected a per-user installation'}
    $expected=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach($entry in $archive.Entries){
        $file=Join-Path $install $entry.FullName.Substring(9)
        $stream=$entry.Open()
        try{$digest=(Get-FileHash -InputStream $stream).Hash}finally{$stream.Dispose()}
        if(!$expected.Add([IO.Path]::GetFullPath($file)) -or (Get-FileHash -LiteralPath $file).Hash -ne $digest){throw 'An installed file differs from the published ZIP.'}
    }
    foreach($file in Get-ChildItem -LiteralPath $install -File -Recurse -Force){
        if(!$expected.Contains($file.FullName) -and $file.FullName -notmatch '\\Uninstall\\unins\d+\.(?:dat|exe|msg)$'){throw 'Unexpected installed file.'}
    }
    "Clean per-user setup and all $($expected.Count) installed file hashes verified."
}finally{$archive.Dispose()}
function Test-UmiWebViewRuntime {
    foreach($folder in @(${env:ProgramFiles(x86)},$env:ProgramFiles,$env:LOCALAPPDATA)){
        if($folder -and (Get-ChildItem -Path "$folder\Microsoft\EdgeWebView\Application\*\msedgewebview2.exe" -File -ErrorAction SilentlyContinue)){return $true}
    }
    return $false
}
if(!(Test-UmiWebViewRuntime)){
    $bootstrap=Join-Path $env:RUNNER_TEMP 'MicrosoftEdgeWebview2Setup.exe'
    Invoke-WebRequest -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $bootstrap -TimeoutSec 90
    $sig=Get-AuthenticodeSignature -LiteralPath $bootstrap
    if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation(?:,|$)'){throw 'Unverified WebView2 installer.'}
    $web=Start-Process -FilePath $bootstrap -ArgumentList '/silent','/install' -WindowStyle Hidden -Wait -PassThru
    if($web.ExitCode -or !(Test-UmiWebViewRuntime)){throw 'Missing WebView2 Runtime.'}
    'Installed the Microsoft-signed WebView2 prerequisite in this disposable VM.'
}
# Keep the runner independent of any profile a CI image might provide.
$env:CODEX_HOME=Join-Path $env:RUNNER_TEMP 'clean-codex-home'
[void](New-Item -ItemType Directory -Path $env:CODEX_HOME)
foreach($variable in 'OPENAI_API_KEY','CODEX_API_KEY','OPENAI_BASE_URL'){[Environment]::SetEnvironmentVariable($variable,$null,'Process')}
function Read-UmiTestPrefs {
    $bytes=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes("$profileDir\prefs.dat"),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
    try{[Text.Encoding]::UTF8.GetString($bytes)|ConvertFrom-Json}finally{[Array]::Clear($bytes)}
}
$exe=Join-Path $install 'UmiLink.exe'
$app=Start-Process -FilePath $exe -ArgumentList '--show' -WorkingDirectory $install -WindowStyle Hidden -PassThru
try{
    $ready=$false
    for($i=0;$i -lt 70;$i++){
        Start-Sleep -Milliseconds 700
        $app.Refresh()
        if($app.HasExited){throw 'Umi Link exited during first run.'}
        if(!(Test-Path -LiteralPath "$profileDir\identity.dat") -or !(Test-Path -LiteralPath "$profileDir\WebView")){continue}
        $renderer=Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe'"|Where-Object {
            $_.CommandLine -like "*$profileDir\WebView*" -and $_.CommandLine -like '*--type=renderer*'
        }|Select-Object -First 1
        if($renderer -and $app.MainWindowHandle -ne 0 -and $app.Responding){$ready=$true;break}
    }
    if(!$ready -or $app.MainModule.FileVersionInfo.ProductVersion -ne $version){throw 'Expected the installed Windows window and WebView2 renderer.'}
    $prefs=Read-UmiTestPrefs
    if($null -eq $prefs.paired -or $null -eq $prefs.own -or $prefs.paired.Count -ne 0 -or $prefs.own.Count -ne 0 -or $prefs.internet -or $prefs.fixedHost -or $prefs.library -or $prefs.desktopFirst -or
       $prefs.folders.Count -ne 1 -or $prefs.folders[0].write -or $prefs.folders[0].path -ne "$profileDir\Workspace" -or
       !(Test-Path -LiteralPath "$profileDir\Workspace" -PathType Container) -or (Get-ChildItem -LiteralPath "$profileDir\Workspace" -Force)){
        throw 'Unexpected first-run preferences, permissions or shared files.'
    }
    if((Test-Path -LiteralPath "$profileDir\yoga-book.dat") -or (Test-Path -LiteralPath "$profileDir\tunnel") -or
       (Test-Path -LiteralPath "$env:CODEX_HOME\auth.json")){throw 'Unexpected account or remote device state.'}
    $active=Get-NetTCPConnection -State Listen -LocalPort 42761 -OwningProcess $app.Id -ErrorAction SilentlyContinue
    if(!$active -or $active.LocalAddress -ne '127.0.0.1'){throw 'Expected a working local USB listener.'}
    'Fresh encrypted profile verified. No saved accounts, devices, prior folders or Internet grants.'
    "CLEAN_INSTALL_OK version=$version window=ready webview=ready local_listener=ready"
}finally{
    if(!$app.HasExited -and $app.Path -eq $exe){$app.Kill($true);[void]$app.WaitForExit(10000)}
}
