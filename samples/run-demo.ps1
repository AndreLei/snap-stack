# End-to-end demo: builds a small Takeout-shaped library and runs the whole pipeline on it.
# Run from anywhere:  ./samples/run-demo.ps1   (Windows PowerShell or PowerShell 7 on Windows, macOS, Linux)
# Result:             samples/demo-output  (album folders by date, _highlights, rejects under _rejected/<reason>)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$source = Join-Path $PSScriptRoot 'source'
$takeout = Join-Path $PSScriptRoot 'demo-takeout'
$output = Join-Path $PSScriptRoot 'demo-output'
$db = Join-Path $PSScriptRoot 'demo.db'
$geonames = Join-Path $repo 'data/geonames/cities15000.txt'

# Nine freely licensed photos (picsum.photos / Unsplash) are the raw material.
New-Item -ItemType Directory -Force $source | Out-Null
foreach ($id in 10, 28, 29, 57, 64, 122, 164, 177, 200) {
    $file = Join-Path $source "scene_$id.jpg"
    if (-not (Test-Path $file)) { Invoke-WebRequest "https://picsum.photos/id/$id/3000/2000" -OutFile $file }
}

# City names need the GeoNames dataset; without it the day folders carry no place name.
if (-not (Test-Path $geonames)) {
    New-Item -ItemType Directory -Force (Split-Path $geonames) | Out-Null
    $zip = Join-Path $repo 'data/geonames/cities15000.zip'
    Invoke-WebRequest 'https://download.geonames.org/export/dump/cities15000.zip' -OutFile $zip
    Expand-Archive $zip (Split-Path $geonames) -Force
}

dotnet run (Join-Path $PSScriptRoot 'CreateDemoLibrary.cs') -- $source $takeout
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# Start from scratch so the demo is repeatable.
Remove-Item "$db*", $output -Recurse -Force -ErrorAction SilentlyContinue

dotnet run --project (Join-Path $repo 'src/SnapStack.CLI') -- run --input $takeout --output $output --geonames $geonames --db $db
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "`nResult in $output" -ForegroundColor Green
Get-ChildItem $output -Recurse -File | ForEach-Object { $_.FullName.Substring($output.Length + 1) } | Sort-Object
