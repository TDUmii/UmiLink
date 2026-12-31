[CmdletBinding()]
param([string]$Sdk, [string]$Jdk, [switch]$CompileOnly, [switch]$Install)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
if(!$Sdk){$Sdk=if($env:ANDROID_SDK_ROOT){$env:ANDROID_SDK_ROOT}else{Join-Path $root '.local\android'}}
if(!$Jdk){$Jdk=if(Test-Path 'C:\Program Files\Java\jdk-17\bin\javac.exe'){'C:\Program Files\Java\jdk-17'}else{$env:JAVA_HOME}}
$platform=if(Test-Path "$Sdk\platforms\android-35\android.jar"){"$Sdk\platforms\android-35\android.jar"}else{"$Sdk\android-35\android.jar"}
$bt=if(Test-Path "$Sdk\build-tools\35.0.0\aapt2.exe"){"$Sdk\build-tools\35.0.0"}else{"$Sdk\android-15"}
if(!(Test-Path $platform) -or !(Test-Path "$bt\aapt2.exe") -or !(Test-Path "$Jdk\bin\javac.exe")){throw 'Cần JDK 17, Android SDK Platform 35 và Build Tools 35.0.0.'}
function Invoke-AndroidBuildTool([string]$Executable,[string[]]$Arguments){
    & $Executable @Arguments
    if($LASTEXITCODE -ne 0){throw "Failed $Executable ($LASTEXITCODE)"}
}
$jarCache=Join-Path $root '.local\remote'
New-Item -ItemType Directory -Force -Path $jarCache | Out-Null
$deps=[ordered]@{
    'org/java-websocket/Java-WebSocket/1.6.1/Java-WebSocket-1.6.1.jar'='4AD9FF6BB4D6910488A71B08D2A02545852AC327C37A38844F525F9E0332B6D5'
    'org/slf4j/slf4j-api/2.0.17/slf4j-api-2.0.17.jar'='7B751D952061954D5ABFED7181C1F645D336091B679891591D63329C622EB832'
    'org/slf4j/slf4j-nop/2.0.17/slf4j-nop-2.0.17.jar'='3716F83649EC66161A2EDEFD4F49DF34D1DD1C51CDCF941996C6987260F0A829'
}
$libs=@(foreach($uri in $deps.Keys){
    $localJar=Join-Path $jarCache ([IO.Path]::GetFileName($uri))
    if(!(Test-Path -LiteralPath $localJar)){
        Invoke-WebRequest -Uri "https://repo.maven.apache.org/maven2/$uri" -OutFile $localJar
    }
    if((Get-FileHash -LiteralPath $localJar -Algorithm SHA256).Hash -ne $deps[$uri]){throw "Sai SHA-256 $uri"}
    $localJar
})
$working=Join-Path $root '.local\apk'
if (Test-Path -LiteralPath $working) {
    $resolved=(Resolve-Path -LiteralPath $working).Path
    if ($resolved -ne "$root\.local\apk" -or (Get-Item -LiteralPath $working).LinkType) {throw 'Invalid build path'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
New-Item -ItemType Directory -Path "$working\classes","$working\dex","$working\gen","$root\dist" -Force | Out-Null
$env:JAVA_HOME=$Jdk
$java="$Jdk\bin\java.exe"
$sources=@(Get-ChildItem -LiteralPath .\android\src -Recurse -Filter '*.java' | ForEach-Object {$_.FullName})
Invoke-AndroidBuildTool "$Jdk\bin\javac.exe" (@('-encoding','UTF-8','-source','8','-target','8','-Xlint:-options','-bootclasspath',"$bt\core-lambda-stubs.jar;$platform",'-classpath',($libs -join ';'),'-d',"$working\classes")+$sources)
if($CompileOnly){return}
if(!(Test-Path .\www\index.html)){throw 'Run npm run build first.'}
Invoke-AndroidBuildTool "$bt\aapt2.exe" @('compile','--dir',"$root\android\res",'-o',"$working\res.zip")
Invoke-AndroidBuildTool "$bt\aapt2.exe" @('link','-I',$platform,'--manifest',"$root\android\AndroidManifest.xml",'-A',"$root\www",'-o',"$working\base.apk","$working\res.zip")
Invoke-AndroidBuildTool "$Jdk\bin\jar.exe" @('cf',"$working\java.jar",'-C',"$working\classes",'.')
Invoke-AndroidBuildTool $java (@('-cp',"$bt\lib\d8.jar",'com.android.tools.r8.D8','--min-api','26','--release','--lib',$platform,'--output',"$working\dex","$working\java.jar")+$libs)
# Suppress transport-library diagnostics on the phone. Keep the provider
# descriptor out of WebView assets and copy it from the pinned NOP archive.
$provider='META-INF/services/org.slf4j.spi.SLF4JServiceProvider'
New-Item -ItemType Directory -Force -Path "$working\dex\META-INF\services" | Out-Null
$archive=[IO.Compression.ZipFile]::OpenRead((Join-Path $jarCache 'slf4j-nop-2.0.17.jar'))
try{
    [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry($provider),(Join-Path "$working\dex" $provider))
}finally{$archive.Dispose()}
Invoke-AndroidBuildTool "$Jdk\bin\jar.exe" @('uf',"$working\base.apk",'-C',"$working\dex",'classes.dex','-C',"$working\dex",$provider)
Invoke-AndroidBuildTool "$bt\zipalign.exe" @('-f','-p','4',"$working\base.apk","$working\aligned.apk")
$secrets=Join-Path $HOME '.umilink-signing'
New-Item -ItemType Directory -Path $secrets -Force | Out-Null
$store=Join-Path $secrets 'umi-android.p12'
$secret=Join-Path $secrets 'umi-android.dpapi'
if((Test-Path $secret) -and !(Test-Path $store)){throw 'Android signing identity is missing. Restore it before building.'}
if(!(Test-Path $secret)){
    if(Test-Path $store){throw 'Missing signing password. Recover the existing signing files first.'}
    $bytes=New-Object byte[] 32
    $rng=[System.Security.Cryptography.RandomNumberGenerator]::Create();$rng.GetBytes($bytes);$rng.Dispose()
    [System.IO.File]::WriteAllBytes($secret,[Security.Cryptography.ProtectedData]::Protect($bytes,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
}
try{
    $env:UMI_RELEASE_PASS=[Convert]::ToBase64String([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($secret),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
    if(!(Test-Path $store)){
        Invoke-AndroidBuildTool "$Jdk\bin\keytool.exe" @('-genkeypair','-alias','umi','-storetype','PKCS12','-keystore',$store,'-storepass:env','UMI_RELEASE_PASS','-keypass:env','UMI_RELEASE_PASS','-keyalg','RSA','-keysize','3072','-validity','10000','-dname','CN=Umi Link, O=Umi, C=VN')
    }
    Invoke-AndroidBuildTool $java @('-jar',"$bt\lib\apksigner.jar",'sign','--ks',$store,'--ks-key-alias','umi','--ks-pass','env:UMI_RELEASE_PASS','--v4-signing-enabled','false','--out',"$root\dist\UmiLink.apk","$working\aligned.apk")
} finally { Remove-Item Env:\UMI_RELEASE_PASS -ErrorAction SilentlyContinue }
Invoke-AndroidBuildTool $java @('-jar',"$bt\lib\apksigner.jar",'verify','--verbose',"$root\dist\UmiLink.apk")
Invoke-AndroidBuildTool "$bt\zipalign.exe" @('-c','-p','4',"$root\dist\UmiLink.apk")
$cert=& $java -jar "$bt\lib\apksigner.jar" verify --print-certs "$root\dist\UmiLink.apk"
if($LASTEXITCODE -ne 0 -or ($cert -join [Environment]::NewLine) -notmatch '(?m)^Signer #1 certificate SHA-256 digest: ([a-f0-9]{64})\s*$'){throw 'Missing APK signer'}
[ordered]@{signer=$Matches[1];sha256=(Get-FileHash -LiteralPath "$root\dist\UmiLink.apk" -Algorithm SHA256).Hash} |ConvertTo-Json| Set-Content -LiteralPath "$working\identity.json" -Encoding ascii
function Get-UmiInstallPhone([string]$Adb){
    # Windows omits the USB path from adb devices -l. Ignore wireless
    # transports and pin the selected cable for both install and launch.
    $present=@(Get-CimInstance -ClassName Win32_PnPEntity -Filter "Present=TRUE AND PNPDeviceID LIKE 'USB\\VID[_]%'" |
        ForEach-Object {$_.PNPDeviceID.Split('\')[-1]})
    $rows=@(& $Adb devices -l)
    if($LASTEXITCODE){throw 'Không đọc được danh sách thiết bị USB.'}
    $phones=@(foreach($line in $rows){
        if($line -notmatch '^([a-zA-Z0-9_.-]{4,80})\s+device\s+.*\btransport_id:([1-9][0-9]{0,17})\s*$'){continue}
        $id=$Matches[1];$transport=$Matches[2]
        if($id -notin $present -or $id -match '^emulator-|_adb-tls-|^unknown$' -or $line -match '\bmodel:Lenovo_YB1_X90F\b'){continue}
        [pscustomobject]@{Serial=$id;Transport=$transport}
    })
    if($phones.Count -ne 1){throw 'Cần đúng một điện thoại USB đã cấp phép. Yoga Book có thể tiếp tục cắm.'}
    $target=$phones[0]
    $model=& $Adb -t $target.Transport shell getprop ro.product.model
    if($LASTEXITCODE -or !$model -or $model.Trim() -eq 'Lenovo YB1-X90F'){throw 'Không xác định được điện thoại để cài.'}
    $serial=& $Adb -t $target.Transport get-serialno
    if($LASTEXITCODE -or $serial -cne $target.Serial){throw 'Kết nối điện thoại đã thay đổi.'}
    return $target
}
if($Install){
    $adb="$Sdk\platform-tools\adb.exe"
    $phone=Get-UmiInstallPhone $adb
    Invoke-AndroidBuildTool $adb @('-t',$phone.Transport,'install','-r',"$root\dist\UmiLink.apk")
    $serial=& $adb -t $phone.Transport get-serialno
    if($LASTEXITCODE -or $serial -cne $phone.Serial){throw 'Điện thoại đã ngắt kết nối sau khi cài.'}
    Invoke-AndroidBuildTool $adb @('-t',$phone.Transport,'shell','am','start','-n','vn.umi.codexlink/.MainActivity')
}
