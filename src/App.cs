using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("SimCBot")]
[assembly: AssemblyProduct("SimCBot")]
[assembly: AssemblyVersion("2.1.0.0")]
namespace SimCBot
{
    internal sealed partial class Desktop
    {
        internal readonly Window Window;
        readonly string root = AppDomain.CurrentDomain.BaseDirectory;
        readonly TextBox profile;
        readonly ComboBox tier, fight, targets, seconds, iterations, threads;
        readonly CheckBox autoCheck, autoUpdate;
        readonly ListView rows;
        readonly Encoding utf8 = new UTF8Encoding(false);
        string previousSeconds = "300", previousTargets = "1", current="", previous="", nav;
        bool updating, checking, closing;
        CancellationTokenSource job;
        RunResult last;
        List<RunResult> runs = new List<RunResult>();

        T Get<T>(string name) where T : class
        {
            var control = Window.FindName(name) as T;
            if (control == null) throw new InvalidDataException("组件缺失 " + name);
            return control;
        }
        TextBlock Text(string name) { return Get<TextBlock>(name); }
        Button Btn(string name) { return Get<Button>(name); }
        string Here(params string[] parts) { return Path.Combine(root, Path.Combine(parts)); }
        static Brush Ink(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }
        static string Short(string sha) { return String.IsNullOrEmpty(sha) ? "未安装" : sha.Substring(0,8); }
        void Say(string msg) { Text("Status").ToolTip = Text("Status").Text = msg; }
        void Click(string name, Action fn)
        {
            Btn(name).Click += delegate { try { fn(); } catch(Exception e) { Alert(e.Message); } };
        }
        void Alert(string msg)
        {
            Say(msg.Split('\n')[0]);
            MessageBox.Show(Window, msg, "SimCBot", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        static void Set(ComboBox box, int value, params int[] options)
        {
            foreach(int x in options.Distinct().OrderBy(x=>x)) box.Items.Add(x.ToString());
            box.SelectedItem = value.ToString();
            box.Text = value.ToString();
        }
        static int Number(ComboBox box, string label, int min, int max)
        {
            int v;
            if(!Int32.TryParse(box.Text, out v) || v<min || v>max)
                throw new ArgumentException(label + "请填写 " + min + " 至 " + max + " 的整数。");
            return v;
        }
        static string Tag(ComboBox box) { return (string)((ComboBoxItem)box.SelectedItem).Tag; }
        static void Pick(ComboBox box, string value)
        {
            box.SelectedIndex = 0;
            foreach(ComboBoxItem item in box.Items) if ((string)item.Tag == value) box.SelectedItem = item;
        }
        static string TierName(string key)
        {
            return key=="4" ? "第三季四件" : key=="2" ? "第三季两件" : key=="none" ? "关闭套装" : "按装备";
        }
        string Revision(string file)
        {
            if (!File.Exists(Here(file))) return "";
            var s=File.ReadAllText(Here(file)).Trim();
            if (!Regex.IsMatch(s, @"^[a-f0-9]{40}$") || !File.Exists(Here("engines",s,"simc.exe"))) return "";
            return s;
        }
        string DataVersion(string file)
        {
            string path=Here("engines",current,file);
            if(!File.Exists(path)) return "未知";
            var m=Regex.Match(File.ReadAllText(path),@"\b\d+\.\d+\.\d+\.\d+\b");
            return m.Success ? m.Value : "未知";
        }
        void RefreshBuild()
        {
            current=Revision("active.txt");
            previous=Revision("previous.txt");
            Text("Commit").Text=Short(current);
            Text("Build").Text="本地内核   "+Short(current);
            Get<System.Windows.Shapes.Ellipse>("Dot").Fill=Ink(current.Length==0?"#FFB15A":"#65E5BC");
            Text("PTRBuild").Text=DataVersion("build_info_ptr.txt");
            Btn("Rollback").ToolTip=previous.Length==0?"目前没有上一版":("切换到 "+Short(previous));
            VersionChanged();
            RefreshButtons();
        }
        string tool="Quick", parseError="";
        readonly string[] tools={"Quick","Gear","Drops","Advanced"};
        string[][] library;
        List<RunResult> recent=new List<RunResult>(), displayed=new List<RunResult>();
        ListView active;
        bool ready, loading;
        string previousPlayer="";
        ComboBox Box(string key){return Get<ComboBox>(key);}
        bool Checked(string key){return Get<System.Windows.Controls.Primitives.ToggleButton>(key).IsChecked==true;}
        void Show(string key,bool visible){Get<FrameworkElement>(key).Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
        bool Comparing {get{return tool=="Gear"||tool=="Drops";}}
        bool KnownRevision {get{return current.StartsWith("32e64b42",StringComparison.Ordinal);}}
        static bool DefaultUnavailable(string key){return key=="druid_balance"||key=="rogue_outlaw";}
        static bool SampleLimited(string key){return key=="warlock_affliction"||key=="warrior_protection";}
        static readonly HashSet<string> NoSample=new HashSet<string>{
            "druid_restoration","evoker_preservation","evoker_augmentation","monk_mistweaver",
            "paladin_holy","priest_discipline","priest_holy","shaman_restoration"
        };
        string blockedReason="";
        void CatalogStatus(){
            int classes=library.Select(x=>x[0]).Distinct().Count();
            Text("CatalogHint").Text=classes+" 个职业    /    "+library.Length+" 个专精示例    /    测试服专用";
            LoadProbe();
            int blocked=KnownRevision?library.Count(x=>DefaultUnavailable(x[0]+"_"+x[1])):0;
            var failed=library.Where(x=>ProbeFailed(x[0]+"_"+x[1])).Select(x=>x[3]+x[2]).ToArray();
            Text("SpecSummary").Text=KnownRevision||probeFailures!=null?(library.Length-blocked-failed.Length)+" 个示例可试跑":"当前内核尚未复核示例";
            Text("SpecWarning").Text=(KnownRevision?blocked+" 个默认循环暂不可用　平衡德鲁伊、狂徒潜行者":"")+
                (failed.Length>0?"　"+failed.Length+" 个示例未通过复测":"");
            Text("SpecFailed").Text="示例未通过复测　"+String.Join("、",failed)+"。可导入自己的角色尝试，单次失败无法判断整个专精是否可用。";
            Show("SpecFailed",failed.Length>0);
            Text("SpecBlocked").Text="默认循环暂不可用　平衡德鲁伊、狂徒潜行者。当前内核的循环仍引用已移除的天赋。";
            Text("SpecLimited").Text="示例受限　痛苦术士、防护战士的内置天赋有部分节点未匹配。";
            Show("SpecBlocked",KnownRevision);Show("SpecLimited",KnownRevision||probeFailures!=null);
        }
        static string ProfileKey(string text){
            var actor=Regex.Match(text,@"(?im)^[ \t]*(deathknight|demonhunter|druid|evoker|hunter|mage|monk|paladin|priest|rogue|shaman|warlock|warrior)[ \t]*=");
            var specs=Regex.Matches(text,@"(?im)^[ \t]*(?:spec|specialization)[ \t]*=[ \t]*""?([a-z_]+)""?[ \t]*\r?$");
            if(!actor.Success||specs.Count==0)return "";
            return (actor.Groups[1].Value+"_"+specs[specs.Count-1].Groups[1].Value).ToLowerInvariant();
        }
        static bool HasMainActions(string text){
            // Only a nonempty main list replaces the default rotation. Ignore comments,
            // named sublists, and additions without an explicit initial assignment.
            var lines=Regex.Matches(text,@"(?im)^[ \t]*actions[ \t]*=([^\r\n]*)");
            if(lines.Count==0)return false;
            string value=lines[lines.Count-1].Groups[1].Value.Trim();
            if(value.Length>=2&&value.StartsWith("\"")&&value.EndsWith("\""))value=value.Substring(1,value.Length-2).Trim();
            return Regex.IsMatch(value,@"^/?[a-zA-Z_][a-zA-Z0-9_]*(?:[,/]|$)");
        }
        void ProfileStatus(string text){
            var key=ProfileKey(text);
            string note="";
            blockedReason="";
            if(KnownRevision&&DefaultUnavailable(key)){
                if(HasMainActions(text))note="已检测到自定义主循环，可自行试跑。当前内核的默认循环暂不可用。";
                else {
                    blockedReason=Planner.Identify(text)+"的默认循环暂不可用，当前内核仍引用已移除的天赋。";
                    note=blockedReason+"可在高级模拟中填写自定义主循环（actions=），或更新内核。";
                }
            }else if(ProbeFailed(key))
                note="当前内核的该专精示例未通过复测。可改用自己的角色配置试跑。";
            else if((KnownRevision||probeFailures!=null)&&SampleLimited(key))
                note="内置示例受限，部分天赋节点未匹配。可试跑，建议核对导入的天赋。";
            else if(NoSample.Contains(key))
                note="该专精暂无内置示例，模拟效果未验证。可自行试跑，伤害输出无法反映治疗量或团队增益。";
            Text("SpecNotice").Text=note;
            Text("SpecNotice").Foreground=Ink(blockedReason!=""?"#FFB690":"#F6D293");
            Show("SpecNotice",note!="");
            UpdateStart();
        }
        void UpdateStart(){
            var start=Btn("Start");
            start.IsEnabled=job!=null||(current.Length>0&&blockedReason=="");
            start.ToolTip=job!=null?"停止本次模拟":blockedReason!=""?blockedReason:current.Length==0?"请先安装内核。":"Ctrl + Enter";
        }
        void VersionChanged(){
            if(probe==null && probeRevision!=current)Text("ProbeStatus").Text="只使用内置示例，在本机逐个试跑。结果按内核版本保留。";
            Text("Version").Text="测试服    "+Text("PTRBuild").Text;
            VersionNote(profile.Text);
            Text("TierNote").Text="覆盖仅影响套装奖励，不改变装备属性。效果取决于当前专精的内核实现。";
            CatalogStatus();SampleNote();ProfileStatus(Planner.Normalize(profile.Text));
            ClearResult();
        }
        void ClearResult(){
            if(!ready||job!=null)return;
            last=null;Show("Score",false);Show("OpenReport",false);
            Text("ResultTitle").Text=Planner.ToolName(tool)+(String.IsNullOrWhiteSpace(profile.Text)?"   ·   等待导入角色":"   ·   "+Planner.Identify(profile.Text));
            Text("ResultInfo").Text=blockedReason!=""?blockedReason:Comparing?"分别生成中文报告，完成后按每秒伤害排序。":"结果保存在本机，可从历史报告中重新载入。";
        }
        void RefreshButtons(){
            bool free=job==null,canUpdate=!updating&&!checking&&probe==null;
            Btn("Probe").IsEnabled=probe!=null||(canUpdate&&free&&current!="");
            Btn("Check").IsEnabled=Btn("Update").IsEnabled=canUpdate;
            Btn("Rollback").IsEnabled=canUpdate&&previous.Length>0&&previous!=current;
            UpdateStart();
            Get<Grid>("Inputs").IsEnabled=free;
            foreach(string k in tools)Btn(k+"Tab").IsEnabled=free;
            Btn("Start").Content=free?(Comparing?"开始比较":"开始模拟"):"停止模拟";
            Btn("Start").Background=Ink(free?"#63E4BF":"#FC987F");
            autoUpdate.IsEnabled=autoCheck.IsChecked==true&&!updating;
            autoCheck.IsEnabled=!updating;
            SelectRow();
        }
        void StartTool(string key){
            if(job!=null){Navigate("Work");return;}
            bool change=tool!=key;
            tool=key;Navigate("Work");
            foreach(string k in tools){
                Btn(k+"Tab").Background=Ink(key==k?"#234541":"Transparent");
                Btn(k+"Tab").Foreground=Ink(key==k?"#80EAD2":"#B4C1D4");
            }
            Show("Candidates",Comparing);Show("Explanation",!Comparing);
            bool adv=key=="Advanced";
            Text("InputTitle").Text=adv?"编辑角色配置":"导入角色";
            Text("How").Text=adv?"可逐行编辑装备、天赋和技能优先级，模拟参数由右侧控制。":"在游戏内输入 /simc，将插件导出的完整文本粘贴到下方。";
            Text("Purpose").Text=adv?"输入与优先级":"模拟结果包含什么？";
            Text("Description").Text=adv?"支持单个角色的装备、天赋、消耗品与逐行技能列表。预览可核对实际传入内核的配置。文件引用、批量指令及自定义输出路径不可用。":"报告包括每秒伤害、技能占比、增益、资源、施法顺序、装备与天赋。坦克还会显示承伤等统计。当前按伤害输出模拟，无法据此评价团队治疗能力。";
            profile.Height=adv?256:142;
            if(change){
                if(adv)Get<RadioButton>("Addon").IsChecked=true;
                Get<Expander>("More").IsExpanded=adv||tier.SelectedIndex>0;
                if(Comparing)SetPage(String.IsNullOrWhiteSpace(profile.Text)?"Intro":"Items");
                RefreshCandidates();ClearResult();
            }
            WorkspaceLayout();
            if(!Comparing)Text("PlanInfo").Text="初次试跑建议 1,000 次。区分接近的方案时，请增加模拟次数并查看统计误差。";
            Get<ScrollViewer>("LeftScroll").ScrollToHome();
            RefreshButtons();
        }
        void Source(){
            bool lib=Checked("Examples"),past=Checked("Past");
            Show("Library",lib);Show("Editor",!lib&&!past);Show("PreviousRuns",past);
            if(past){
                recent=Simulation.History(root);
                Box("RecentPicker").ItemsSource=recent.Select(r=>Directory.GetCreationTime(r.DirectoryPath).ToString("MM-dd HH:mm")+"   "+ChineseReport.Player(r.Player)+"    "+Planner.ToolName(r.Tool)).ToList();
                Box("RecentPicker").SelectedIndex=recent.Count>0?0:-1;
                Btn("LoadPast").IsEnabled=recent.Count>0;
                if(recent.Count==0)Say("还没有历史记录，可以先选择职业示例。");
            }
            SampleNote();
        }
        void Specs(){
            Box("Spec").ItemsSource=library.Where(x=>x[2]==Box("Class").SelectedItem as string).Select(x=>x[3]).ToList();
            Box("Spec").SelectedIndex=0;
        }
        string[] SelectedExample(){
            return library.FirstOrDefault(x=>x[2]==Box("Class").SelectedItem as string&&x[3]==Box("Spec").SelectedItem as string);
        }
        void SampleNote(){
            if(library==null)return;
            var x=SelectedExample();if(x==null){Show("SampleHint",false);return;}
            string key=x[0]+"_"+x[1];
            bool blocked=KnownRevision&&DefaultUnavailable(key),limited=(KnownRevision||probeFailures!=null)&&SampleLimited(key);
            string note=blocked?"默认循环暂不可用，可载入示例并编辑自定义主循环。":
                ProbeFailed(key)?"该示例未通过复测，可导入自己的角色试跑。":
                limited?"示例受限，部分天赋节点未匹配，仍可试跑。":
                KnownRevision||probeFailures!=null?"可试跑"+(File.Exists(Here("examples",key+"_PTR.simc"))?"，使用测试服专用天赋。":"。"):
                "当前内核尚未复核此示例。";
            Text("SampleHint").Foreground=Ink(blocked||ProbeFailed(key)?"#FFB690":limited?"#F6D293":KnownRevision||probeFailures!=null?"#7AE5CB":"#BDCCDE");
            Text("SampleHint").Text=note;Show("SampleHint",true);
        }
        void UseExample(string[] x){
            if(x==null)return;
            string path=Here("examples",x[0]+"_"+x[1]+"_PTR.simc");
            if(!File.Exists(path))path=Here("examples",x[4]);
            string data=File.ReadAllText(path,utf8);
            LoadText(data);
            if(tool=="Advanced")Get<RadioButton>("Addon").IsChecked=true;
            Say("已载入"+x[3]+x[2]+"示例。"+Text("SampleHint").Text);
        }
        void Character(){
            if(loading)return;
            string p=Planner.Normalize(profile.Text), key=Planner.Identify(p);
            string who=key+"|"+Planner.Player(p);
            if(!loading&&previousPlayer!=""&&previousPlayer!=who){
                ClearPlan();
                Get<TextBox>("Extra").Clear();
                Get<TextBox>("Level").Clear();Get<TextBox>("ItemNumber").Clear();
                tier.SelectedIndex=0;
            }
            previousPlayer=who;
            var slots=Planner.EquippedNames(p);
            Text("ProfileHint").Text=p.Trim()==""?"尚未载入角色":key==""?"未识别职业，请检查角色文本":Planner.Player(p)+"    ·    "+key;
            var m=Regex.Match(p,@"(?im)^\s*level\s*=\s*(\d+)");
            Text("ProfileMeta").Text=key==""?"可粘贴插件文本、导入本地文件，或使用内置职业示例。":
                (m.Success?m.Groups[1].Value+" 级    ·    ":"")+slots.Count+" 个装备栏    ·    "+(Regex.IsMatch(p,@"(?im)^\s*talents\s*=")?"已导入天赋":"使用角色默认天赋")+"    ·    "+p.Split('\n').Length+" 行";
            ProfileStatus(p);ReadCharacter(p);ReadUpgradeInfo(p);RefreshCandidates();
            ClearResult();
        }
        List<CheckBox> Choices(){return Get<WrapPanel>("Choices").Children.OfType<CheckBox>().ToList();}
        List<Candidate> SelectedPicks(){return Choices().Where(x=>x.IsChecked==true).Select(x=>(Candidate)x.Tag).ToList();}
        void RefreshCandidates(){UpdateChoices();}
        void AddItem(){
            string id=Get<TextBox>("ItemNumber").Text.Trim(),level=Get<TextBox>("Level").Text.Trim();
            if(!Regex.IsMatch(id,@"^[1-9]\d{0,8}$")||(level!=""&&!Regex.IsMatch(level,@"^[1-9]\d{0,3}$")))
                throw new ArgumentException("请填写有效的物品编号，装等可留空。");
            string slot=Planner.Slots.First(x=>x.Value==(string)Box("Slot").SelectedItem).Key;
            string v=",id="+id+(level!=""?",ilevel="+level:"");
            var extra=Get<TextBox>("Extra");
            var hit=Choices().FirstOrDefault(x=>((Candidate)x.Tag).Key==slot&&((Candidate)x.Tag).Value==v);
            if(hit==null){
                extra.Text=extra.Text.TrimEnd()+(extra.Text.Trim().Length>0?Environment.NewLine:"")+slot+"="+v;
                hit=Choices().FirstOrDefault(x=>((Candidate)x.Tag).Key==slot&&((Candidate)x.Tag).Value==v);
            }
            if(hit==null){Say(parseError!=""?parseError:"当前已穿戴这件装备。");return;}
            hit.IsChecked=true;Count();
            Get<TextBox>("ItemNumber").Clear();Get<TextBox>("Level").Clear();
            Say("已添加候选。若物品包含附魔、宝石或特殊奖励，请粘贴完整装备行。");
        }
        void Scenario(){
            bool dungeon=fight.SelectedIndex==1;
            if(dungeon){
                if(seconds.IsEnabled){previousSeconds=seconds.Text; previousTargets=targets.Text;}
                seconds.Text="360";targets.Text="1";
            }else if(!seconds.IsEnabled){seconds.Text=previousSeconds;targets.Text=previousTargets;}
            seconds.IsEnabled=targets.IsEnabled=!dungeon;
            Get<CheckBox>("Fixed").IsEnabled=!dungeon;
            Text("FightHelp").Text=fight.SelectedIndex==4?"频繁长距离移动，部分专精不支持该场景。":fight.SelectedIndex==5?"主目标在战斗中持续施法。":fight.SelectedIndex==6?"周期性加入一只小怪，时长至少 20 秒。":dungeon?"固定 360 秒，自动安排首领与小怪。":fight.SelectedIndex==2?"首领战中多批次加入小怪。":fight.SelectedIndex==3?"战斗中穿插短时间移动。":"目标位置固定，适合比较单体与多目标输出。";
            ClearResult();
        }
        void PreviewInput(){
            var specs=Plans(true);
            var view=new TextBox{IsReadOnly=true,FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),FontSize=14,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Ink("#121B29"),Foreground=Ink("#D4E8EF"),Padding=new Thickness(18)};
            var pick=new ComboBox{ItemsSource=specs.Select(x=>x.Label).ToList(),Height=36,VerticalContentAlignment=VerticalAlignment.Center};
            pick.SelectionChanged+=delegate{if(pick.SelectedIndex>=0)view.Text=Simulation.BuildInput(specs[pick.SelectedIndex]);};
            pick.SelectedIndex=0;
            var content=new DockPanel();DockPanel.SetDock(pick,Dock.Top);content.Children.Add(pick);content.Children.Add(view);
            var dlg=new Window{Owner=Window,Title="实际模拟输入 · "+specs.Count+" 个方案",WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(830,Window.Width-60),Height=Math.Min(650,Window.Height-60),Content=content};dlg.ShowDialog();
        }
        internal Desktop()
        {
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                Window=(Window)XamlReader.Load(src);
            var space=SystemParameters.WorkArea;
            Window.MinWidth=Math.Min(space.Width,Window.MinWidth);
            Window.MinHeight=Math.Min(space.Height,Window.MinHeight);
            Window.Width=Math.Min(space.Width,Window.Width);
            Window.Height=Math.Min(space.Height,Window.Height);
            profile=Get<TextBox>("Profile");
            tier=Get<ComboBox>("Tier"); fight=Get<ComboBox>("Fight");
            targets=Get<ComboBox>("Targets"); seconds=Get<ComboBox>("Seconds");
            iterations=Get<ComboBox>("Iterations"); threads=Get<ComboBox>("Threads");
            autoCheck=Get<CheckBox>("AutoCheck"); autoUpdate=Get<CheckBox>("AutoUpdate");
            rows=Get<ListView>("Rows");
            int cpu=Math.Min(64,Environment.ProcessorCount);
            int def=Math.Max(1,Math.Min(8,cpu/2));
            Set(targets,1,1,2,3,4,5,6,7,8,9,10,20);
            Set(seconds,300,20,30,40,60,90,120,180,240,300,360,420,480,540,600);
            Set(iterations,1000,100,500,1000,3000,5000,10000,25000,50000);
            Set(threads,def,new[]{1,2,4,6,8,12,16,24,32,cpu,def}.Where(x=>x<=cpu).ToArray());
            threads.ToolTip="建议不超过 "+cpu+" 个线程";
            tier.SelectedIndex=fight.SelectedIndex=0;
            active=rows;
            library=File.ReadAllLines(Here("examples","catalog.tsv"),utf8).Select(l=>l.Split('\t')).Where(x=>x.Length==5&&Regex.IsMatch(x[4],@"^[\w]+\.simc$")).ToArray();
            Box("Class").SelectionChanged+=delegate{Specs();};
            Box("Spec").SelectionChanged+=delegate{SampleNote();};
            Box("Class").ItemsSource=library.Select(x=>x[2]).Distinct().ToList();
            Box("Class").SelectedIndex=0;Specs();
            tier.SelectionChanged+=delegate{ClearResult();};
            fight.SelectionChanged+=delegate{Scenario();};
            foreach(var box in new[]{targets,seconds,iterations,threads})box.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler(delegate{ ClearResult(); }));
            foreach(string k in new[]{"Fixed","NoBuff"})Get<CheckBox>(k).Click+=delegate{ClearResult();};
            foreach(string k in new[]{"Examples","Addon","Past"})Get<RadioButton>(k).Checked+=delegate{Source();};
            InitWorkbench();
            profile.TextChanged+=delegate{Character();};
            Get<TextBox>("Extra").TextChanged+=delegate{RefreshCandidates();};
            foreach(var key in tools){
                Click(key+"Card",()=>StartTool(key));
                Click(key+"Tab",()=>StartTool(key));
            }
            Click("Reset",delegate{
                fight.SelectedIndex=0;targets.Text="1";seconds.Text="300";iterations.Text="1000";threads.Text=def.ToString();
                tier.SelectedIndex=0;Get<CheckBox>("Fixed").IsChecked=Get<CheckBox>("NoBuff").IsChecked=false;
                SetBuffs(null);Get<CheckBox>("Precise").IsChecked=false;ClearResult();Say("已恢复默认战斗参数，游戏版本不变。");
            });
            Click("Browse",()=>{StartTool("Quick");Get<RadioButton>("Examples").IsChecked=true;});
            Click("Back",()=>Navigate("Home"));
            Click("ReturnWork",()=>StartTool(tool));
            Click("AllReports",()=>Navigate("History"));
            Click("Preview",PreviewInput);
            Box("Slot").ItemsSource=Planner.Slots.Where(x=>!Planner.GearOnly(x.Key)).Select(x=>x.Value).ToList();
            Box("Slot").SelectedIndex=0;
            Click("AddItem",AddItem);
            Click("AllPicks",()=>{foreach(var c in Choices().Where(x=>x.Visibility==Visibility.Visible))c.IsChecked=true;Count();});
            Click("ClearPicks",()=>{checkedGear.Clear();foreach(var c in Choices())c.IsChecked=false;Count();});
            Click("Sample",()=>UseExample(SelectedExample()));
            Click("LoadPast",delegate{
                int index=Box("RecentPicker").SelectedIndex;
                if(index>=0)LoadText(File.ReadAllText(Path.Combine(recent[index].DirectoryPath,"profile.simc"),utf8));
            });
            Click("Paste",()=>{ if(!Clipboard.ContainsText()) throw new ArgumentException("剪贴板没有角色文本。"); LoadText(Clipboard.GetText()); });
            Click("Import",delegate {
                var dlg=new OpenFileDialog{Filter="角色配置|*.simc;*.txt|所有文件|*.*"};
                if(dlg.ShowDialog(Window)==true) {
                    if(new FileInfo(dlg.FileName).Length>2097152) throw new ArgumentException("文件超过 2 MB，请导入单个角色。");
                    LoadText(File.ReadAllText(dlg.FileName,utf8));
                }
            });
            Click("Save",delegate {
                var dlg=new SaveFileDialog{Filter="SimC 角色配置|*.simc", FileName="profile.simc"};
                if(dlg.ShowDialog(Window)==true) File.WriteAllText(dlg.FileName,profile.Text,utf8);
            });
            Click("WorkTab",()=>StartTool(tool));
            foreach(var key in new[]{"Home","Engine","History"}) Click(key+"Tab",()=>Navigate(key));
            Click("OpenReport",()=>OpenReport(last.DirectoryPath));
            Click("ReportsFolder",()=>Open(Directory.CreateDirectory(Here("reports")).FullName));
            Click("ShowFiles",()=>Open(Selected().DirectoryPath));
            Click("ShowReport",()=>OpenReport(Selected().DirectoryPath));
            Click("ViewBatch",()=>Batch(Selected().Batch));
            Click("BatchReport",()=>Open(Comparison.Write(displayed)));
            Click("BackHistory",()=>Navigate("History"));
            Click("Restore",Restore);
            Get<TextBox>("Search").TextChanged+=delegate{if(active==rows)Filter();};
            foreach(var list in new[]{rows,Get<ListView>("Rank")}){
                list.SelectionChanged+=delegate{SelectRow();};
                list.MouseDoubleClick+=delegate{if(Selected()!=null)Btn("ShowReport").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
            }
            ready=true;Character();Scenario();Source();StartTool("Quick");
            Click("Start",Simulate);
            Click("Probe",ProbeExamples);
            Click("Check",()=>Sync("check",false)); Click("Update",()=>Sync("update",false));
            Click("Rollback",()=>{autoUpdate.IsChecked=false; SavePreferences(); Sync("rollback",false);});
            Click("Github",()=>Open("https://github.com/simulationcraft/simc/commits/midnight/"));
            string pref=File.Exists(Here("update-mode.txt"))?File.ReadAllText(Here("update-mode.txt")).Trim():"check";
            autoCheck.IsChecked=pref!="offline"; autoUpdate.IsChecked=pref=="auto";
            autoCheck.Click+=delegate { if(autoCheck.IsChecked!=true) autoUpdate.IsChecked=false; SavePreferences(); };
            autoUpdate.Click+=delegate { SavePreferences(); };
            RefreshBuild();
            Navigate("Home");
            Text("UpdateState").Text="当前内核  "+Short(current);
            Window.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control && nav=="Work" && job==null) { e.Handled=true; Simulate(); }
            };
            Window.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
                if(probe!=null){e.Cancel=true;closing=true;probe.Cancel();if(job!=null)job.Cancel();return;}
                if(updating) { e.Cancel=true; Navigate("Engine"); Say("内核正在同步，完成后即可退出。"); }
                else if(job!=null) { e.Cancel=true; closing=true; job.Cancel(); }
            };
            bool started=false;
            Window.ContentRendered+=delegate { if(!started && autoCheck.IsChecked==true) Sync("check",true); started=true; };
        }
        void SavePreferences()
        {
            try { File.WriteAllText(Here("update-mode.txt"),autoCheck.IsChecked!=true?"offline":autoUpdate.IsChecked==true?"auto":"check",utf8); }
            catch(Exception e) { Alert("无法保存偏好。"+e.Message); }
            RefreshButtons();
        }
        void LoadText(string text){
            if(text.Length>2097152)throw new ArgumentException("请一次只导入一个角色。");
            loading=true;
            try{
                ClearPlan();tier.SelectedIndex=0;profile.Text=Planner.Normalize(text);profile.Select(0,0);profile.ScrollToHome();
                Get<WrapPanel>("Choices").Children.Clear();Get<TextBox>("Extra").Clear();
                Get<TextBox>("Level").Clear();Get<TextBox>("ItemNumber").Clear();
                Get<CheckBox>("Fixed").IsChecked=Get<CheckBox>("NoBuff").IsChecked=false;
                SetBuffs(null);
            }finally{loading=false;}
            Character();
            if(Comparing&&Planner.Identify(profile.Text)!="")SetPage("Items");
        }
        static void Open(string path) { Process.Start(new ProcessStartInfo(path){ UseShellExecute=true }); }
        static void OpenReport(string folder) {
            ChineseReport.ConvertExisting(folder);
            Open(Path.Combine(folder,"report.html"));
        }
        internal void Navigate(string key){
            nav=key;
            foreach(string page in new[]{"Home","Work","History","Engine"}){
                bool chosen=page==key;Show(page,chosen);
                Btn(page+"Tab").Background=Ink(chosen?"#24353F":"Transparent");
                Btn(page+"Tab").Foreground=Ink(chosen?"#76EBCD":"#AFBCD0");
            }
            if(key=="Home")Home();
            if(key=="History")ShowHistory();
        }
        void Home(){
            var panel=Get<StackPanel>("Recent");panel.Children.Clear();
            var recentRuns=Simulation.History(root).GroupBy(x=>String.IsNullOrEmpty(x.Batch)?x.DirectoryPath:x.Batch)
                .Select(g=>g.OrderByDescending(x=>x.Dps).First()).Take(3).ToList();
            if(recentRuns.Count==0){
                panel.Children.Add(new TextBlock{Text="还没有模拟记录。导入自己的角色，或从职业示例开始。",Margin=new Thickness(10,18,0,18),Foreground=Ink("#ADBBD1")});
            }
            foreach(var r in recentRuns){
                var item=new Button{Background=Brushes.Transparent,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(9,9,10,9)};
                var line=new DockPanel();
                string[] cells={Directory.GetCreationTime(r.DirectoryPath).ToString("MM-dd   HH:mm"),Planner.ToolName(r.Tool),ChineseReport.Player(r.Player),ChineseReport.Mode(r.Mode)+"    ·    "+Planner.FightName(r.Style),String.IsNullOrEmpty(r.Batch)?r.Dps.ToString("N0")+"  每秒伤害     ↗":"查看整批比较     →"};
                for(int i=0;i<cells.Length;i++){
                    var t=new TextBlock{Text=cells[i],FontSize=14,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Ink(i==4?"#78EACA":i==2?"#ECF4FA":"#AEBFD2")};
                    if(i==4)t.TextAlignment=TextAlignment.Right;else t.Width=new[]{134,108,178,180}[i];
                    line.Children.Add(t);
                }
                item.Content=line;
                item.Click+=delegate{try{if(String.IsNullOrEmpty(r.Batch))OpenReport(r.DirectoryPath);else Batch(r.Batch);}catch(Exception e){Alert(e.Message);}};
                panel.Children.Add(item);
            }
        }
        void ShowHistory(){
            runs=Simulation.History(root);active=rows;
            Show("Rank",false);Show("BatchMetrics",false);Show("Rows",true);Show("Search",true);Show("BackHistory",false);
            Text("HistoryTitle").Text="历史报告";
            Text("HistoryHint").Text="按角色、专精或工具名称搜索最近 "+runs.Count+" 份报告。双击查看详情，选中比较记录可查看整批结果。";
            Get<TextBox>("Search").Clear();Filter();
        }
        void Filter(){
            string term=Get<TextBox>("Search").Text.Trim();
            foreach(var r in runs.Where(x=>String.IsNullOrEmpty(x.Spec))){
                try{r.Spec=Planner.Identify(File.ReadAllText(Path.Combine(r.DirectoryPath,"profile.simc"),utf8));}catch(IOException){r.Spec="";}
            }
            displayed=runs.Where(r=>(ChineseReport.Player(r.Player)+r.Spec+Planner.ToolName(r.Tool)+ChineseReport.Mode(r.Mode)).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            rows.ItemsSource=displayed.Select(r=>new{
                Time=Directory.GetCreationTime(r.DirectoryPath).ToString("MM-dd HH:mm"),
                Player=ChineseReport.Player(r.Player),Spec=r.Spec,Tool=Planner.ToolName(r.Tool),Version=ChineseReport.Mode(r.Mode)+" "+r.Version,
                Fight=Planner.FightName(r.Style)+(r.Style=="DungeonSlice"?"":"  "+r.Targets+" 目标  "+r.Seconds+" 秒"),Label=r.Tier!="auto"?TierName(r.Tier):r.Label??"当前配置",
                Dps=r.Dps.ToString("N0"),Error="±"+r.ErrorPct.ToString("F2")+"%"
            }).ToList();
            Text("EmptyMessage").Text=displayed.Count>0?"":runs.Count>0?"未找到匹配的记录":"还没有模拟记录";
            rows.SelectedIndex=displayed.Count>0?0:-1;SelectRow();
        }
        void Batch(string id){
            var batch=Simulation.History(root,id);
            if(batch.Count==0)return;
            var baseline=batch.FirstOrDefault(x=>x.Label=="当前配置")??batch.Last();
            Navigate("History");active=Get<ListView>("Rank");Show("Rank",true);Show("Rows",false);Show("Search",false);Show("BackHistory",true);
            displayed=batch.OrderByDescending(r=>r.Dps).ToList();
            Show("BatchMetrics",true);
            var top=displayed.First();
            Text("Starting").Text=baseline.Dps.ToString("N1");
            Text("Best").Text=top.Dps.ToString("N1");
            Text("Gap").Text=baseline.Dps==0?"—":((top.Dps-baseline.Dps)/baseline.Dps).ToString("+0.00%;-0.00%;0.00%");
            Text("BestName").Text=top.Label;Text("BestName").ToolTip=top.Label;
            Text("GapInfo").Text=top==baseline?"当前配置数值最高":(top.Dps-baseline.Dps)*100<=top.ErrorPct*top.Dps+baseline.ErrorPct*baseline.Dps?"误差区间重叠，建议增加模拟次数":"最高方案与当前配置的误差区间分离";
            if(batch.Count==1){Text("GapInfo").Text="仅有当前配置，暂无可比较的结果";Text("Gap").Text=Text("Best").Text="—";Text("BestName").Text="其他方案未完成";}
            Text("HistoryTitle").Text=Planner.ToolName(baseline.Tool)+"结果     ·     "+baseline.Spec;
            Text("HistoryHint").Text=ChineseReport.Mode(baseline.Mode)+"    /    "+Planner.FightName(baseline.Style)+"    /    每组 "+baseline.Iterations.ToString("N0")+" 次    /    完成 "+displayed.Count+" 个方案。双击一行查看详细报告。";
            Text("EmptyMessage").Text="";
            active.ItemsSource=displayed.Select((r,i)=>{
                double change=r.Dps-baseline.Dps, err=(r.ErrorPct*r.Dps+baseline.ErrorPct*baseline.Dps)/100;
                return new{Place=i+1,Label=r.Label,Dps=r.Dps.ToString("N1"),Change=r==baseline?"—":change.ToString("+#,0.0;-#,0.0;0"),
                    Ratio=r==baseline||baseline.Dps==0?"—":(change/baseline.Dps).ToString("+0.00%;-0.00%;0.00%"),
                    Error="±"+r.ErrorPct.ToString("F2")+"%",Signal=r==baseline?"当前配置":Math.Abs(change)<=err?"区间重叠":change>0?"高于当前":"低于当前"};
            }).ToList();
            active.SelectedIndex=0;SelectRow();
        }
        RunResult Selected(){return active!=null&&active.SelectedIndex>=0&&active.SelectedIndex<displayed.Count?displayed[active.SelectedIndex]:null;}
        void SelectRow(){
            var r=Selected();
            Btn("Restore").IsEnabled=r!=null&&job==null;
            Btn("ShowReport").IsEnabled=Btn("ShowFiles").IsEnabled=r!=null;
            Show("ViewBatch",active==rows&&r!=null&&!String.IsNullOrEmpty(r.Batch));
            Show("BatchReport",active!=rows&&displayed.Count>1);
        }
        void Restore(){
            var r=Selected();if(r==null)return;
            StartTool("Quick");Get<RadioButton>("Addon").IsChecked=true;
            LoadText(File.ReadAllText(Path.Combine(r.DirectoryPath,"profile.simc"),utf8));
            Pick(fight,r.Style);Pick(tier,r.Tier);
            Get<CheckBox>("Fixed").IsChecked=r.Fixed;Get<CheckBox>("NoBuff").IsChecked=r.Solo;
            SetBuffs(r.DisabledBuffs);
            Get<Expander>("More").IsExpanded=tier.SelectedIndex>0||r.Fixed||r.Solo||!String.IsNullOrEmpty(r.DisabledBuffs);
            targets.Text=r.Targets.ToString();seconds.Text=r.Seconds.ToString();iterations.Text=r.Iterations.ToString();
            Present(r);Say("已载入所选方案。再次模拟时使用当前内核。");
        }
        void Present(RunResult r){
            last=r;Show("Score",true);Show("OpenReport",true);
            Text("DPS").Text=r.Dps.ToString("N0");
            Text("ResultTitle").Text=ChineseReport.Player(r.Player)+"    ·    "+ChineseReport.Mode(r.Mode)+"    ·    "+Planner.FightName(r.Style)+(r.Tier=="auto"?"":"    ·    "+TierName(r.Tier));
            Text("ResultInfo").Text=String.Format("误差 ±{0:F2}%    ·    {1:N0} 次    ·    耗时 {2:F1} 秒",r.ErrorPct,r.Iterations,r.Duration);
            Say(String.IsNullOrEmpty(r.Warning)?"已在本机保存本次模拟。":ChineseReport.Warning(r.Warning));
        }
        RunSpec Settings()
        {
            return new RunSpec { Root=root, Profile=Configured(), Tool=tool, Revision=current, Mode="PTR", Tier=Tag(tier), Style=Tag(fight),
                Fixed=Checked("Fixed")&&fight.SelectedIndex!=1, Solo=Checked("NoBuff"), LockedSlots=new HashSet<string>(locks),
                MinimumSet=SetFloor, DisabledBuffs=String.Join(",",BuffOptions().Where(b=>b.IsChecked!=true).Select(b=>(string)b.Tag)),
                Iterations=Number(iterations,"迭代次数",10,Comparing&&Checked("Precise")?100000:400000)*(Comparing&&Checked("Precise")?4:1), Seconds=Number(seconds,"战斗时长",10,1800),
                Targets=Number(targets,"目标数量",1,40), Threads=Number(threads,"线程数量",1,Math.Min(64,Environment.ProcessorCount)) };
        }
        string Configured(){
            string p=Planner.Normalize(profile.Text);
            if(!Comparing&&Box("TalentPicker").SelectedIndex>0)p=Planner.Apply(p,new List<Candidate>{(Candidate)Box("TalentPicker").SelectedItem});
            return p;
        }
        List<RunSpec> Plans(bool preview){
            if(Comparing&&parseError!="")throw new ArgumentException(parseError);
            var baseline=Settings();var picks=SelectedPicks();
            if(preview&&Comparing&&picks.Count==0){baseline.Label="当前配置";Simulation.BuildInput(baseline);return new List<RunSpec>{baseline};}
            var result=Planner.Build(baseline,picks);
            if(!Comparing&&Box("TalentPicker").SelectedIndex>0)baseline.Label=Box("TalentPicker").SelectedItem.ToString();
            return result;
        }
        async void Simulate(){
            if(job!=null){job.Cancel();Say("正在停止模拟…");return;}
            if(!Btn("Start").IsEnabled){Say(blockedReason!=""?blockedReason:"请先安装内核。");return;}
            var bar=Get<ProgressBar>("Progress");
            List<RunResult> done=new List<RunResult>();int failed=0;string issue="";
            try{
                var plan=Plans(false);
                job=new CancellationTokenSource();
                var token=job.Token;
                RefreshButtons();
                Show("Score",false);Show("OpenReport",false);
                Text("ResultTitle").Text="正在模拟  ·  "+ChineseReport.Mode(plan[0].Mode);
                bar.Visibility=Visibility.Visible;bar.IsIndeterminate=true;
                for(int index=0;index<plan.Count;index++){
                    var spec=plan[index];token.ThrowIfCancellationRequested();
                    Text("ResultTitle").Text=plan.Count==1?"正在模拟   ·   "+Planner.Identify(spec.Profile):String.Format("方案 {0} / {1}    ·    {2}",index+1,plan.Count,spec.Label);
                    Text("ResultInfo").Text="准备模拟…";
                    if(plan.Count>1){bar.IsIndeterminate=false;bar.Value=100.0*index/plan.Count;}
                    try{
                        var r=await Task.Run(()=>Simulation.Run(spec,msg=>Window.Dispatcher.Invoke(new Action(delegate{
                            Text("ResultInfo").Text=msg;
                            var m=Regex.Match(msg,@"(\d+)%");
                            if(m.Success){bar.IsIndeterminate=false;bar.Value=(index*100+Double.Parse(m.Groups[1].Value))/plan.Count;}
                        })),token));done.Add(r);
                    }catch(OperationCanceledException){throw;}
                    catch(Exception ex){
                        if(index==0)throw;failed++;
                        if(failed<=3)issue+="\n"+spec.Label+"    "+ex.Message.Split('\n')[0];
                    }
                }
                Present(done[0]);
                if(plan.Count>1){
                    Batch(done[0].Batch);
                    if(failed>0)Alert("有 "+failed+" 个方案无法模拟，已保留成功的报告。请检查物品与专精是否匹配。"+issue);
                }else if(nav=="History")ShowHistory();
                else if(nav=="Home")Home();
            }catch(OperationCanceledException){
                Text("ResultTitle").Text="已停止模拟";Text("ResultInfo").Text="已完成的 "+done.Count+" 个方案可在历史报告中查看。";
                Say(Text("ResultInfo").Text);
            }catch(Exception e){
                string message=e.Message;
                if(KnownRevision && DefaultUnavailable(ProfileKey(profile.Text)) &&
                    (message.Contains("dream_surge")||message.Contains("keep_it_rolling")))message="技能循环引用了已移除的天赋，请检查自定义技能列表或更新内核。";
                else if(message.Contains("not a choice node")||message.Contains("not available to player")||message.Contains("Hash '"))message="天赋与所选游戏版本不兼容，请导入对应版本的天赋或改用对应的职业示例。";
                if(job!=null){Text("ResultTitle").Text="模拟未完成";Text("ResultInfo").Text=message.Split('\n')[0];}
                Alert(message);
            }finally{
                if(job!=null){job.Dispose();job=null;}
                bar.Visibility=Visibility.Collapsed;bar.IsIndeterminate=false;
                RefreshButtons();if(closing&&probe==null)Window.Close();
            }
        }
        void Append(string line)
        {
            var log=Get<TextBox>("Log");
            if(log.Text.Length>45000) log.Text=log.Text.Substring(log.Text.Length-30000);
            log.AppendText(line+Environment.NewLine);
            log.ScrollToEnd();
        }
        string LaunchUpdater(string op)
        {
            var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File \"scripts\\Update-Engine.ps1\""+
                (op=="check"?" -CheckOnly":op=="rollback"?" -Rollback":" -Jobs "+Math.Min(6,Environment.ProcessorCount))) {
                WorkingDirectory=root, UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true,
                RedirectStandardError=true, StandardOutputEncoding=utf8, StandardErrorEncoding=utf8
            };
            using(var p=new Process{StartInfo=start}) {
                string result="",error="";
                DataReceivedEventHandler got=delegate(object s,DataReceivedEventArgs e) {
                    string line=e.Data;
                    if(String.IsNullOrWhiteSpace(line)) return;
                    if(Regex.IsMatch(line,@"^(AVAILABLE|CURRENT|UPDATED|ROLLED_BACK) [a-f0-9]{40}$")) result=line;
                    if(line.StartsWith("ERROR ")) error=line.Substring(6);
                    if(!Window.Dispatcher.HasShutdownStarted)
                        Window.Dispatcher.BeginInvoke(new Action(()=>Append(line)));
                };
                p.OutputDataReceived+=got; p.ErrorDataReceived+=got;
                p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine(); p.WaitForExit();
                if(p.ExitCode!=0 || result=="") throw new InvalidOperationException(error!=""?error:"操作未完成，请查看同步日志及网络连接。");
                return result;
            }
        }
        async void Sync(string op, bool startup)
        {
            if(checking || updating) return;
            checking=op=="check"; updating=!checking;
            RefreshButtons();
            bool follow=false;
            try {
                var label=checking?"正在检查更新…":op=="rollback"?"正在验证上一版…":"正在同步内核…";
                Text("UpdateState").Text=Text("Notice").Text=label;
                Get<TextBox>("Log").Clear();
                Append(label);
                string result=await Task.Run(()=>LaunchUpdater(op));
                RefreshBuild();
                string[] parts=result.Split(' ');
                string sha=Short(parts[1]);
                string status=parts[0]=="AVAILABLE"?"发现新版本 "+sha:parts[0]=="CURRENT"?"已是最新版本 "+sha:
                    parts[0]=="UPDATED"?"已同步到 "+sha:"已回退到 "+sha;
                Text("UpdateState").Text=status;
                Text("Notice").Text=parts[0]=="CURRENT"?"内核已是最新":status;
                Btn("EngineTab").Content=parts[0]=="AVAILABLE"?"内核更新  •":"内核更新";
                follow=parts[0]=="AVAILABLE" && startup && autoUpdate.IsChecked==true && !Window.Dispatcher.HasShutdownStarted;
            } catch(Exception e) {
                Append(e.Message);
                Text("UpdateState").Text=(checking?"检查失败":"更新失败")+"，当前内核保持不变。请查看下方日志。";
                Text("Notice").Text=checking?"未能检查更新":"更新未完成";
                Text("Notice").ToolTip=e.Message;
            } finally {
                checking=updating=false;
                RefreshButtons();
            }
            if(follow) Sync("update",false);
        }

