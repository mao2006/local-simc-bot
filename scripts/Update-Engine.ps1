# Checks or builds the official SimulationCraft midnight branch. No administrator access needed.
[CmdletBinding(DefaultParameterSetName='Update')]
param(
    [Parameter(ParameterSetName='Check')][switch]$CheckOnly,
    [Parameter(ParameterSetName='Rollback')][switch]$Rollback,
    [ValidateRange(1,64)][int]$Jobs = [Math]::Min(8,[Environment]::ProcessorCount)
)
$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)
[Console]::OutputEncoding = $utf8
$root = Split-Path -Parent $PSScriptRoot
$cache = Join-Path $root 'cache'
$engines = Join-Path $root 'engines'
$shaPattern = '^[0-9a-f]{40}$'
$curl = "$env:SystemRoot\System32\curl.exe"
$tar = "$env:SystemRoot\System32\tar.exe"
$logFile = $null
$lock = $null

function Write-Status([string]$Text) {
    if ($logFile) { [IO.File]::AppendAllText($logFile, $Text + [Environment]::NewLine, $utf8) }
    Write-Output $Text
}
function Get-Revision([string]$Name) {
    $path = Join-Path $root $Name
    if ([IO.File]::Exists($path)) {
        $id = [IO.File]::ReadAllText($path).Trim()
        if ($id -cmatch $shaPattern) { return $id }
    }
}
function Set-Revision([string]$Name, [string]$Id) {
    if ($Id -cnotmatch $shaPattern) { throw '内核版本号无效。' }
    $path = Join-Path $root $Name
    $temp = Join-Path $cache "$Name.new"
    [IO.File]::WriteAllText($temp, $Id, $utf8)
    if ([IO.File]::Exists($path)) {
        [IO.File]::Replace($temp, $path, (Join-Path $cache "$Name.bak"))
    } else {
        [IO.File]::Move($temp, $path)
    }
}
function Get-UpstreamRevision {
    if (![IO.File]::Exists($curl)) { throw '未找到 Windows 自带的 curl.exe。' }
    $response = & $curl -q -fsS --proto '=https' --connect-timeout 8 --max-time 18 --retry 1 -A 'SimCBot-Windows' -H 'Accept: application/vnd.github.sha' 'https://api.github.com/repos/simulationcraft/simc/commits/midnight'
    if ($LASTEXITCODE -ne 0) { throw "GitHub 版本检查失败（curl $LASTEXITCODE），请检查连接或稍后重试。" }
    $id = ($response -join [Environment]::NewLine).Trim()
    if ($id.StartsWith('{')) { $id = ($id | ConvertFrom-Json).sha }
    if (!$id -or $id -cnotmatch $shaPattern) { throw 'GitHub 未返回有效提交号。' }
    return $id
}

