using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace SimCBot
{
    internal class RunSpec
    {
        public string Root, Profile, Mode, Style, Tier, Tool, Label, Batch, Revision;
        public HashSet<string> LockedSlots;
        public int MinimumSet;
        public string DisabledBuffs;
        internal RunSpec Copy() {return (RunSpec)MemberwiseClone();}
        public int Targets, Seconds, Iterations, Threads;
        public bool Fixed, Solo;
    }

    internal class RunResult
    {
        public string DirectoryPath, Player, Version, Mode, Commit, Tier, Style, Warning, Tool, Label, Batch, Spec;
        public string DisabledBuffs;
        public int Iterations, Targets, Seconds;
        public bool Fixed, Solo;
        public double Dps, ErrorPct, Duration;
    }

    internal static class Simulation
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly HashSet<string> Classes = Keys(
            "deathknight demonhunter druid evoker hunter mage monk paladin priest rogue shaman warlock warrior");
        private static readonly HashSet<string> Controlled = Keys(
            "ptr iterations target_error threads desired_targets max_time fight_style offline decorated_tooltips");
        private static readonly HashSet<string> FightStyles = Keys(
            "Patchwerk HecticAddCleave DungeonSlice LightMovement HeavyMovement CastingPatchwerk CleaveAdd");
        internal static readonly Dictionary<string,string> RaidBuffs = new Dictionary<string,string>{
            {"bloodlust","嗜血"},{"arcane_intellect","奥术智慧"},{"battle_shout","战斗怒吼"},{"mark_of_the_wild","野性印记"},
            {"power_word_fortitude","真言术：韧"},{"chaos_brand","混乱烙印"},{"mystic_touch","玄秘掌"},
            {"skyfury","天怒"},{"hunters_mark","猎人印记"},{"bleeding","流血"}
        };
        private const string UnsupportedFight = "当前专精不支持所选战斗场景，结果无效。请切换到“站桩输出”后重新模拟。";
        private static readonly HashSet<string> Options = Keys(
            "name source region server id level role spec specialization race professions position " +
            "timeofday zandalari_loa vulpera_tricks earthen_mineral action_list talents " +
            "class_talents class_talents+ spec_talents spec_talents+ hero_talents hero_talents+ " +
            "omnium_talents omnium_talents+ set_bonus set_bonus+ potion flask phial food augmentation " +
            "temporary_enchant head neck shoulders shoulder shirt chest back waist legs leg feet foot " +
            "wrist wrists hand hands finger1 finger2 ring1 ring2 trinket1 trinket2 main_hand off_hand tabard " +
            "bugs distance skill world_lag world_lag_stddev brain_lag brain_lag_stddev " +
            "cooldown_tolerance enable_spell_queue spell_queue_window summon_pet " +
            "fixed_time vary_combat_length optimal_raid seed warlock.soul_shards warlock.default_pet");

        private static HashSet<string> Keys(string names)
        {
            return new HashSet<string>(names.Split(' '), StringComparer.Ordinal);
        }

        // SimC tokenizes whitespace outside quotes and interprets bare tokens as files.
        // Recreate each approved assignment, never execute a user-supplied command line.
        internal static string BuildInput(RunSpec s)
        {
            if (s.Mode != "PTR" ||
                !FightStyles.Contains(s.Style) ||
                !new[] { "auto", "none", "2", "4" }.Contains(s.Tier) ||
                s.Targets < 1 || s.Targets > 100 || s.Seconds < 1 || s.Seconds > 7200 ||
                s.Iterations < 1 || s.Iterations > 10000000 || s.Threads < 1 || s.Threads > 256)
                throw new ArgumentException("请检查版本、战斗场景、套装和模拟参数。");
            // SimC truncates this add's duration to 5% of the requested seconds.
            if (s.Style == "CleaveAdd" && s.Seconds < 20)
                throw new ArgumentException("此场景需要至少 20 秒的战斗时长才能产生有效增援。");
            if (String.IsNullOrWhiteSpace(s.Profile))
                throw new ArgumentException("请先粘贴游戏内 /simc 导出的角色，或载入示例。");
            if (s.Profile.Length > 2 * 1024 * 1024)
                throw new ArgumentException("角色文本过长，请只保留一个角色及其装备和技能列表。");

            var input = new StringBuilder().AppendLine("ptr=1");
            string actor = null;
            int number = 0;
            using (var reader = new StringReader(Planner.Normalize(s.Profile.TrimStart('\uFEFF'))))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    number++;
                    line = line.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                    int split = line.IndexOf('=');
                    if (split < 1)
                        throw new ArgumentException("第 " + number + " 行缺少键值。请粘贴完整 /simc 文本，每行一个选项。");
                    string key = line.Substring(0, split).Trim().ToLowerInvariant();
                    string value = line.Substring(split + 1).Trim();
                    bool quoted = value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"';
                    if (quoted) value = value.Substring(1, value.Length - 2);
                    if (value.Contains("\"") || value.Contains("$(") || value.Any(Char.IsControl) ||
                        (!quoted && value.Any(Char.IsWhiteSpace)))
                        throw new ArgumentException("第 " + number + " 行格式不支持。每行只写一个选项，含空格的值请用双引号包住。");
                    if (Controlled.Contains(key) || (key == "region" && String.IsNullOrWhiteSpace(value)) ||
                        (s.Fixed && (key == "fixed_time" || key == "vary_combat_length")) ||
                        (s.Solo && key == "optimal_raid")) continue;
                    if (Classes.Contains(key))
                    {
                        if (actor != null) throw new ArgumentException("请一次只导入一个角色。");
                        if (String.IsNullOrWhiteSpace(value)) throw new ArgumentException("请填写角色名称。");
                        actor = key;
                    }
                    else if (!Options.Contains(key) &&
                             !Regex.IsMatch(key, @"\A(?:actions(?:\.[a-z0-9_]+)?\+?|apl_variable\.[a-z0-9_]+|gear_[a-z0-9_]+)\z"))
                        throw new ArgumentException("第 " + number + " 行不支持选项 “" + Short(key, 60) +
                            "”。请使用单角色 /simc 文本，不要包含文件、输出路径或批量指令。");
                    if (s.Tier != "auto" && (key == "set_bonus" || key == "set_bonus+")) continue;
                    input.Append(key).Append("=\"").Append(value).AppendLine("\"");
                }
            }
            if (actor == null)
                throw new ArgumentException("未找到职业和角色名称。请粘贴完整的 /simc 文本。");
            if (s.Tier != "auto")
            {
                input.Append("set_bonus=mid2_2pc=0/mid2_4pc=0/mid3_2pc=").Append(s.Tier == "none" ? "0" : "1")
                     .Append("/mid3_4pc=").AppendLine(s.Tier == "4" ? "1" : "0");
            }
            if (s.Fixed) input.AppendLine("fixed_time=1").AppendLine("vary_combat_length=0");
            if (s.Solo) input.AppendLine("optimal_raid=0");
            else if(!String.IsNullOrEmpty(s.DisabledBuffs))
                foreach(string key in s.DisabledBuffs.Split(',').Where(RaidBuffs.ContainsKey).Distinct())
                    input.Append("override.").Append(key).AppendLine("=0");
            input.AppendFormat(Inv, "iterations={0}\ntarget_error=0\nthreads={1}\nmax_time={2}\ndesired_targets={3}\nfight_style={4}\n",
                s.Iterations, s.Threads, s.Seconds, s.Targets, s.Style);
            return input.Append("offline=1\ndecorated_tooltips=0\njson=report.json,version=2\nhtml=report.html\noutput=summary.txt\n").ToString();
        }

        private static string Short(string value, int max)
        {
            return value.Length > max ? value.Substring(0, max) + "…" : value;
        }

        private static bool UnsupportedFightMessage(string message)
        {
            return message != null && message.IndexOf("does not support fight style", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void Execute(string exe, string dir, Action<string> progress, CancellationToken token)
        {
            using (var log = new StreamWriter(Path.Combine(dir, "log.txt"), false, Utf8))
            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo(exe, "run.simc") {
                    WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Utf8, StandardErrorEncoding = Utf8
                };
                var sync = new object();
                string latest = null, error = null;
                bool unsupported = false;
                Exception logFailure = null;
                var count = new Regex(@"\]\s+(\d+)/(\d+)");
                DataReceivedEventHandler receive = delegate(object sender, DataReceivedEventArgs e)
                {
                    if (String.IsNullOrWhiteSpace(e.Data)) return;
                    lock (sync)
                    {
                        if (logFailure != null) return;
                        try { log.WriteLine(e.Data); }
                        catch (IOException ex) { logFailure = ex; return; }
                        if (UnsupportedFightMessage(e.Data)) unsupported = true;
                        if (e.Data.StartsWith("Error", StringComparison.OrdinalIgnoreCase))
                            error = Short(e.Data, 400);
                        var m = count.Match(e.Data);
                        if (m.Success)
                        {
                            int current, total;
                            if (Int32.TryParse(m.Groups[1].Value, out current) && Int32.TryParse(m.Groups[2].Value, out total) && total > 0)
                                latest = String.Format(Inv, "模拟中  {0:0}%  ·  {1} / {2}", current * 100.0 / total, current, total);
                        }
                    }
                };
                process.OutputDataReceived += receive;
                process.ErrorDataReceived += receive;
                token.ThrowIfCancellationRequested();
                var timer = Stopwatch.StartNew();
                process.Start();
                try
                {
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    while (!process.WaitForExit(200))
                    {
                        token.ThrowIfCancellationRequested();
                        if (timer.Elapsed.TotalHours >= 2)
                            throw new TimeoutException("单次模拟超过两小时，已停止。请减少迭代次数后重试。");
                        string status;
                        lock (sync)
                        {
                            if (logFailure != null) throw logFailure;
                            status = latest;
                            latest = null;
                        }
                        if (status != null && progress != null) progress(status);
                    }
                    process.WaitForExit(); // Drain both redirected streams before reading the reports.
                }
                finally
                {
                    if (!process.HasExited)
                    {
                        try { process.Kill(); } catch (InvalidOperationException) { }
                        process.WaitForExit();
                    }
                }
                token.ThrowIfCancellationRequested();
                if (logFailure != null) throw logFailure;
                if (unsupported) throw new InvalidDataException(UnsupportedFight);
                if (process.ExitCode != 0 || error != null)
                    throw new InvalidOperationException("内核运行失败。" + (error ?? "退出码 " + process.ExitCode) +
                        "\n详细日志见 " + Path.Combine(dir, "log.txt"));
            }
        }

        private static object Field(object obj, string name)
        {
            var map = obj as Dictionary<string, object>;
            object value;
            return map != null && map.TryGetValue(name, out value) ? value : null;
        }

        private static RunResult ReadReport(RunSpec s, string dir, string commit, JavaScriptSerializer json)
        {
            var html = new FileInfo(Path.Combine(dir, "report.html"));
            if (!html.Exists || html.Length == 0)
                throw new InvalidDataException("未生成网页报告，请检查 " + Path.Combine(dir, "log.txt"));
            // SimC's offline flag still embeds talent trees hosted on Raidbots.
            // Keep the native talent tables and charts. Block automatic remote requests.
            string page = File.ReadAllText(html.FullName, Utf8);
            page = Regex.Replace(page, @"<iframe\b[^>]*>\s*</iframe>", "", RegexOptions.IgnoreCase);
            const string policy = "<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'unsafe-inline' 'unsafe-eval'; style-src 'unsafe-inline'; img-src data: blob:; font-src data:; base-uri 'none'; form-action 'none'\">";
            page = page.Replace("<head>", "<head>\n" + policy);
            var report = json.DeserializeObject(File.ReadAllText(Path.Combine(dir, "report.json"), Utf8));
            var sim = Field(report, "sim");
            var options = Field(sim, "options");
            var dbc = Field(options, "dbc");
            string mode = (string)Field(dbc, "version_used");
            string version = mode == null ? null : (string)Field(Field(dbc, mode), "wow_version");
            if (mode != s.Mode || String.IsNullOrEmpty(version))
                throw new InvalidDataException("内核返回的游戏版本与本次选择不符，请检查内核版本。");
            var players = Field(sim, "players") as object[];
            if (players == null || players.Length != 1)
                throw new InvalidDataException("无法在报告中找到单个角色，请检查输入。");
            var player = players[0];
            // A successful exit and a positive DPS can still accompany an unsupported encounter.
            var entries = Field(report, "logs") as object[];
            if (Object.Equals(Field(player, "valid_fight_style"), false) ||
                (entries != null && entries.Any(entry => UnsupportedFightMessage(
                    entry as string ?? Field(entry, "message") as string))))
                throw new InvalidDataException(UnsupportedFight);
            var damage = Field(Field(player, "collected_data"), "dps");
            if (Field(damage, "mean") == null)
                throw new InvalidDataException("报告缺少每秒伤害统计，请检查专精、装备和技能列表。");
            double dps = Convert.ToDouble(Field(damage, "mean"), Inv);
            double std = Convert.ToDouble(Field(damage, "mean_std_dev"), Inv);
            string warning = "";
            if (entries != null && entries.Length > 0)
            {
                var first = entries[0];
                warning = Short(Convert.ToString(Field(first, "message"), Inv), 130);
                if ((string)Field(first, "level") == "implementation_not_yet_verified")
                    warning = "内核提示部分效果待验证 · " + Short(warning.Split(':')[0], 75);
                if (entries.Length > 1) warning += "（共 " + entries.Length + " 条）";
            }
            ChineseReport.Save(dir,report,page,s.Iterations);
            return new RunResult {
                DirectoryPath = dir, Player = (string)Field(player, "name"), Version = version, Mode = mode,
                Commit = commit, Tier = s.Tier, Style = s.Style, Warning = ChineseReport.Warning(warning), Iterations = s.Iterations,
                Fixed = s.Fixed, Solo = s.Solo, DisabledBuffs=s.DisabledBuffs,
                Targets = Convert.ToInt32(Field(options, "desired_targets") ?? s.Targets, Inv),
                Seconds = Convert.ToInt32(Field(options, "max_time") ?? s.Seconds, Inv),
                Dps = dps, ErrorPct = dps > 0 ? 196 * std / dps : 0,
                Tool=s.Tool, Label=s.Label, Batch=s.Batch, Spec=Planner.Identify(s.Profile)
            };
        }

        // A probe never opens the current character or creates a history entry.
        internal static bool Probe(RunSpec s,string dir,string version,CancellationToken cancel)
        {
            string input=BuildInput(s);
            input=input.Substring(0,input.LastIndexOf("html=report.html",StringComparison.Ordinal));
            string file=Path.Combine(dir,"report.json");
            File.WriteAllText(file,"",Utf8);
            File.WriteAllText(Path.Combine(dir,"run.simc"),input,Utf8);
            Execute(Path.Combine(s.Root,"engines",s.Revision,"simc.exe"),dir,null,cancel);
            var report=new JavaScriptSerializer {MaxJsonLength=67108864}.DeserializeObject(File.ReadAllText(file,Utf8));
            var sim=Field(report,"sim");
            var players=Field(sim,"players") as object[];
            var dbc=Field(Field(sim,"options"),"dbc");
            if((string)Field(report,"git_revision")!=s.Revision.Substring(0,8)||
               (string)Field(dbc,"version_used")!="PTR"||(string)Field(Field(dbc,"PTR"),"wow_version")!=version)
                throw new IOException("内核与测试服数据版本不符。");
            if(players==null||players.Length!=1||Object.Equals(Field(players[0],"valid_fight_style"),false))return false;
            double dps=Convert.ToDouble(Field(Field(Field(players[0],"collected_data"),"dps"),"mean"),Inv);
            return dps>0&&!Double.IsInfinity(dps);
        }

        public static RunResult Run(RunSpec spec, Action<string> progress, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            string input = BuildInput(spec);
            string root = Path.GetFullPath(spec.Root);
            string commit = spec.Revision ?? File.ReadAllText(Path.Combine(root, "active.txt")).Trim();
            if (!Regex.IsMatch(commit, @"\A[a-f0-9]{40}\z"))
                throw new InvalidDataException("内核版本标记无效，请检查 active.txt。");
            string exe = Path.Combine(root, "engines", commit, "simc.exe");
            if (!File.Exists(exe)) throw new FileNotFoundException("未找到 simc.exe，请将整个程序包解压后再运行。");
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", Inv) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string dir = Path.Combine(root, "reports", stamp);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "profile.simc"), spec.Profile, Utf8);
            File.WriteAllText(Path.Combine(dir, "run.simc"), input, Utf8);
            if (progress != null) progress("正在加载" + ChineseReport.Mode(spec.Mode) + "内核…");
            var watch = Stopwatch.StartNew();
            Execute(exe, dir, progress, cancel);
            if (progress != null) progress("正在读取模拟报告…");
            var json = new JavaScriptSerializer { MaxJsonLength = 67108864 };
            RunResult result = ReadReport(spec, dir, commit, json);
            result.Duration = watch.Elapsed.TotalSeconds;
            cancel.ThrowIfCancellationRequested();
            File.WriteAllText(Path.Combine(dir, "result.tmp"), json.Serialize(result), Utf8);
            File.Move(Path.Combine(dir, "result.tmp"), Path.Combine(dir, "result.json"));
            return result;
        }

        public static List<RunResult> History(string root,string batch=null)
        {
            var history = new List<RunResult>();
            string reports = Path.Combine(Path.GetFullPath(root), "reports");
            if (!Directory.Exists(reports)) return history;
            var json = new JavaScriptSerializer();
            foreach (string dir in Directory.GetDirectories(reports).OrderByDescending(x => x, StringComparer.Ordinal))
            {
                string record = Path.Combine(dir, "result.json");
                if (!File.Exists(record)) continue;
                try
                {
                    RunResult result = json.Deserialize<RunResult>(File.ReadAllText(record, Utf8));
                      if (result == null || result.Mode!="PTR" || String.IsNullOrEmpty(result.Player) || String.IsNullOrEmpty(result.Version) ||
                        !Regex.IsMatch(result.Commit ?? "", @"\A[a-f0-9]{40}\z")) continue;
                    result.DirectoryPath = dir; // Allow moving the whole portable installation.
                    if(batch!=null && result.Batch!=batch)continue;
                    history.Add(result);
                    if (history.Count >= (batch==null?100:128)) break;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
                catch (FormatException) { }
                catch (OverflowException) { }
            }
            return history;
        }
    }
}
