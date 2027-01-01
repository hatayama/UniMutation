# Runs UniMutation on Windows. It builds the launcher in Tools~/Launcher with the C# compiler of the Unity Editor given
# by --unity, or of the project's version as Unity Hub installs it, keeps the build in
# <project>/Library/UniMutation/launcher, and runs it with the same arguments. With --help it shows help.txt, which explains
# the commands and options. Written for Windows PowerShell 5.1.
# Exit codes: 3 when the launcher cannot be built; otherwise the launcher's own exit code.

# Stop applies to the file and folder cmdlets only. Each native call below sets Continue first: Windows PowerShell 5.1
# wraps every redirected stderr line of a native command in an error record, which Stop would turn into a failure.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$package = Split-Path -Parent $here
$version = (Get-Content -LiteralPath (Join-Path $package 'package.json') -Raw | ConvertFrom-Json).version
$entry = "powershell -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
$frameworkName = 'Microsoft.NETCore.App'

if ($args -contains '--help' -or ($args.Count -gt 0 -and @('help', '-h') -contains $args[0])) {
    [Console]::Out.WriteLine("UniMutation $version")
    [Console]::Out.WriteLine()
    [Console]::Out.Write([System.IO.File]::ReadAllText((Join-Path $here 'help.txt')))
    exit 0
}

$unity = $null
$unityNamed = $false
$project = $null
$launcherArguments = $args
for ($i = 0; $i -lt $args.Count - 1; $i++) {
    if ($args[$i] -eq '--unity') { $unity = $args[$i + 1]; $unityNamed = $true }
    elseif ($args[$i] -eq '--project') { $project = $args[$i + 1] }
}
if (($unityNamed -and -not $unity) -or -not $project -or -not (Test-Path -LiteralPath $project -PathType Container)) {
    [Console]::Error.WriteLine('usage: uni-mutation.ps1 <run|resume|dry-run|check|restore> --project <project folder> [--unity <Unity.exe>] [options]')
    [Console]::Error.WriteLine("This is UniMutation $version. What the commands and options mean: $entry --help")
    exit 64
}
$project = (Resolve-Path -LiteralPath $project).Path

if (-not $unity) {
    $versionFile = Join-Path (Join-Path $project 'ProjectSettings') 'ProjectVersion.txt'
    $unityVersion = $null
    if ((Test-Path -LiteralPath $versionFile -PathType Leaf) -and
        ((Get-Content -LiteralPath $versionFile -Raw) -match '(?m)^m_EditorVersion: *(\S+)')) { $unityVersion = $Matches[1] }
    if (-not $unityVersion) {
        [Console]::Error.WriteLine("uni-mutation: $versionFile names no Unity version; is this the project folder? Otherwise name the Unity binary with --unity")
        exit 64
    }
    $editors = "$env:ProgramFiles\Unity\Hub\Editor"
    $folders = @($editors)
    # A JSON string, empty unless another folder for the Editors is set in the Hub.
    $hubSetting = "$env:APPDATA\UnityHub\secondaryInstallPath.json"
    if (Test-Path -LiteralPath $hubSetting -PathType Leaf) {
        $otherEditors = Get-Content -LiteralPath $hubSetting -Raw | ConvertFrom-Json
        if ($otherEditors) { $folders += $otherEditors }
    }
    foreach ($folder in $folders) {
        $candidate = "$folder\$unityVersion\Editor\Unity.exe"
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            $unity = $candidate
            break
        }
    }
    if (-not $unity) {
        [Console]::Error.WriteLine("uni-mutation: Unity $unityVersion, the version of the project, is not at $editors\$unityVersion\Editor\Unity.exe; name the Unity binary with --unity")
        exit 64
    }
    [Console]::Out.WriteLine("uni-mutation: Unity: $unity")
    # Right after the command, so that it cannot pass for the value of an option that lacks its own.
    $rest = @($args | Select-Object -Skip 1)
    $launcherArguments = @($args[0], '--unity', $unity) + $rest
}

# macOS keeps the Editor's files in the app bundle's Contents; Windows and Linux in Data next to the binary.
if ($unity -like '*/Contents/MacOS/Unity') {
    $contents = Split-Path -Parent (Split-Path -Parent $unity)
}
else {
    $contents = Join-Path (Split-Path -Parent $unity) 'Data'
}

