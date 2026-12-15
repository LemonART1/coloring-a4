$ErrorActionPreference = 'Stop'

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$dependencies = @(
    'Microsoft.ML.OnnxRuntime.dll',
    'System.Buffers.dll',
    'System.Memory.dll',
    'System.Numerics.Vectors.dll',
    'System.Runtime.CompilerServices.Unsafe.dll'
)
$references = @("/reference:$(Join-Path $framework 'netstandard.dll')")
$references += $dependencies | ForEach-Object { "/reference:$(Join-Path $PSScriptRoot $_)" }
$output = Join-Path $PSScriptRoot 'ColoringA4.Model.exe'
$options = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', '/warnaserror+',
    '/reference:System.Drawing.dll', "/out:$output"
)
& $compiler @options @references (Join-Path $PSScriptRoot 'Engine.cs') (Join-Path $PSScriptRoot '..\ImageInput.cs')
if ($LASTEXITCODE -ne 0) {
    throw "Model engine compilation failed with exit code $LASTEXITCODE."
}
Get-Item -LiteralPath $output
