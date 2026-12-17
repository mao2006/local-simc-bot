# SimCBot 2.1 · Windows x64 测试服专用版构建与测试

以下步骤重建本次发布使用的桌面程序和 SimulationCraft 命令行内核。2.1 的开发验证、桌面运行和内核切换检查均使用测试服（PTR）。随包提交 `32e64b42` 对应测试服 `12.2.0.71509`。若只想使用现有程序或同步内核，请按 `README.md` 操作，日常同步无需重新构建或打包前端。

## 构建前准备

- 将 `SimCBot-source.zip` 解压到较短、可写的本地路径。在包含 `Build-App.ps1` 的源码根目录打开 64 位 PowerShell，使用一个干净的源码副本，预留至少 3 GB 空闲空间。
- 准备 Windows PowerShell 5.1 或 PowerShell 7、.NET Framework 4.8（含 `csc.exe` 和 WPF 程序集）及 Windows 自带的 `tar.exe`。在允许执行本地脚本的环境中运行。若系统拦截脚本，请核对文件来源并遵守设备的脚本执行策略。
- 提前安装 [w64devkit](https://github.com/skeeto/w64devkit/releases)，本次构建使用 2.11.0。将其解压到 `%LOCALAPPDATA%\Programs\w64devkit`，或把含有 `cmake.exe`、`ninja.exe` 和 `g++.exe` 的 `bin` 目录加入 `PATH`。
- 可选的报告交互测试和中文词表生成需要 Node.js 20 或更高版本。使用随包词表构建桌面程序无需 Node.js。备齐源码和工具后，可离线构建，无需 Git、Qt、Visual Studio 或 .NET SDK。

源码包内的 `simc-32e64b4263ac9e6602d8542450f354f6b03a44f4.tar.gz` 对应 [上游提交 32e64b42](https://github.com/simulationcraft/simc/commit/32e64b4263ac9e6602d8542450f354f6b03a44f4)。若使用单独的项目检出目录，请事先备好[同一提交的源码归档](https://codeload.github.com/simulationcraft/simc/tar.gz/32e64b4263ac9e6602d8542450f354f6b03a44f4)和对应的 MinGW 运行库许可。下列摘要针对随包归档，公开下载的归档如有不同，请确认来源及内容后再继续。

## 重建初始内核

以下代码块按顺序在同一个 PowerShell 会话运行。先核对 SHA-256，再解压到新的 `upstream` 目录。脚本会修改解压副本，保留原始归档。

```powershell
$ErrorActionPreference = 'Stop'
$sha = '32e64b4263ac9e6602d8542450f354f6b03a44f4'
$archive = "simc-$sha.tar.gz"
$expected = '9922BFF9FD18CADA69FADF16E7A3FAB33C350400621EBE6D4A0E6F5C8A3CF63F'
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $expected) {
    throw '上游源码归档的 SHA-256 不匹配。'
}
New-Item -ItemType Directory -Path upstream | Out-Null
& "$env:SystemRoot\System32\tar.exe" -xzf $archive -C upstream --strip-components=1
if ($LASTEXITCODE -ne 0) { throw '源码解压失败。' }
.\scripts\Build-Engine.ps1 -Source upstream -Build build -Commit $sha -Jobs 6
```

产物为 `build\simc.exe`。内存不足可将最后一行改为 `-Jobs 2` 单独重试。构建脚本使用 CMake、Ninja 和 GCC，关闭联网、Qt 界面和上游测试目标，静态链接 Release 版命令行内核。随本版提供的本地修改包括将提交号定义限定在 `git_info.cpp`、启用预编译头并排除 `fmt/format.cpp`、为 MinGW 下的 HTML 数字格式提供标准区域设置回退。职业模拟逻辑保持上游实现。

## 构建桌面程序并组装目录

```powershell
.\Build-App.ps1
$app = 'dist\SimCBot'
$engine = Join-Path $app "engines\$sha"
New-Item -ItemType Directory -Path $engine -Force | Out-Null
Copy-Item -Path 'build\simc.exe','upstream\SpellDataDump\build_info*.txt',
    'upstream\README.md','upstream\COPYING','upstream\LICENSE*',
    'COPYING.MinGW-w64-runtime.txt' -Destination $engine
Copy-Item -LiteralPath 'README.md','COPYING' -Destination $app
Set-Content -LiteralPath "$app\active.txt" -Encoding ASCII -NoNewline -Value $sha
Set-Content -LiteralPath "$app\update-mode.txt" -Encoding ASCII -NoNewline -Value 'offline'
```

现在可双击 `dist\SimCBot\SimCBot.exe`。以上步骤显式选择离线启动，便于断网重建和测试。要恢复发布包的默认行为，可在“内核更新”勾选“启动时检查更新”。

`Build-App.ps1` 编译 `src` 下的 C# 文件，将界面、`Names.zh.tsv`、`Client.zh.tsv`、报告样式和交互脚本嵌入可执行文件，并复制 PowerShell 脚本、示例和示例目录表。只修改前端时重新运行 `.\Build-App.ps1` 即可。该脚本不编译内核，也不写入版本指针。

### 桌面模块和内核版本

- `App.cs` 和 `Workbench.cs` 负责示例、导入、版本提示、配装分栏和模拟设置。`Simulation.cs` 拒绝非 PTR 模式，写入唯一的 `ptr=1`，并核对内核返回的数据版本。历史列表只读取 PTR 记录，旧版正式服记录保留在磁盘上。
- `examples\catalog.tsv` 列出 13 个职业、32 个专精。优先加载 `职业_专精_PTR.simc`，缺少专用文件时使用目录表指定的示例。随包提交有 30 个示例可试跑，其中痛苦术士、防护战士的部分天赋节点未匹配。平衡德鲁伊、狂徒潜行者默认循环暂不可用。8 个没有示例的专精（7 个治疗专精和增辉唤魔师）标为未验证。已知的默认循环限制只在内核提交号以 `32e64b42` 开头时启用。切换提交后要重新验证可用性。
- `Planner.cs` 根据来源、锁定栏位和互斥规则生成方案。`ItemEditor.cs` 复制调整装备，`UpgradeInfo.cs` 读取插件导出的升级材料、货币和部位最高装等。`Bonuses.cs` 提供消耗品与宝典选项，宝典分组参考 `engine/dbc/generated/trait_data_ptr.inc` 的第 6 类天赋树。
- `ItemSearch.cs` 的部分示例装等来自提交 `32e64b42` 的 PTR 报告。第三季试穿用的职业、物品编号和部位来自 `item_set_bonus_ptr.inc` 与 `item_data_ptr.inc`。这些映射和套装件数规则需要随适配版本单独复核。
- `ChineseReport.cs` 和 `ReportExtras.cs` 生成单份中文报告，`Comparison.cs` 生成含相对链接的整批比较网页。内核同步不会更新前端、示例、预设、装备数据或词表。修改嵌入资源后请重新构建桌面程序。

### 可选的简体中文客户端词表生成

常规构建直接使用 `src\Client.zh.tsv`。需要复核或重建词表时，从 [wago.tools](https://wago.tools/) 准备相同版本的简体中文（`zhCN`）客户端 CSV。`scripts\Build-Names.cjs` 当前按 `12.2.0.71509` 读取以下四个文件。

| CSV 文件 | 用途 |
| --- | --- |
| `Spell-zhCN-12.2.0.71509.csv` | 技能、效果和天赋节点名称 |
| `ItemSparse-zhCN-12.2.0.71509.csv` | 物品名称 |
| `TraitSubTree-zhCN-12.2.0.71509.csv` | 英雄天赋树名称 |
| `CurrencyTypes-zhCN-12.2.0.71509.csv` | 货币名称 |

将文件保存在 `.\db2`。脚本读取同版本上游生成文件 `sc_spell_data_ptr.inc`、`item_data_ptr.inc` 和 `trait_data_ptr.inc`，按编号和可唯一匹配的键生成词表。以下命令将结果写入临时文件，便于与随包词表比较。

```powershell
node .\scripts\Build-Names.cjs .\db2 .\upstream\engine\dbc\generated .\Client.review.tsv
if ($LASTEXITCODE -ne 0) { throw '客户端词表生成失败。' }
Get-FileHash -LiteralPath '.\Client.review.tsv','.\src\Client.zh.tsv' -Algorithm SHA256
```

附魔名称单独参考同版本的 `SpellItemEnchantment` 表，以上脚本不会读取该表。`src\Names.zh.tsv` 还包括本地译名和模拟器内部事件说明。报告优先使用可匹配的客户端名称，缺少唯一匹配时可显示本地译名、编号或序号。更新词表时请先核对差异、冲突项和版本提示，再替换资源并重新编译。更换客户端版本还需同步调整生成脚本的数据版本和校验条件。

### 可选的掉落手册生成

`Journal.cs` 读取程序内嵌的 `src\Loot.zh.tsv`，按物品编号连接简体中文客户端词表。重建时，在前面的 `db2` 目录补齐同一测试服版本的 `JournalTier.csv`、`JournalTierXInstance.csv`、`JournalInstance.csv`、`JournalEncounter.csv`、`JournalEncounterItem.csv`。也可使用带 `-zhCN-12.2.0.71509` 后缀的文件名。手册版本应与物品表和 `item_data_ptr.inc` 一致。

```powershell
node .\scripts\Build-Loot.cjs .\db2 .\db2 .\upstream .\src\Loot.zh.tsv --check
if ($LASTEXITCODE -ne 0) { throw '手册与随包数据不一致。' }
```

去掉 `--check` 可写入第四个参数指定的文件。结果按区域、首领、物品编号、装备部位排列，本版本有 564 条不同来源、549 个物品编号。运行时只读取内嵌数据，不下载手册。

## 离线测试

### 候选组合与真实内核

```powershell
.\tests\Test-Planner.ps1 -ProgramDir .\dist\SimCBot
```

脚本在 `.work\plancheck` 下建立独立目录，使用当前源码编译测试程序，复制指定程序目录中的活动内核和示例。它检查示例目录、中文专精和 PTR 输入格式，验证插件文本清理、候选去重、双栏位替换和锁定、宝库复制互斥、天赋与消耗品组合、批次上限和输入限制。随后运行 4 个猎人配装方案和 3 个武僧掉落方案，全部使用 PTR，核对 `run.simc`、实际数据版本、装备、宠物输出、坦克统计、报告和历史。测试结束后保留报告供检查。目录校验不会把全部示例逐个交给内核运行。

### 桌面流程

用新的测试目录，避免让模拟记录混入平时使用的程序目录。以下命令使用已组装的 `SimCBot.exe` 和内核。

```powershell
if (Test-Path -LiteralPath '.\smoke') { throw '请使用一个尚不存在的测试目录。' }
Copy-Item -LiteralPath '.\dist\SimCBot' -Destination '.\smoke' -Recurse
$f = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$flags = @(
    '/nologo', '/target:exe', '/platform:x64', '/codepage:65001',
    '/reference:System.Xaml.dll',
    "/reference:$f\WPF\PresentationFramework.dll",
    "/reference:$f\WPF\PresentationCore.dll",
    "/reference:$f\WPF\WindowsBase.dll",
    '/out:smoke\DesktopTest.exe'
)
& "$f\csc.exe" @flags tests\DesktopTest.cs
if ($LASTEXITCODE -ne 0) { throw '桌面测试程序编译失败。' }
.\smoke\DesktopTest.exe
if ($LASTEXITCODE -ne 0) { throw '桌面流程测试失败。' }
```

请使用不含已有报告的干净目录。测试检查全部职业示例的加载、内核版本与专精状态、预览及停止按钮、升级材料面板、连续复制宝库装备、配装优化、手册筛选、双栏掉落评估、快速模拟、报告备份、历史搜索和设置恢复。预期产生 12 份测试服记录。另有 32 个随包专精示例由 `SpecProbe.cs` 独立复测，校验取消操作和按版本读取的结果，复测不写入历史。换用其他提交后需确认测试预期仍然有效。

### 可选的报告测试

在桌面测试之后运行。脚本利用 Node.js 内置模块，在最近两份报告中核对 JSON 数据、技能占比、中文摘要、导航、施法记录和交互行为。它还会读取整批比较网页，逐行切换基准，检查相对链接、差值、颜色、区间提示、筛选和汇总。若某批含多套天赋，会分别验证每个天赋分组。

```powershell
node .\tests\ReportTest.js .\smoke\reports
if ($LASTEXITCODE -ne 0) { throw '报告测试失败。' }
```

### 手动复核新功能

先完成上面的报告测试，再从 `smoke` 中启动桌面程序。以下步骤会添加记录。各次模拟的有效参数以 `run.simc` 和 `report.json` 为准。

1. **测试服与天赋**　分别导入版本号匹配和不匹配的 `# WoW` 插件文本。确认版本不同会显示提示，两次预览都只有一条 `ptr=1`。在快速模拟或高级模拟切换一套已保存天赋，确认预览只保留一套生效的完整天赋，编辑框仍为原文。用随包内核载入平衡德鲁伊，确认默认循环不能启动，添加非空 `actions=wrath` 后可试跑。
2. **场景**　用奥术法师示例分别预览站桩输出、地下城片段、频繁增援、轻度移动、高频移动、目标施法和单怪增援。地下城片段的时长应为 360 秒，单怪增援输入 19 秒应报错，20 秒可提交。若内核返回 `valid_fight_style=false` 或提示专精不支持该场景，预期不生成成功记录，不能进入排名。
3. **装备与来源**　导入带背包和宝库分段的角色。连续两次复制修改宝库戒指，核对 `# [宝库复制]` 单条标记、指定栏位及锁定。勾选不同部位的宝库奖励和复制件，确认每个组合最多含一件宝库奖励。普通手动候选不受该标记影响。
4. **强化和试穿**　导入含 `upgrade_currencies` 和 `slot_high_watermarks` 注释的角色，在“强化”核对余额、当前装等和角色、账号最高装等。载入无此数据的示例后，面板应收起。选择“第三季套装”试穿本职业装备，核对装等和物品编号。另用“覆盖装备效果”选择第三赛季四件套，确认只覆盖套装效果，物品行保持原样。
5. **高精度与整批报告**　在配装优化添加装备、消耗品、宝典和一套有效的备选天赋。填 100 次，勾选“高精度比较”，预览应为每组 400 次。完成后点“整批报告”，检查 `reports\方案比较-批次编号.html`。切换基准，按天赋和“只看提升”组合筛选，核对最佳方案、差值、约 95% 置信区间提示，再恢复当前配置为基准。保留报告子目录，用 `node .\tests\ReportTest.js .\smoke\reports --comparison-only` 单独复核比较网页。

## 可选的联网检查与内核维护

联网时可运行 `.\smoke\DesktopTest.exe --online`。这条命令只检查 GitHub 版本，不编译或切换内核。

实际同步由程序目录内的 `scripts\Update-Engine.ps1` 处理。`-CheckOnly` 查询官方 `midnight` 分支，`-Jobs 2` 可用较低并发执行同步，`-Rollback` 离线验证并切换到上一版。脚本以其上级目录为安装目录，请从组装好的程序副本调用。更新会执行上游构建文件并试跑新程序，只在信任此来源时操作。

切换前，脚本从 `examples\catalog.tsv` 中选择公开示例，优先使用 PTR 专用文件，依次尝试不同职业。每次用单线程、12 次模拟、45 秒站桩场景和 `ptr=1`，单次进程最多等待 30 秒，整个试跑阶段的时间预算为 90 秒。示例失败时可继续尝试其他示例。提交号、内核或角色的 PTR 版本不匹配会直接终止。

至少一个示例的单角色报告、场景、正值 DPS、HTML、JSON 和文本摘要通过检查后，脚本才会切换 `active.txt`，并在有可用旧版时记录 `previous.txt`。排错可查看 `cache\update-*.log` 和 `cache\smoke` 中每次尝试的输出。该检查不涵盖所有专精和完整桌面流程。

## 授权与再分发

前端和脚本按 GNU GPL 第 3 版提供，许可全文见 `COPYING`。内核和示例遵循上游许可，第三方组件的许可见上游 `README.md`、`COPYING`、`LICENSE*` 及 `COPYING.MinGW-w64-runtime.txt`。分发二进制时请保留版权和许可声明，并按许可要求提供与实发版本对应的完整源码、构建脚本和修改说明。同步到其他提交后，应保留与该版本相符的上游源码归档，初始源码包仅对应本次发布。