# Remove only the updater's own ephemeral extraction and test directories.
function Remove-Staging([string]$Path) {
    $absolute = [IO.Path]::GetFullPath($Path)
    if ([IO.Path]::GetDirectoryName($absolute) -ne $cache -or
        [IO.Path]::GetFileName($absolute) -notin 'incoming','smoke','src-old') {
        throw '缓存路径不正确，已中止清理。'
    }
    if (Test-Path -LiteralPath $absolute) {
        if ((Get-Item -LiteralPath $absolute).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw '临时目录不能是链接。'
        }
        Remove-Item -LiteralPath $absolute -Recurse -Force
    }
}
function Expand-Source([string]$Archive, [string]$Id) {
    $incoming = Join-Path $cache 'incoming'
    $source = Join-Path $cache 'src'
    $backup = Join-Path $cache 'src-old'
    Remove-Staging $incoming
    [void][IO.Directory]::CreateDirectory($incoming)
    $files = 'engine','source_files','cmake','CMakeLists.txt','COPYING','LICENSE*','README.md',
        'CONTRIBUTING.md','SpellDataDump/build_info.txt','SpellDataDump/build_info_ptr.txt'
    $paths = $files | ForEach-Object { "simc-$Id/$_" }
    & $tar -xf $Archive -C $incoming --strip-components 1 @paths
    if ($LASTEXITCODE -ne 0) { throw '源码解压失败，请确认下载完整且磁盘空间充足。' }
    & "$PSScriptRoot\Build-Engine.ps1" -Source $incoming -Commit $Id -PrepareOnly
    if ([IO.Directory]::Exists($source)) {
        # GitHub assigns the commit's date to every member in an archive. Only
        # unchanged files may reuse timestamps, even when syncing an older commit.
        foreach ($file in [IO.Directory]::EnumerateFiles($incoming, '*', [IO.SearchOption]::AllDirectories)) {
            $old = [IO.FileInfo]($source + $file.Substring($incoming.Length))
            $new = [IO.FileInfo]$file
            if ($old.Exists -and $old.Length -eq $new.Length -and
                (Get-FileHash -LiteralPath $old.FullName).Hash -eq (Get-FileHash -LiteralPath $file).Hash) {
                $new.LastWriteTimeUtc = $old.LastWriteTimeUtc
            } else {
                $new.LastWriteTimeUtc = [DateTime]::UtcNow
            }
        }
        Remove-Staging $backup
        [IO.Directory]::Move($source, $backup)
    }
    [IO.Directory]::Move($incoming, $source)
    Remove-Staging $backup
}
function New-Engine([string]$Id) {
    $archive = Join-Path $cache 'simc.tar.gz'
    $source = Join-Path $cache 'src'
    $build = Join-Path $cache 'build'
    Write-Status "正在下载官方 midnight 源码 $Id"
    & $curl -q -fsS --proto '=https' --connect-timeout 15 --max-time 420 --retry 2 -A 'SimCBot-Windows' -o $archive "https://codeload.github.com/simulationcraft/simc/tar.gz/$Id"
    if ($LASTEXITCODE -ne 0) { throw "下载失败（curl $LASTEXITCODE），请检查网络连接。" }
    Write-Status '正在解压源码并比较文件。'
    Expand-Source $archive $Id
    Write-Status "正在使用 $Jobs 个并行任务编译内核，首次构建可能需要几分钟。"
    & "$PSScriptRoot\Build-Engine.ps1" -Source $source -Build $build -Commit $Id -Jobs $Jobs |
        ForEach-Object { Write-Status $_ }
    Test-Engine $Id $build $source
    $dest = Join-Path $engines $Id
    [void][IO.Directory]::CreateDirectory($dest)
    [IO.File]::Copy("$source\SpellDataDump\build_info_ptr.txt","$dest\build_info_ptr.txt",$true)
    if ([IO.File]::Exists("$source\SpellDataDump\build_info.txt")) {
        [IO.File]::Copy("$source\SpellDataDump\build_info.txt","$dest\build_info.txt",$true)
    }
    foreach ($mask in 'COPYING','LICENSE*','README.md') {
        foreach ($file in [IO.Directory]::GetFiles($source,$mask)) {
            [IO.File]::Copy($file,(Join-Path $dest ([IO.Path]::GetFileName($file))),$true)
        }
    }
    [IO.File]::Copy("$build\simc.exe","$dest\simc.exe.tmp",$true)
    [IO.File]::Move("$dest\simc.exe.tmp","$dest\simc.exe")
}
function Test-Engine([string]$Id, [string]$Engine, [string]$Source) {
    if ($Id -cnotmatch $shaPattern) { throw '内核版本号无效。' }
    if (!$Engine) { $Engine = Join-Path $engines $Id }
    $metadata = if ($Source) { Join-Path $Source 'SpellDataDump' } else { $Engine }
    if (![IO.File]::Exists("$Engine\simc.exe")) { throw '找不到待验证的内核程序。' }
    $build = [IO.File]::ReadAllText("$metadata\build_info_ptr.txt",$utf8)
    $version = [regex]::Match($build,'\b\d+\.\d+\.\d+\.\d+\b').Value
    if (!$version) { throw '无法读取测试服数据版本号。' }

    # Prefer different classes before retrying another spec of the same class.
    # Only public packaged examples are used. Prefer a PTR adaptation if present.
    $examples = Join-Path $root 'examples'
    $order = @('mage','hunter','warrior')
    $seen = @{}
    $samples = foreach ($line in [IO.File]::ReadAllLines("$examples\catalog.tsv",$utf8)) {
        $cells = $line.Split([char]9)
        if ($cells.Length -ne 5 -or $cells[0] -cnotmatch '^[a-z_]+$' -or
            $cells[1] -cnotmatch '^[a-z_]+$' -or $cells[4] -cnotmatch '^[a-zA-Z0-9_]+\.simc$') { continue }
        $class = $cells[0]
        $name = $class + '_' + $cells[1]
        $file = "$examples\$name" + '_PTR.simc'
        if (![IO.File]::Exists($file)) { $file = Join-Path $examples $cells[4] }
        if (![IO.File]::Exists($file)) { continue }
        $priority = [array]::IndexOf($order,$class)
        if ($priority -lt 0) { $priority = $order.Count }
        $seen[$class] = 1 + [int]$seen[$class]
        [pscustomobject]@{
            Rank = $seen[$class]; Priority = $priority; Name = $name
            Title = $cells[3] + $cells[2]; File = $file
        }
    }
    if (!$samples) { throw '没有可用的测试服试跑示例，请检查 examples 目录和 catalog.tsv。' }
    $smoke = Join-Path $cache 'smoke'
    Remove-Staging $smoke
    [void][IO.Directory]::CreateDirectory($smoke)
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $attempt = 0
    foreach ($sample in ($samples | Sort-Object Rank, Priority, Name)) {
        $remaining = 90000 - [int]$timer.ElapsedMilliseconds
        if ($remaining -le 0) { throw '测试服试跑超时，请查看 cache\smoke。' }
        $attempt++
        $dir = Join-Path $smoke ("{0:D2}-{1}" -f $attempt,$sample.Name)
        [void][IO.Directory]::CreateDirectory($dir)
        [IO.File]::Copy($sample.File,"$dir\sample.simc")
        Write-Status "正在试跑测试服 $version · $($sample.Title)，验证内核提交、伤害与报告。"
        $start = New-Object System.Diagnostics.ProcessStartInfo
        $start.FileName = "$Engine\simc.exe"
        $start.WorkingDirectory = $dir
        $start.Arguments = 'ptr=1 sample.simc iterations=12 threads=1 max_time=45 fight_style=Patchwerk offline=1 output=summary.txt json=check.json,version=2 html=check.html'
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        $start.RedirectStandardOutput = $true
        $start.RedirectStandardError = $true
        $start.StandardOutputEncoding = $utf8
        $start.StandardErrorEncoding = $utf8
        $process = [Diagnostics.Process]::Start($start)
        try {
            $stdout = $process.StandardOutput.ReadToEndAsync()
            $stderr = $process.StandardError.ReadToEndAsync()
            $finished = $process.WaitForExit([Math]::Min(30000,$remaining))
            if (!$finished) { $process.Kill(); $process.WaitForExit() }
            [IO.File]::WriteAllText("$dir\process.log",$stdout.Result + $stderr.Result,$utf8)
            if (!$finished -or $process.ExitCode -ne 0) {
                $reason = if ($finished) { "退出码 $($process.ExitCode)" } else { '超时' }
                Write-Status "$($sample.Title)试跑失败（$reason），跳过此示例。"
                continue
            }
        } finally { $process.Dispose() }
        if (([IO.FileInfo]"$dir\check.json").Length -lt 1024 -or
            ([IO.FileInfo]"$dir\check.html").Length -lt 1024 -or
            ([IO.FileInfo]"$dir\summary.txt").Length -lt 1 -or
            [IO.File]::ReadAllText("$dir\check.html",$utf8) -notmatch '(?is)<html\b.*</html>\s*$') {
            Write-Status "$($sample.Title)的试跑报告不完整，跳过此示例。"
            continue
        }
        try { $report = [IO.File]::ReadAllText("$dir\check.json",$utf8) | ConvertFrom-Json }
        catch { Write-Status "$($sample.Title)的 JSON 报告无法读取，跳过此示例。"; continue }
        # A mismatched binary or database is not a class-specific failure.
        if ($report.git_revision -cne $Id.Substring(0,8) -or
            $report.sim.options.dbc.version_used -cne 'PTR' -or
            $report.sim.options.dbc.PTR.wow_version -cne $version) {
            throw '内核提交或测试服数据与目标版本不符，已停止切换。请查看 cache\smoke。'
        }
        if (@($report.sim.players).Count -ne 1 -or !$report.sim.players) {
            Write-Status "$($sample.Title)的报告缺少单个角色，跳过此示例。"
            continue
        }
        $actor = $report.sim.players[0]
        if ($actor.dbc.version_used -cne 'PTR' -or $actor.dbc.PTR.wow_version -cne $version) {
            throw '角色未使用预期的测试服版本，已停止切换。请查看 cache\smoke。'
        }
        $dps = [double]$actor.collected_data.dps.mean
        if ($actor.valid_fight_style -eq $false -or !($dps -gt 0) -or [double]::IsInfinity($dps)) {
            Write-Status "$($sample.Title)的战斗场景或伤害无效，跳过此示例。"
            continue
        }
        Write-Status "测试服 $version · $($sample.Title)试跑成功，内核提交、伤害及报告验证通过。"
        return
    }
    throw '没有示例通过测试服试跑，已停止切换。请检查 examples 和 cache\smoke。'
}