        internal void Render(string dir){
            var body=(FrameworkElement)Window.Content;
            Directory.CreateDirectory(dir);
            foreach(string name in new[]{"Home","Quick","Balance","Examples","Gear","Find","Enhance","Supplies","Folio","Talents","Advanced","History","Rank","Engine"}){
                if(name=="Balance"){Get<RadioButton>("Examples").IsChecked=true;Box("Class").SelectedItem="德鲁伊";Box("Spec").SelectedItem="平衡";UseExample(SelectedExample());}
                else if(name=="Examples"){Get<RadioButton>("Examples").IsChecked=true;Box("Class").SelectedItem="法师";UseExample(SelectedExample());}
                else if(name=="Find"){StartTool("Drops");SetPage("Find");Box("JournalZone").SelectedItem="世界之核";Box("JournalSlot").SelectedItem="饰品";Get<TextBox>("JournalLevel").Text="380";}
                else if(name=="Enhance"){StartTool("Gear");SetPage(name);}
                else if(pages.Contains(name))SetPage(name);
                else if(name=="Rank"){
                    var record=Simulation.History(root).FirstOrDefault(r=>!String.IsNullOrEmpty(r.Batch));
                    if(record==null)continue;Batch(record.Batch);
                }
                else if(tools.Contains(name)){
                    StartTool(name);
                    if(name=="Gear"){Get<TextBox>("Extra").Text="trinket1=,id=270175\nfinger1=,id=273792";foreach(var c in Choices())c.IsChecked=true;Count();}
                }
                else Navigate(name);
                Window.Measure(new Size(1200,870));Window.Arrange(new Rect(0,0,1200,870));Window.UpdateLayout();
                body.Measure(new Size(1200,825));body.Arrange(new Rect(0,0,1200,825));body.UpdateLayout();
                var target=new RenderTargetBitmap(1200,825,96,96,PixelFormats.Pbgra32);
                target.Render(body);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));
                using(var stream=File.Create(Path.Combine(dir,name+".png")))encoder.Save(stream);
            }
        }
        [STAThread] public static int Main(string[] args)
        {
            try {
                var app=new Application();
                var desktop=new Desktop();
                if(args.Length==2 && args[0]=="--preview") { desktop.Render(args[1]); return 0; }
                return app.Run(desktop.Window);
            } catch(Exception e) {
                if(args.Length>0) Console.Error.WriteLine(e);
                else MessageBox.Show("启动失败，请先完整解压程序包。\n"+e.GetBaseException().Message,"SimCBot");
                return 1;
            }
        }
    }
}

