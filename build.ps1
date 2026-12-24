# Builds dist\TinyCat.exe with the C# compiler that ships with Windows.
$ErrorActionPreference = 'Stop'
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$exe = Join-Path $dist 'TinyCat.exe'
$ico = Join-Path $PSScriptRoot 'TinyCat.ico'
$common = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', "/out:$exe", "/lib:$net,$net\WPF",
    '/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll',
    "/win32manifest:$(Join-Path $PSScriptRoot 'app.manifest')")
$src = Join-Path $PSScriptRoot 'TinyCat.cs'

function Invoke-Compiler([string[]]$Extra) {
    & "$net\csc.exe" $common $Extra $src
    if ($LASTEXITCODE) { throw "Compile failed ($LASTEXITCODE)" }
}

# The cat draws its own icon, straight from the source code.
if (-not (Test-Path $ico)) {
    $refs = 'PresentationCore', 'PresentationFramework', 'WindowsBase', 'System.Xaml', 'System.Windows.Forms', 'System.Drawing'
    Add-Type -AssemblyName $refs
    Add-Type -TypeDefinition (Get-Content -LiteralPath $src -Raw -Encoding UTF8) -ReferencedAssemblies $refs
    [TinyCat.Cat]::SaveIcon($ico)
}
Invoke-Compiler @("/win32icon:$ico")
Get-Item $exe | Select-Object Name, Length
