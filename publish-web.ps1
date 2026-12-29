# Builds the browser version and puts it on GitHub Pages (branch gh-pages).
$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "My project"
$web = Join-Path $project "Build\Web"
$log = Join-Path $project "Logs\WebBuild.log"

function Invoke-Git {
    & git @args
    if ($LASTEXITCODE -ne 0) { throw "Mislukt: git $args" }
}

function Remove-WebRepository {
    $folder = Join-Path $web ".git"
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
}

if (Test-Path (Join-Path $project "Temp\UnityLockfile")) { throw "Sluit eerst Unity." }

$version = (Get-Content (Join-Path $project "ProjectSettings\ProjectVersion.txt") -TotalCount 1).Split(" ")[1]
$unity = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
if (-not (Test-Path $unity)) { throw "Unity $version niet gevonden: $unity" }

# Read-only Git files would stop Unity from emptying the folder.
Remove-WebRepository
Write-Host "Web-versie bouwen met Unity $version. De eerste keer kan dit lang duren..."
$arguments = "-batchmode -projectPath `"$project`" -buildTarget WebGL -executeMethod RocketSim.EditorTools.WebBuild.BuildFromCommandLine -logFile `"$log`""
$process = Start-Process $unity $arguments -PassThru
$null = $process.Handle  # Needed to read the exit code afterwards
$process.WaitForExit()
if ($process.ExitCode -ne 0 -or -not (Test-Path (Join-Path $web "index.html"))) {
    if (Test-Path $log) { Select-String -Path $log -Pattern "error CS|Error building|Web-versie bouwen is mislukt" | Select-Object -Last 15 | ForEach-Object { $_.Line } }
    throw "Bouwen is mislukt. Zie $log"
}

$remote = & git -C $PSScriptRoot remote get-url origin
if (-not $remote) { throw "Geen GitHub-adres gevonden." }

# The build gets its own small repository, so the project history stays small.
New-Item (Join-Path $web ".nojekyll") -ItemType File -Force | Out-Null
Invoke-Git -C $web init -q
Invoke-Git -C $web checkout -q -B gh-pages
Invoke-Git -C $web -c core.autocrlf=false add -A
Invoke-Git -C $web commit -q -m "Web build"
Invoke-Git -C $web push --force $remote gh-pages
Remove-WebRepository

Write-Host "Klaar. Over een paar minuten te spelen op https://paulsinnema.github.io/RocketSimulator/"
