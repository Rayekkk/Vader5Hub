# Builds the installer: artifacts\vader\installer\Vader5Hub-<version>-Setup-x64.exe.
# Nothing is installed or started. Needs Inno Setup 6, the .NET 10 SDK with the C++ build tools (NativeAOT) and the
# .NET 10 Windows Desktop Runtime x64 installer in vendor\dotnet (see docs/GUIDE.md, Development).
param([string]$DesktopRuntime)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Push-Location -LiteralPath $root
try {
    if (-not $DesktopRuntime) {
        $DesktopRuntime = Get-ChildItem -Path 'vendor\dotnet\windowsdesktop-runtime-10.*-win-x64.exe' -ErrorAction SilentlyContinue |
            Sort-Object { [version]($_.Name -replace '^windowsdesktop-runtime-|-win-x64\.exe$', '') } |
            Select-Object -Last 1 -ExpandProperty FullName
    }
    if (-not $DesktopRuntime) {
        throw 'Put the .NET 10 Windows Desktop Runtime x64 installer (https://dotnet.microsoft.com/download/dotnet/10.0) in vendor\dotnet, or pass -DesktopRuntime <path>.'
    }
    $signature = Get-AuthenticodeSignature -LiteralPath $DesktopRuntime
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
        throw "$DesktopRuntime is not signed by Microsoft."
    }

    $iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) was not found.' }

    # The NativeAOT linker step calls vswhere.exe, which Visual Studio does not put on PATH.
    if (-not (Get-Command vswhere.exe -ErrorAction SilentlyContinue)) {
        $env:PATH += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
    }
    $package = Join-Path $root 'artifacts\vader\package'
    if (Test-Path -LiteralPath $package) { Remove-Item -LiteralPath $package -Recurse -Force }
    # Service and agent are NativeAOT (one exe each); the WPF window needs the shared Desktop Runtime.
    dotnet publish src/Vader.Service/Vader.Service.csproj -c Release -r win-x64 -o $package
    if ($LASTEXITCODE -ne 0) { throw 'Publishing the service failed.' }
    dotnet publish src/Vader.Agent/Vader.Agent.csproj -c Release -r win-x64 -o $package
    if ($LASTEXITCODE -ne 0) { throw 'Publishing the agent failed.' }
    dotnet publish src/Vader.App/Vader.App.csproj -c Release -r win-x64 --self-contained false -o $package
    if ($LASTEXITCODE -ne 0) { throw 'Publishing the settings window failed.' }
    Remove-Item -Path (Join-Path $package '*') -Include '*.pdb', '*.xml'

    $version = (Select-Xml -Path 'Directory.Build.props' -XPath '//Version').Node.InnerText
    & $iscc "/DAppVersion=$version" "/DPackageDir=$package" "/DDesktopRuntime=$DesktopRuntime" 'installer\Vader.iss'
    if ($LASTEXITCODE -ne 0) { throw 'Compiling the installer failed.' }
    Write-Output 'Nothing has been installed or started.'
}
finally { Pop-Location }
