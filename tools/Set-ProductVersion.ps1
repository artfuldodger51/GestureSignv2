# Writes one version number into every file that carries it.
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d{1,3}\.\d{1,3}\.\d{1,5}$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$edits = @(
    @{ File = 'Shared/ProductVersion.cs'; Pattern = '(?<=string Current = ")[^"]+'; Value = $Version; Count = 1 }
    @{ File = 'GestureSign.Daemon/Properties/AssemblyInfo.cs'; Pattern = '(?<=^\[assembly: Assembly(File)?Version\(")[^"]+'; Value = "$Version.0"; Count = 2 }
    @{ File = 'GestureSign.WinUI/GestureSign.WinUI.csproj'; Pattern = '(?<=<(Assembly|File)?Version>)[^<]+'; Value = "$Version.0"; Count = 3 }
)
foreach ($edit in $edits) {
    $path = Join-Path $repo $edit.File
    $text = [IO.File]::ReadAllText($path)
    $regex = [regex]::new($edit.Pattern, 'Multiline')
    if ($regex.Matches($text).Count -ne $edit.Count) { throw "Unexpected version layout in $($edit.File)" }
    [IO.File]::WriteAllText($path, $regex.Replace($text, $edit.Value))
}
Write-Host "Version set to $Version"
