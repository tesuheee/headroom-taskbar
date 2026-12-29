param(
  [string]$Version = "",
  [switch]$DebugFixture = $false
)

$ErrorActionPreference = "Stop"

$OutDirName = "bin"
if ($DebugFixture) { $OutDirName = "debug" }
$Out = Join-Path $PSScriptRoot $OutDirName

New-Item -ItemType Directory -Force -Path $Out | Out-Null

$ExeName = "HeadroomTaskbar.exe"
if ($DebugFixture) { $ExeName = "HeadroomTaskbar.fixture.exe" }
elseif ($Version) { $ExeName = "HeadroomTaskbar-v$Version.exe" }
$Exe = Join-Path $Out $ExeName
$AssemblyName = [System.IO.Path]::GetFileNameWithoutExtension($ExeName)
$Project = Join-Path $PSScriptRoot "HeadroomTaskbar.csproj"
$VersionInfoDir = Join-Path $PSScriptRoot "obj"
$VersionInfoFile = Join-Path $VersionInfoDir "HeadroomTaskbar.VersionInfo.cs"
$TargetFramework = "v4.8"
$ProgramFilesX86 = ${env:ProgramFiles(x86)}
if (!$ProgramFilesX86) { $ProgramFilesX86 = $env:ProgramFiles }
$ReferenceAssemblies = Join-Path $ProgramFilesX86 "Reference Assemblies\Microsoft\Framework\.NETFramework\$TargetFramework"
if (!(Test-Path $ReferenceAssemblies)) {
  throw ".NET Framework 4.8 reference assemblies not found: $ReferenceAssemblies. Install the .NET Framework 4.8 Developer Pack or Visual Studio Build Tools with the .NET Framework 4.8 targeting pack."
}

# .NET Framework 4.x uses the CLR 4 toolchain directory name even when targeting 4.8.
$MsBuild = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
if (!(Test-Path $MsBuild)) {
  throw "MSBuild not found: $MsBuild"
}

# The WebView2 SDK is embedded in the exe.
$WebView2Version = "1.0.4443.33"
$WebView2Hash = "A570CB0767DB31C525040C4F889AA32CEDBD71FF92D5FC2E0E98B85F9530D44B"
$WebView2Dir = Join-Path $PSScriptRoot "packages\Microsoft.Web.WebView2.$WebView2Version"
if (!(Test-Path $WebView2Dir)) {
  New-Item -ItemType Directory -Force -Path (Split-Path $WebView2Dir) | Out-Null
  $Package = "$WebView2Dir.nupkg"
  [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
  Invoke-WebRequest -UseBasicParsing -OutFile $Package `
    -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$WebView2Version/microsoft.web.webview2.$WebView2Version.nupkg"
  if ((Get-FileHash $Package -Algorithm SHA256).Hash -ne $WebView2Hash) { throw "Unexpected content: $Package" }
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  [IO.Compression.ZipFile]::ExtractToDirectory($Package, $WebView2Dir)
}

$InformationalVersion = (Get-Content (Join-Path $PSScriptRoot "VERSION") -Raw).Trim()
if ($Version) { $InformationalVersion = $Version.Trim() }

$FileVersion = "0.0.0.0"
if ($InformationalVersion -match '^v?(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:\.(\d+))?') {
  $FileVersion = @(
    $Matches[1],
    $(if ($Matches[2]) { $Matches[2] } else { "0" }),
    $(if ($Matches[3]) { $Matches[3] } else { "0" }),
    $(if ($Matches[4]) { $Matches[4] } else { "0" })
  ) -join "."
}

$InformationalVersionLiteral = $InformationalVersion.Replace('\', '\\').Replace('"', '\"')
New-Item -ItemType Directory -Force -Path $VersionInfoDir | Out-Null
@(
  "using System.Reflection;",
  "[assembly: AssemblyTitle(""Headroom Taskbar"")]",
  "[assembly: AssemblyProduct(""Headroom Taskbar"")]",
  "[assembly: AssemblyVersion(""$FileVersion"")]",
  "[assembly: AssemblyFileVersion(""$FileVersion"")]",
  "[assembly: AssemblyInformationalVersion(""$InformationalVersionLiteral"")]"
) | Set-Content -Encoding UTF8 -Path $VersionInfoFile

& $MsBuild $Project `
  /nologo `
  /p:Configuration=Release `
  /p:Platform=x64 `
  /p:OutDir="$Out\" `
  /p:AssemblyName="$AssemblyName" `
  /p:WebView2Dir="$WebView2Dir" `
  /p:HeadroomVersionInfoFile="$VersionInfoFile"
if ($LASTEXITCODE -ne 0) {
  throw "MSBuild failed with exit code $LASTEXITCODE"
}

"Built: $Exe"

$thumbprintFile = Join-Path $PSScriptRoot ".cert-thumbprint"
if (Test-Path $thumbprintFile) {
    $thumbprint = (Get-Content $thumbprintFile -Raw).Trim()
    $signingCert = Get-Item "Cert:\CurrentUser\My\$thumbprint" -ErrorAction SilentlyContinue
    if ($signingCert) {
        Set-AuthenticodeSignature -FilePath $Exe -Certificate $signingCert `
            -TimestampServer "http://timestamp.digicert.com" | Out-Null
        "Signed: $Exe"
    } else {
        Write-Warning "Cert not found in store. Remove .cert-thumbprint or create/import a code-signing certificate with that thumbprint."
    }
}

if ($Version) {
    $ReleaseOut = Join-Path $PSScriptRoot "releases"
    New-Item -ItemType Directory -Force -Path $ReleaseOut | Out-Null
    $ZipPath = Join-Path $ReleaseOut "HeadroomTaskbar-v$Version.zip"
    if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
    Compress-Archive -Path $Exe, (Join-Path $PSScriptRoot "LICENSE"), (Join-Path $PSScriptRoot "THIRD-PARTY-NOTICES.txt") -DestinationPath $ZipPath
    "Packaged: $ZipPath"
}
