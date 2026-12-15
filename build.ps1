param(
    [string]$OutputPath = (Join-Path $PSScriptRoot 'ColoringA4.exe')
)

$ErrorActionPreference = 'Stop'

$frameworks = @(
    'Microsoft.NET\Framework64\v4.0.30319',
    'Microsoft.NET\Framework\v4.0.30319'
)
$compiler = foreach ($framework in $frameworks) {
    $candidate = Join-Path (Join-Path $env:WINDIR $framework) 'csc.exe'
    if (Test-Path -LiteralPath $candidate -PathType Leaf) {
        $candidate
        break
    }
}
if (-not $compiler) {
    throw 'The Windows .NET Framework 4.x C# compiler was not found.'
}

$modelEngine = Join-Path $PSScriptRoot 'ModelEngine'
if (Test-Path -LiteralPath (Join-Path $modelEngine 'Microsoft.ML.OnnxRuntime.dll') -PathType Leaf) {
    & (Join-Path $modelEngine 'build.ps1')
}

$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | ForEach-Object FullName)
$manifest = Join-Path $PSScriptRoot 'app.manifest'
$output = [System.IO.Path]::GetFullPath($OutputPath)
$compilerOptions = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001', '/warnaserror+',
    '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll',
    "/win32manifest:$manifest", "/out:$output"
)
& $compiler @compilerOptions @sources
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE."
}
Get-Item -LiteralPath $output
