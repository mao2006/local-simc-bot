# Run from the source checkout. -ProgramDir may point at an extracted Windows package.
[CmdletBinding()]
param([string]$ProgramDir)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$external=[bool]$ProgramDir
if (!$external) { $ProgramDir=Join-Path $root 'dist\SimCBot' }
$ProgramDir=(Resolve-Path -LiteralPath $ProgramDir).Path
$examples=if($external){Join-Path $ProgramDir 'examples'}else{Join-Path $root 'examples'}
$commit=[IO.File]::ReadAllText((Join-Path $ProgramDir 'active.txt')).Trim()
if ($commit -cnotmatch '^[a-f0-9]{40}$') { throw '内核版本号无效。' }
$engine=Join-Path $ProgramDir "engines\$commit\simc.exe"
if (!(Test-Path -LiteralPath $engine -PathType Leaf)) { throw '请用 -ProgramDir 指定已解压的完整程序目录。' }
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$stage=Join-Path $root ('.work\plancheck\'+[Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory("$stage\engines\$commit")
[void][IO.Directory]::CreateDirectory("$stage\examples")
Copy-Item -Path (Join-Path $examples '*.simc') -Destination "$stage\examples"
Copy-Item -LiteralPath (Join-Path $examples 'catalog.tsv') -Destination "$stage\examples"
[IO.File]::WriteAllText("$stage\active.txt",$commit)
Push-Location $root
try {
    $flags=@('/nologo','/target:exe','/main:PlannerTest','/platform:x64','/optimize+','/codepage:65001',
        '/reference:System.Web.Extensions.dll',
        '/resource:src\Report.css,Report.css','/resource:src\Report.js,Report.js','/resource:src\Names.zh.tsv,Names.zh.tsv',
        '/resource:src\Client.zh.tsv,Client.zh.tsv',
        "/out:$stage\PlannerTest.exe")
    $sources=@('src\Planner.cs','src\Simulation.cs','src\ChineseReport.cs','src\ReportExtras.cs')
    & "$framework\csc.exe" @flags @sources tests\PlannerTest.cs
    if ($LASTEXITCODE -ne 0) { throw '测试程序编译失败。' }
    Copy-Item -LiteralPath $engine -Destination "$stage\engines\$commit\simc.exe"
    Write-Output "测试输出位于 $stage"
    & "$stage\PlannerTest.exe"
    if ($LASTEXITCODE -ne 0) { throw '规划器测试未通过。' }
} finally {
    Pop-Location
    # Keep the reports for inspection, but do not retain another 124 MB engine per run.
    if (Test-Path -LiteralPath "$stage\engines\$commit\simc.exe") {
        Remove-Item -LiteralPath "$stage\engines\$commit\simc.exe" -Force
    }
}
