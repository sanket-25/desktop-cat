# Compiles and runs the cat. -Sheet <png> only draws every pose to a picture.
param([string]$Sheet)
$ErrorActionPreference = 'Stop'
$refs = 'PresentationCore', 'PresentationFramework', 'WindowsBase', 'System.Xaml', 'System.Windows.Forms', 'System.Drawing'
Add-Type -AssemblyName $refs
$code = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'TinyCat.cs') -Raw -Encoding UTF8
Add-Type -TypeDefinition $code -ReferencedAssemblies $refs
if ($Sheet) { [TinyCat.Cat]::Sheet($Sheet) } else { [TinyCat.Cat]::Run($PSScriptRoot) }
