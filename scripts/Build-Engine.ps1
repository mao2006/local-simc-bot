# Build an unpacked SimulationCraft source tree using Windows PowerShell or pwsh.
# Applies the Windows build adjustments in place. -PrepareOnly skips CMake.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string]$Commit,
    [string]$Build,
    [ValidateRange(1,64)][int]$Jobs = [Math]::Min(8,[Environment]::ProcessorCount),
    [switch]$PrepareOnly
)
$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)
[Console]::OutputEncoding = $utf8
$Source = (Get-Item -LiteralPath $Source).FullName
$shortId = $Commit.Substring(0,8).ToLowerInvariant()

# The codeload archive has no .git. Scope the revision define to git_info.cpp
# so revision changes alone do not invalidate every object and the PCH.
$cmakeFile = Join-Path $Source 'CMakeLists.txt'
$old = [IO.File]::ReadAllText($cmakeFile)
$version = "set(GIT_BRANCH midnight)" + [Environment]::NewLine + "set(GIT_COMMIT_HASH $shortId)" + [Environment]::NewLine
if ($old.Contains('### Git Hash')) {
    $new = $old -replace '(?s)### Git Hash.*?(?=# link in all)', $version
} else {
    $new = $old -replace 'set\(GIT_COMMIT_HASH [0-9a-f]{8}\)', "set(GIT_COMMIT_HASH $shortId)"
}
if (!$new.Contains("set(GIT_COMMIT_HASH $shortId)") -or !$new.Contains('add_subdirectory(engine)')) {
    throw '上游 CMake 格式已更改，无法写入内核版本。'
}
if (!$new.Contains('target_precompile_headers(engine')) {
    $new = $new.Replace('add_subdirectory(engine)', ('add_subdirectory(engine)' + [Environment]::NewLine +
        'target_precompile_headers(engine PRIVATE engine/simulationcraft.hpp)'))
}
if (!$new.Contains('engine/lib/fmt/format.cpp DIRECTORY engine')) {
    $new += [Environment]::NewLine +
        'set_source_files_properties(engine/lib/fmt/format.cpp DIRECTORY engine PROPERTIES SKIP_PRECOMPILE_HEADERS ON)' +
        [Environment]::NewLine
}
if ($new -cne $old) { [IO.File]::WriteAllText($cmakeFile, $new, $utf8) }
$module = Join-Path $Source 'engine\CMakeLists.txt'
$old = [IO.File]::ReadAllText($module)
$new = $old.Replace('target_compile_definitions(engine PRIVATE "SC_GIT_REV=',
                    'set_property(SOURCE util/git_info.cpp APPEND PROPERTY COMPILE_DEFINITIONS "SC_GIT_REV=')
if ($new -cne $old) { [IO.File]::WriteAllText($module, $new, $utf8) }

# The MinGW C++ runtime can reject both spellings of en_US, leaving empty HTML.
$html = Join-Path $Source 'engine\report\report_html_sim.cpp'
$old = [IO.File]::ReadAllText($html)
$new = $old.Replace('std::locale( "en_US.utf8" )','std::locale::classic()')
if ($new -cne $old) { [IO.File]::WriteAllText($html, $new, $utf8) }
if ($PrepareOnly) { return }
if (!$Build) { throw '编译需要指定 -Build 目录。' }

$kit = Join-Path $env:LOCALAPPDATA 'Programs\w64devkit\bin'
if (Test-Path -LiteralPath "$kit\g++.exe") { $env:Path = "$kit;$env:Path" }
foreach ($tool in 'cmake.exe','ninja.exe','g++.exe') {
    if (!(Get-Command $tool -CommandType Application -ErrorAction SilentlyContinue)) {
        throw "未找到 $tool。请安装带有 CMake、Ninja 和新版 GCC 的 w64devkit 并将 bin 目录加入 PATH。"
    }
}
$configure = @('-G','Ninja','-S',$Source,'-B',$Build,'-DCMAKE_CXX_COMPILER=g++',
    '-DBUILD_GUI=OFF','-DBUILD_TESTING=OFF','-DSC_NO_NETWORKING=ON','-DCMAKE_BUILD_TYPE=Release',
    '-DCMAKE_CXX_FLAGS_RELEASE=-O2 -DNDEBUG -Wa,-mbig-obj','-DCMAKE_EXE_LINKER_FLAGS=-static -s')
$cacheFile = Join-Path $Build 'CMakeCache.txt'
if (Test-Path -LiteralPath $cacheFile) {
    $cacheHome = 'CMAKE_HOME_DIRECTORY:INTERNAL=' + $Source.Replace('\','/')
    if ([IO.File]::ReadAllLines($cacheFile) -notcontains $cacheHome) { $configure += '--fresh' }
}
& cmake.exe @configure
if ($LASTEXITCODE -ne 0) { throw 'CMake 配置失败。' }
& cmake.exe --build $Build --target simc --parallel $Jobs
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath "$Build\simc.exe")) {
    throw '内核编译失败。内存不足时可尝试以 -Jobs 2 重新运行。'
}
