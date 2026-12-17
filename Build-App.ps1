param([string]$Destination = (Join-Path $PSScriptRoot 'dist\SimCBot'), [switch]$Console)
$ErrorActionPreference='Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$target = if ($Console) { 'exe' } else { 'winexe' }
[void][IO.Directory]::CreateDirectory($Destination)
$out = (Get-Item -LiteralPath $Destination).FullName
Push-Location $PSScriptRoot
try {
    $flags = @('/nologo',"/target:$target",'/platform:x64','/optimize+','/codepage:65001',
      '/reference:System.Web.Extensions.dll','/reference:System.Xaml.dll',
      "/reference:$framework\WPF\PresentationFramework.dll","/reference:$framework\WPF\PresentationCore.dll",
      "/reference:$framework\WPF\WindowsBase.dll",'/resource:src\Main.xaml,Main.xaml',
      '/resource:src\Report.css,Report.css','/resource:src\Report.js,Report.js','/resource:src\Names.zh.tsv,Names.zh.tsv',
      '/resource:src\Client.zh.tsv,Client.zh.tsv','/resource:src\Loot.zh.tsv,Loot.zh.tsv',
      "/out:$out\SimCBot.exe")
    if (Test-Path -LiteralPath 'src\SimCBot.ico') { $flags += '/win32icon:src\SimCBot.ico' }
    & "$framework\csc.exe" @flags src\App.cs src\Simulation.cs src\Planner.cs src\ChineseReport.cs src\ReportExtras.cs src\Workbench.cs src\Bonuses.cs src\ItemEditor.cs src\ItemSearch.cs src\Comparison.cs src\UpgradeInfo.cs src\Journal.cs src\SpecProbe.cs
    if ($LASTEXITCODE -ne 0) { throw 'SimCBot build failed' }
    foreach($d in @('scripts','examples')) { [void][IO.Directory]::CreateDirectory((Join-Path $out $d)) }
    Copy-Item -Path 'scripts\*.ps1' -Destination "$out\scripts" -Force
    Copy-Item -Path 'examples\*.simc' -Destination "$out\examples" -Force
    Copy-Item -LiteralPath 'examples\catalog.tsv' -Destination "$out\examples" -Force
} finally { Pop-Location }