# The search below follows uni-mutation.sh. Keep in step with WorkerLayout.cs and uni-mutation.sh.

# A sort key for version folder names such as 6.0.21, so 6.0.100 sorts after 6.0.21.
function Get-VersionKey([string] $name) {
    $parts = @($name -split '\.' | Select-Object -First 3 | ForEach-Object {
        if ($_ -match '^\d+') { $Matches[0].PadLeft(10, '0') } else { '0000000000' }
    })
    return $parts -join '.'
}

# The highest version folder under $folder whose major is $major, or $null.
function Get-HighestWithMajor([string] $folder, [string] $major) {
    if (-not (Test-Path -LiteralPath $folder -PathType Container)) { return $null }
    $found = Get-ChildItem -LiteralPath $folder -Directory | Where-Object { $_.Name -like "$major.*" } |
        Sort-Object { Get-VersionKey $_.Name } | Select-Object -Last 1
    if ($found) { return $found.Name }
    return $null
}

# The csc folder under $root, or $null. Older editors keep it in DotNetSdkRoslyn; newer ones inside the newest
# DotNetSdk/sdk/<version>.
function Find-CompilerDirectory([string] $root) {
    $roslyn = Join-Path $root 'DotNetSdkRoslyn'
    if (Test-Path -LiteralPath (Join-Path $roslyn 'csc.dll') -PathType Leaf) { return $roslyn }
    $sdks = Join-Path (Join-Path $root 'DotNetSdk') 'sdk'
    if (-not (Test-Path -LiteralPath $sdks -PathType Container)) { return $null }
    $newest = Get-ChildItem -LiteralPath $sdks -Directory | Where-Object { $_.Name -match '^[0-9]' } |
        Sort-Object { Get-VersionKey $_.Name } | Select-Object -Last 1
    if (-not $newest) { return $null }
    $bincore = Join-Path (Join-Path $newest.FullName 'Roslyn') 'bincore'
    if (Test-Path -LiteralPath (Join-Path $bincore 'csc.dll') -PathType Leaf) { return $bincore }
    return $null
}

