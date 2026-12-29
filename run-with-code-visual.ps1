# Runs any .NET or Python backend together with Code Visual, without changing anything in its folder.
# A .NET build goes into Code Visual's own "builds" folder.
# The Run button in Code Visual uses this script. By hand:
#   powershell -ExecutionPolicy Bypass -File run-with-code-visual.ps1 "C:\path\to\MyApp.API"
#   powershell -ExecutionPolicy Bypass -File run-with-code-visual.ps1 "C:\path\to\backend\main.py"
param([Parameter(Mandatory)][string]$Project)

$ErrorActionPreference = 'Stop'
function Stop-WithMessage($text) { Write-Host "`n$text" -ForegroundColor Yellow; exit 1 }

function Test-CodeVisual {
    if (-not (Get-NetTCPConnection -State Listen -LocalPort 5100 -ErrorAction SilentlyContinue)) {
        Write-Host 'Code Visual is not running. Double-click start.cmd too, or nothing will show.' -ForegroundColor Yellow
    }
}

# The Python of the project itself, because its packages are there. Null if the project has none of its own.
function Find-ProjectPython($folder) {
    for ($i = 0; $folder -and $i -lt 6; $i++) {
        $settings = Get-ChildItem -LiteralPath $folder -Directory -Force -ErrorAction SilentlyContinue |
            Where-Object { (Test-Path -LiteralPath (Join-Path $_.FullName 'pyvenv.cfg')) -and (Test-Path -LiteralPath (Join-Path $_.FullName 'Scripts\python.exe')) } |
            Sort-Object { $_.Name -ne '.venv' }, Name | Select-Object -First 1
        if ($settings) { return Join-Path $settings.FullName 'Scripts\python.exe' }
        if (Test-Path -LiteralPath (Join-Path $folder '.git')) { return $null }
        $folder = Split-Path -Parent $folder
    }
}

function Start-Python($file) {
    $Host.UI.RawUI.WindowTitle = "$($file.Name) with Code Visual (keep this open)"
    $start = Join-Path $PSScriptRoot 'recorder-python\start.py'
    # -B: no __pycache__ folders in the project.
    $arguments = @('-B', '-u', $start, $file.FullName)
    $python = Find-ProjectPython $file.DirectoryName
    if (-not $python -and $env:VIRTUAL_ENV) { $python = Join-Path $env:VIRTUAL_ENV 'Scripts\python.exe' }
    if (-not $python) {
        $found = Get-Command py, python -ErrorAction SilentlyContinue | Where-Object { $_.Source -notlike '*WindowsApps*' } | Select-Object -First 1
        if (-not $found) { Stop-WithMessage 'Python was not found on this computer. Get it from python.org, then try again.' }
        $python = $found.Source
    }
    Test-CodeVisual
    Write-Host "Starting $($file.Name) with $python"
    Write-Host 'Keep this window open. Press Ctrl+C to stop. After you change the code, stop it and press Run again.'
    & $python $arguments
    Write-Host "`n$($file.Name) has stopped. If there is an error above, read it. You can close this window."
}

if (-not (Test-Path -LiteralPath $Project)) { Stop-WithMessage "Not found: $Project" }
if ($Project -like '*.py') { Start-Python (Get-Item -LiteralPath $Project); return }
if (Test-Path -LiteralPath $Project -PathType Container) {
    $file = Get-ChildItem -LiteralPath $Project -Filter '*.csproj' | Select-Object -First 1
    if (-not $file) { Stop-WithMessage "There is no .csproj file in $Project" }
} else {
    $file = Get-Item -LiteralPath $Project
}
$name = $file.BaseName
$Host.UI.RawUI.WindowTitle = "$name with Code Visual (keep this open)"
Set-Location -LiteralPath $file.DirectoryName

# The same settings that "dotnet run" would use.
$url = $null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$launchFile = Join-Path $file.DirectoryName 'Properties\launchSettings.json'
if (Test-Path -LiteralPath $launchFile) {
    # Windows PowerShell cannot read comments in JSON, so drop lines that are only a comment.
    $text = (Get-Content -LiteralPath $launchFile | Where-Object { $_ -notmatch '^\s*//' }) -join "`n"
    $launch = ($text | ConvertFrom-Json).profiles.PSObject.Properties.Value |
        Where-Object { $_.commandName -eq 'Project' } | Select-Object -First 1
    if ($launch.environmentVariables) {
        $launch.environmentVariables.PSObject.Properties | ForEach-Object { Set-Item "env:$($_.Name)" $_.Value }
    }
    $url = $launch.applicationUrl
}
if ($url) {
    $env:ASPNETCORE_URLS = $url
    foreach ($address in $url -split ';') {
        $port = ([uri]$address).Port
        if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) {
            Stop-WithMessage "Port $port is busy. Your backend is probably already running. Go to its window, press Ctrl+C to stop it, then try again."
        }
    }
}

# Projects with the same name in different places get different build folders.
$sha = [Security.Cryptography.SHA256]::Create()
$hash = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($file.FullName.ToLowerInvariant()))).Replace('-', '').Substring(0, 8)
$build = Join-Path $PSScriptRoot "builds\$name-$hash"

Write-Host "Building $name. The first time can take a few minutes..."
dotnet build $file.FullName -c Debug --artifacts-path $build -nologo -v quiet -clp:ErrorsOnly
if ($LASTEXITCODE -ne 0) { Stop-WithMessage "$name could not be built. Read the error above." }
# Only the top of the output folder: deeper folders can hold helper programs of some packages.
$settings = Get-ChildItem -Path (Join-Path $build "bin\$name\debug*\*.runtimeconfig.json") -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $settings) { Stop-WithMessage "$name was built, but no app that can run was found." }

$dll = $settings.FullName -replace '\.runtimeconfig\.json$', '.dll'
$framework = (Get-Content -LiteralPath $settings.FullName -Raw | ConvertFrom-Json).runtimeOptions.tfm
$major = [int]($framework -replace '^\D*(\d+)\..*$', '$1')
if ($major -lt 8) { Stop-WithMessage "Code Visual needs .NET 8 or later. This app uses $framework." }

$recorderFramework = if ($major -ge 10) { 'net10.0' } else { 'net8.0' }
# Every app gets its own copy of the Recorder. A running app locks its copy, and this way that never blocks a new build.
dotnet build (Join-Path $PSScriptRoot 'recorder-dotnet') -f $recorderFramework --artifacts-path $build -nologo -v quiet -clp:ErrorsOnly
if ($LASTEXITCODE -ne 0) { Stop-WithMessage 'The Recorder could not be built. Read the error above.' }
$recorder = Join-Path $build "bin\CodeVisual.Recorder\debug_$recorderFramework\CodeVisual.Recorder.dll"
if (-not (Test-Path -LiteralPath $recorder)) { Stop-WithMessage 'The Recorder was built, but its file was not found.' }

Test-CodeVisual
Write-Host "Starting $name $url"
Write-Host 'Keep this window open. Press Ctrl+C to stop.'
$env:DOTNET_STARTUP_HOOKS = $recorder
dotnet exec $dll
Write-Host "`n$name has stopped. You can close this window."
