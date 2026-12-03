[CmdletBinding()]
param([switch]$Test)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The Windows .NET Framework 4.x compiler is required.'
}
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$references = @('PresentationFramework.dll', 'PresentationCore.dll', 'WindowsBase.dll',
    'UIAutomationClient.dll', 'UIAutomationTypes.dll') | ForEach-Object {
    '/reference:' + (Join-Path $wpf $_)
}
$output = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$arguments = @('/nologo', '/warnaserror+', '/optimize+', '/platform:anycpu') + $references
$arguments += '/reference:' + (Join-Path $framework 'System.Xaml.dll')
$bridge = Join-Path $PSScriptRoot 'ProtonBridge.cs'
$icon = Join-Path $PSScriptRoot 'assets\proton-remote.ico'
$exe = Join-Path $output 'ProtonVpnWidget.exe'
& $compiler @arguments /target:winexe "/out:$exe" "/win32icon:$icon" $bridge (Join-Path $PSScriptRoot 'Widget.cs')
if ($LASTEXITCODE -ne 0) { throw 'Widget compilation failed.' }
Write-Output 'Widget compiled successfully.'

if ($Test) {
    $tests = Join-Path $output 'WidgetTests.exe'
    & $compiler @arguments /target:exe "/out:$tests" $bridge (Join-Path $PSScriptRoot 'tests\IntegrationTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    & $tests
    if ($LASTEXITCODE -ne 0) { throw 'Widget tests failed.' }
}