# The dotnet host in $folder (dotnet.exe, or dotnet off Windows), or $null.
function Find-DotnetHost([string] $folder) {
    foreach ($name in @('dotnet.exe', 'dotnet')) {
        $candidate = Join-Path $folder $name
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    return $null
}

function Exit-NotBuilt([string] $message) {
    [Console]::Error.WriteLine("uni-mutation: $message")
    exit 3
}

$root = $null
$compiler = $null
foreach ($candidateRoot in @($contents, (Join-Path (Join-Path $contents 'Resources') 'Scripting'))) {
    $compiler = Find-CompilerDirectory $candidateRoot
    if ($compiler) {
        $root = $candidateRoot
        break
    }
}
if (-not $compiler) { Exit-NotBuilt "no csc.dll under $contents" }

$runtimeOptions = (Get-Content -LiteralPath (Join-Path $compiler 'csc.runtimeconfig.json') -Raw | ConvertFrom-Json).runtimeOptions
$requiredVersion = $null
if ($runtimeOptions.framework) { $requiredVersion = [string]$runtimeOptions.framework.version }
elseif ($runtimeOptions.frameworks) { $requiredVersion = [string]@($runtimeOptions.frameworks)[0].version }
if (-not $requiredVersion) { Exit-NotBuilt "no framework version in $(Join-Path $compiler 'csc.runtimeconfig.json')" }
$requiredMajor = ($requiredVersion -split '\.')[0]

# Prefer the runtime Unity ships for itself; fall back to the SDK's own host when it lacks the major csc needs.
$netcoreRoot = Join-Path $root 'NetCoreRuntime'
$sdkRoot = Join-Path $root 'DotNetSdk'
$netcoreShared = Join-Path (Join-Path $netcoreRoot 'shared') $frameworkName
$sdkShared = Join-Path (Join-Path $sdkRoot 'shared') $frameworkName
$netcoreVersion = Get-HighestWithMajor $netcoreShared $requiredMajor
$sdkVersion = Get-HighestWithMajor $sdkShared $requiredMajor
$netcoreHost = Find-DotnetHost $netcoreRoot
$sdkHost = Find-DotnetHost $sdkRoot
if ($netcoreHost -and $netcoreVersion) {
    $hostPath = $netcoreHost
    $shared = Join-Path $netcoreShared $netcoreVersion
}
elseif ($sdkHost -and $sdkVersion) {
    $hostPath = $sdkHost
    $shared = Join-Path $sdkShared $sdkVersion
}
else {
    Exit-NotBuilt "no host with a $frameworkName $requiredMajor.x shared framework under $root"
}

# The key changes with the compiler and every launcher source, so an updated package builds again.
$launcherSources = Join-Path $here 'Launcher'
$sources = @(Get-ChildItem -LiteralPath $launcherSources -Recurse -File -Filter '*.cs' | ForEach-Object {
    $_.FullName.Substring($launcherSources.Length + 1).Replace('\', '/')
})
[Array]::Sort($sources, [StringComparer]::Ordinal)
$buffer = New-Object System.IO.MemoryStream
$utf8 = New-Object System.Text.UTF8Encoding($false)
$compilerLine = $utf8.GetBytes("$compiler`n")
$buffer.Write($compilerLine, 0, $compilerLine.Length)
foreach ($relative in $sources) {
    $nameLine = $utf8.GetBytes("$relative`n")
    $buffer.Write($nameLine, 0, $nameLine.Length)
    $bytes = [System.IO.File]::ReadAllBytes((Join-Path $launcherSources $relative))
    $buffer.Write($bytes, 0, $bytes.Length)
}
$sha = [System.Security.Cryptography.SHA256]::Create()
$key = -join ($sha.ComputeHash($buffer.ToArray())[0..7] | ForEach-Object { $_.ToString('x2') })
$out = Join-Path (Join-Path (Join-Path (Join-Path $project 'Library') 'UniMutation') 'launcher') $key

if (-not (Test-Path -LiteralPath (Join-Path $out 'UniMutation.Launcher.dll') -PathType Leaf)) {
    $tmp = "$out.tmp-$PID"
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force }
    New-Item -ItemType Directory -Path $tmp | Out-Null
    # Only managed assemblies: the Windows runtime folder also holds native DLLs, which csc rejects (CS0009).
    $references = @(Get-ChildItem -LiteralPath $shared -Filter '*.dll' -File | Where-Object {
        try { [void][System.Reflection.AssemblyName]::GetAssemblyName($_.FullName); $true } catch { $false }
    })
    # A response file keeps the long reference and source lists off the command line.
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($option in @('-nologo', '-nostdlib+', '-target:exe', '-langversion:10', '-nullable:enable', '-optimize+')) {
        $lines.Add($option)
    }
    $lines.Add("-out:`"$(Join-Path $tmp 'UniMutation.Launcher.dll')`"")
    foreach ($reference in $references) { $lines.Add("-r:`"$($reference.FullName)`"") }
    foreach ($relative in $sources) { $lines.Add("`"$(Join-Path $launcherSources $relative)`"") }
    $rsp = Join-Path $tmp 'build.rsp'
    [System.IO.File]::WriteAllLines($rsp, $lines.ToArray(), $utf8)

    $log = Join-Path $tmp 'csc.log'
    $ErrorActionPreference = 'Continue'
    # -noconfig only takes effect on the command line; inside a response file csc ignores it (CS2023).
    & $hostPath (Join-Path $compiler 'csc.dll') -noconfig "@$rsp" > $log 2>&1
    $built = $LASTEXITCODE -eq 0
    $ErrorActionPreference = 'Stop'
    if (-not $built) {
        Get-Content -LiteralPath $log | ForEach-Object { [Console]::Error.WriteLine($_) }
        Remove-Item -LiteralPath $tmp -Recurse -Force
        Exit-NotBuilt 'the launcher did not build'
    }

    # The launcher targets the same runtime as csc.
    Copy-Item -LiteralPath (Join-Path $compiler 'csc.runtimeconfig.json') -Destination (Join-Path $tmp 'UniMutation.Launcher.runtimeconfig.json')
    # Another run may have finished the same build first; its result is the same.
    if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $tmp -Recurse -Force }
    else { Move-Item -LiteralPath $tmp -Destination $out }
}

$env:UNIMUTATION_ENTRY = $entry
$env:UNIMUTATION_PACKAGE = $package
$ErrorActionPreference = 'Continue'
& $hostPath (Join-Path $out 'UniMutation.Launcher.dll') @launcherArguments
exit $LASTEXITCODE