try {
    if ($CheckOnly) {
        $id = Get-UpstreamRevision
        if ($id -eq (Get-Revision 'active.txt') -and [IO.File]::Exists("$engines\$id\simc.exe")) {
            Write-Status "CURRENT $id"
        } else { Write-Status "AVAILABLE $id" }
        exit 0
    }
    [void][IO.Directory]::CreateDirectory($cache)
    try {
        $lock = [IO.File]::Open("$cache\update.lock",'OpenOrCreate','Write','None')
    } catch { throw '无法获取更新锁，请确认没有其他更新任务且当前目录可写。' }
    $logFile = Join-Path $cache ('update-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '.log')
    $current = Get-Revision 'active.txt'
    if ($Rollback) {
        $id = Get-Revision 'previous.txt'
        if (!$id -or $id -eq $current -or ![IO.File]::Exists("$engines\$id\simc.exe")) {
            throw '没有可回退的上一版内核。'
        }
        Test-Engine $id
    } else {
        Write-Status '正在检查 SimulationCraft 官方 midnight 分支。'
        $id = Get-UpstreamRevision
        if (![IO.File]::Exists("$engines\$id\simc.exe")) { New-Engine $id }
        elseif ($id -eq $current) { Write-Status "CURRENT $id"; exit 0 }
        else { Test-Engine $id }
    }
    if ($current -and $current -ne $id -and [IO.File]::Exists("$engines\$current\simc.exe")) {
        Set-Revision 'previous.txt' $current
    }
    Set-Revision 'active.txt' $id
    if ($Rollback) { Write-Status "ROLLED_BACK $id" } else { Write-Status "UPDATED $id" }
} catch {
    $message = 'ERROR ' + $_.Exception.Message
    if ($logFile) {
        try { [IO.File]::AppendAllText($logFile, "$message $($_.ScriptStackTrace)", $utf8) } catch {}
        $message += " 日志位于 $logFile"
    }
    Write-Output $message
    exit 1
} finally {
    if ($lock) { $lock.Dispose() }
}
