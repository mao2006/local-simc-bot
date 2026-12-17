using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Reflection;
using System.Diagnostics;
using System.Text.RegularExpressions;

internal static class DesktopTest {
    static Window win;
    static T Find<T>(string name) where T:class { return (T)win.FindName(name); }
    static void Press(string name) {
        Button b=Find<Button>(name);
        if (!b.IsEnabled) throw new Exception(name+" is disabled");
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void PumpUntil(Func<bool> done) {
        var t=Stopwatch.StartNew();
        do {
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(delegate{}));
            Thread.Sleep(20);
            if(t.Elapsed.TotalSeconds>75) throw new Exception("Test timed out.");
        } while(!done());
    }
    static void Assert(bool value,string label) { if(!value) throw new Exception(label); }
    const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
    static object Field(object obj,string key){
        return obj.GetType().GetField(key,Hidden|BindingFlags.Public).GetValue(obj);
    }
    static void CheckIt(CheckBox b,bool state){
        b.IsChecked=state;b.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
    }
    static CheckBox[] Cards(){
        return Find<WrapPanel>("Choices").Children.OfType<CheckBox>().Where(c=>c.Visibility==Visibility.Visible).ToArray();
    }
    static object[] Preview(object ui){
        var plans=((System.Collections.IEnumerable)ui.GetType().GetMethod("Plans",Hidden).Invoke(ui,new object[]{true})).Cast<object>().ToArray();
        Assert(plans.Length>0&&plans.All(p=>(string)Field(p,"Mode")=="PTR"),"PTR plans only");
        return plans;
    }
    static void CheckSamples(object ui,string dir){
        var classes=Find<ComboBox>("Class");var specs=Find<ComboBox>("Spec");
        Assert(classes.Items.Count==13,"13 classes");
        bool known=((string)Field(ui,"current")).StartsWith("32e64b42");
        string examples=Path.Combine(dir,"examples");
        var catalog=File.ReadAllLines(Path.Combine(examples,"catalog.tsv")).Where(x=>!String.IsNullOrWhiteSpace(x)).ToArray();
        foreach(string row in catalog){
            var x=row.Split('\t');
            string key=x[0]+"_"+x[1];
            bool blocked=known&&(key=="druid_balance"||key=="rogue_outlaw");
            bool limited=known&&(key=="warlock_affliction"||key=="warrior_protection");
            classes.SelectedItem=x[2];specs.SelectedItem=x[3];
            var hint=Find<TextBlock>("SampleHint");
            Assert(hint.Visibility==Visibility.Visible&&hint.Text.Contains("默认循环暂不可用")==blocked&&hint.Text.Contains("示例受限")==limited,"sample status "+key);
            Press("Sample");
            string path=Path.Combine(examples,x[0]+"_"+x[1]+"_PTR.simc");
            if(!File.Exists(path))path=Path.Combine(examples,x[4]);
            string profile=Find<TextBox>("Profile").Text;
            Assert(profile.Replace("\r","")==File.ReadAllText(path).Replace("\r",""),"PTR sample "+x[0]+" "+x[1]);
            Assert(Find<Button>("Start").IsEnabled!=blocked&&Find<TextBlock>("SpecNotice").Text.Contains("示例受限")==limited,"loaded status "+key);
            Assert(Preview(ui).Length==1,"one PTR example");
        }
        Console.WriteLine("PTR examples checked: "+catalog.Length);
    }
    static void CheckSpecStatus(object ui){
        var type=ui.GetType();
        var revision=type.GetField("current",Hidden);
        var installed=(string)revision.GetValue(ui);
        var job=type.GetField("job",Hidden);
        var refresh=type.GetMethod("RefreshButtons",Hidden);
        var change=type.GetMethod("VersionChanged",Hidden);
        var profile=Find<TextBox>("Profile");var start=Find<Button>("Start");var notice=Find<TextBlock>("SpecNotice");
        string before=profile.Text;
        try {
            revision.SetValue(ui,"32e64b42"+new string('0',32));change.Invoke(ui,null);
            Assert(Find<TextBlock>("SpecSummary").Text.Contains("30 个示例")&&Find<TextBlock>("SpecWarning").Text.StartsWith("2 个"),"verified revision counts");
            Find<RadioButton>("Addon").IsChecked=true;
            string blocked="druid=Demo\nspecialization=\"balance\"\n";
            foreach(string extra in new[]{"","# actions=wrath","actions.precombat=wrath","actions+=/wrath","actions=\"\"","actions=wrath\nactions="}){
                profile.Text=blocked+extra;
                Assert(!start.IsEnabled&&notice.Text.Contains("默认循环暂不可用")&&notice.Visibility==Visibility.Visible,"blocked default "+extra);
            }
            type.GetMethod("Simulate",Hidden).Invoke(ui,null);
            Assert(job.GetValue(ui)==null&&Find<TextBlock>("Status").Text.Contains("默认循环暂不可用"),"keyboard launch guarded");
            foreach(string action in new[]{"actions=wrath","  actions = \"wrath,if=1\"","actions=/wrath\nactions+=/starfire"}){
                profile.Text=blocked+action;
                Assert(start.IsEnabled&&notice.Text.Contains("自定义主循环"),"custom actions "+action);
            }
            profile.Text="rogue=Demo\nspec=outlaw";
            Assert(!start.IsEnabled&&Find<TextBlock>("ResultInfo").Text.Contains("狂徒"),"outlaw blocked");
            using(var cancel=new CancellationTokenSource()){
                job.SetValue(ui,cancel);
                try {
                    refresh.Invoke(ui,null);
                    Assert(start.IsEnabled&&start.Content.ToString()=="停止模拟","stop button stays active");
                    Press("Start");Assert(cancel.IsCancellationRequested,"cancel available while blocked");
                }finally{job.SetValue(ui,null);refresh.Invoke(ui,null);}
            }
            revision.SetValue(ui,new string('1',40));change.Invoke(ui,null);
            Assert(start.IsEnabled&&notice.Visibility==Visibility.Collapsed&&Find<TextBlock>("SpecWarning").Text==""&&
                Find<TextBlock>("SpecBlocked").Visibility==Visibility.Collapsed,"new revision drops old limits");
            revision.SetValue(ui,"32e64b42"+new string('0',32));change.Invoke(ui,null);
            Assert(!start.IsEnabled,"rollback restores known limit");
            foreach(string p in new[]{"druid=Demo\nspec=restoration","evoker=Demo\nspec=augmentation","priest=Demo\nspec=discipline"}){
                profile.Text=p;
                Assert(start.IsEnabled&&notice.Text.Contains("未验证"),"unverified specializations can try");
            }
            profile.Text="paladin=Demo\nspec=protection\n# rogue=Demo\n# spec=outlaw";
            Assert(start.IsEnabled&&notice.Visibility==Visibility.Collapsed,"unrelated specialization restored");
            Console.WriteLine("Specialization status, manual rotations and revision changes OK");
        }finally{
            revision.SetValue(ui,installed);profile.Text=before;change.Invoke(ui,null);
            Find<RadioButton>("Examples").IsChecked=true;
        }
    }
    static void CheckUpgrades(){
        var panel=Find<Expander>("UpgradeInfo");
        Assert(panel.Visibility==Visibility.Visible,"upgrade panel");
        panel.IsExpanded=true;
        var materials=Find<StackPanel>("UpgradeBalances").Children.OfType<WrapPanel>()
            .SelectMany(p=>p.Children.OfType<TextBlock>()).ToList();
        Assert(materials.Count==4 && materials.Any(m=>m.ToolTip.ToString().EndsWith("987654")&&m.Text.EndsWith("1,234")) &&
            materials.Any(m=>m.ToolTip.ToString().EndsWith("240900")&&m.Text.EndsWith("17")),"upgrade material balances");
        var grid=Find<Grid>("UpgradeLevels");
        var cells=grid.Children.OfType<TextBlock>().Where(t=>Grid.GetRow(t)==1).OrderBy(t=>Grid.GetColumn(t)).Select(t=>t.Text);
        Assert(grid.RowDefinitions.Count==2&&cells.SequenceEqual(new[]{"戒指","334 / 339","345","350"}),"ring upgrade levels");
        Assert(!String.IsNullOrWhiteSpace(Find<TextBlock>("UpgradeNote").Text),"upgrade note");
    }
    static void CopyCard(CheckBox card){
        var copy=((StackPanel)card.Content).Children.OfType<DockPanel>().SelectMany(d=>d.Children.OfType<Button>()).Single();
        copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void Workbench(object ui){
        var load=ui.GetType().GetMethod("LoadText",Hidden);
        string body="monk=Test\nspec=windwalker\nlevel=90\nregion=\ntalents=AAAAAAAAAAAA\n"+
            "# Saved Loadout: 测试天赋\n# talents=BBBBBBBBBBBB\n"+
            "# 明月指环 (334)\nfinger1=,id=268249,bonus_id=12854,gem_id=240900,enchant_id=7967\n"+
            "# 测试戒指 (339)\nfinger2=,id=273792\ntrinket1=,id=270175\ntrinket2=,id=270173\n"+
            "### Gear from Bags\n# 测试指环 (344)\n# finger1=,id=251148\n"+
            "### Weekly Reward Choices\n# 测试饰品 (344)\n# trinket1=,id=250215\n### End of Weekly Reward Choices";
        string materials="\n# upgrade_currencies=c:987654:1234/i:240900:17/c:452:-2\n# catalyst_currencies=423:3\n"+
            "# bonus_roll_currencies=424:2\n# slot_high_watermarks=9:345:350/99:300:400\n";
        string escaped=Regex.Replace("# WoW "+Find<TextBlock>("PTRBuild").Text+" /XPTR\n"+body+materials,@"(?m)^#","\\#").Replace("\n","\\\r\n");
        load.Invoke(ui,new object[]{escaped.Replace("\\###","\\#\\#\\#")});
        string clean=Find<TextBox>("Profile").Text;
        Assert(!clean.Contains("\\")&&!clean.Contains("region=")&&clean.Contains("/XPTR")&&Preview(ui).Length==1,"escaped PTR import");
        Find<RadioButton>("ItemsTab").IsChecked=true;
        var part=Find<ComboBox>("PartFilter");var origin=Find<ComboBox>("OriginFilter");var query=Find<TextBox>("ItemFilter");
        Assert(Cards().Length==2,"equipment excludes talents");
        part.SelectedItem="戒指";origin.SelectedItem="背包";query.Text="指环";
        Assert(Cards().Single().ToolTip.ToString().Contains("251148"),"ring search");Press("AllPicks");
        Assert(Preview(ui).Length==3,"ring both slots");
        part.SelectedItem="饰品";origin.SelectedItem="宝库";query.Text="250215";
        Assert(Cards().Length==1,"vault search");Press("AllPicks");
        Assert(Preview(ui).Length==9,"trinket both slots");
        var locks=Find<WrapPanel>("Locks").Children.OfType<CheckBox>().ToList();
        foreach(string key in new[]{"finger1","trinket2"})CheckIt(locks.Single(b=>(string)b.Tag==key),true);
        Assert(Preview(ui).Length==4,"locked pair");
        Find<RadioButton>("TalentsTab").IsChecked=true;
        Assert(Cards().Single().ToolTip.ToString().Contains("测试天赋"),"talent tab");Press("AllPicks");
        Find<ComboBox>("Iterations").Text="100";CheckIt(Find<CheckBox>("Precise"),true);
        var plans=Preview(ui);
        Assert(plans.Length==8&&Find<TextBlock>("Count").Text.Contains("8 个方案")&&
            plans.All(p=>(int)Field(p,"Iterations")==400&&((string)Field(p,"Profile")).Contains("finger1=,id=268249")&&
            ((string)Field(p,"Profile")).Contains("trinket2=,id=270173")),"precise plans with locks");
        CheckIt(Find<CheckBox>("Precise"),false);
        Press("DropsTab");Assert(Preview(ui).Length==3&&Find<RadioButton>("TalentsTab").Visibility==Visibility.Collapsed,"drops ignores talents");
        Press("GearTab");Assert(Preview(ui).Length==8,"restore selected options across tools");
        var ring=Find<WrapPanel>("Loadout").Children.OfType<Button>().Single(b=>b.Content.ToString().Contains("明月指环"));
        ring.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(Find<RadioButton>("EnhanceTab").IsChecked==true,"open copy editor");
        CheckUpgrades();
        var edit=Field(ui,"equipmentEditor");
        ((TextBox)Field(edit,"level")).Text="345";
        var submit=(Button)Field(edit,"submit");Assert(submit.IsEnabled,"copy ready");submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        string row=Find<TextBox>("Extra").Text;
        Assert(row.Contains("ilevel=345")&&row.Contains("bonus_id=12854")&&row.Contains("gem_id=240900")&&
            row.Contains("enchant_id=7967")&&Find<TextBox>("Profile").Text==clean,"copy retains original and modifiers");
        Find<RadioButton>("PickedTab").IsChecked=true;
        Assert(Cards().Length==4&&Cards().All(c=>c.IsChecked==true),"selected list after copy");
        load.Invoke(ui,new object[]{"# WoW 0.0.0.1\n"+body.Replace("### End of Weekly Reward Choices","# feet=,id=268255\n### End of Weekly Reward Choices")});
        var notice=Find<TextBlock>("VersionNotice").Text;
        Assert(notice.Contains("0.0.0.1")&&notice.Contains(Find<TextBlock>("PTRBuild").Text),"PTR version mismatch notice");
        Assert(Find<TextBox>("Extra").Text==""&&Preview(ui).Length==1,"fresh import resets PTR picks");
        Assert(Find<Expander>("UpgradeInfo").Visibility==Visibility.Collapsed&&Find<StackPanel>("UpgradeBalances").Children.Count==0&&
            Find<Grid>("UpgradeLevels").Children.Count==0,"fresh import resets upgrade panel");
        Find<RadioButton>("ItemsTab").IsChecked=true;origin.SelectedItem="宝库";
        Assert(Cards().Length==2,"two vault rewards");Press("AllPicks");
        CopyCard(Cards().Single(c=>c.ToolTip.ToString().Contains("250215")));
        ((ComboBox)Field(edit,"target")).SelectedIndex=1;
        ((TextBox)Field(edit,"level")).Text="346";
        submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        CopyCard(Cards().Single());
        ((TextBox)Field(edit,"level")).Text="347";
        submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Find<RadioButton>("ItemsTab").IsChecked=true;
        var vault=Preview(ui);
        Assert(Cards().Length==4&&Cards().All(c=>(string)Field(c.Tag,"Source")=="宝库")&&vault.Length==6&&
            vault.All(p=>Regex.Matches((string)Field(p,"Profile"),@"(?m)^(?:trinket[12]=,id=250215|feet=,id=268255)").Count<=1)&&
            vault.Any(p=>((string)Field(p,"Profile")).Contains("trinket2=,id=250215,ilevel=347")),"vault copies retain slot and exclusion");
        load.Invoke(ui,new object[]{body});
        Find<RadioButton>("ItemsTab").IsChecked=true;
        Console.WriteLine("PTR import, upgrades, filters, locks, talents, precision and vault copies OK");
    }
    static void TestJournal(object ui){
        Find<RadioButton>("FindTab").IsChecked=true;
        var zone=Find<ComboBox>("JournalZone");var boss=Find<ComboBox>("JournalBoss");
        var slot=Find<ComboBox>("JournalSlot");var level=Find<TextBox>("JournalLevel");
        var query=Find<TextBox>("JournalQuery");var count=Find<TextBlock>("JournalCount");
        var items=Find<StackPanel>("JournalItems");
        Assert(zone.Items.Count==21&&count.Text.StartsWith("549 件"),"journal scope and dedup");
        Press("JournalSelect");Press("JournalNext");Assert(count.Text.Contains("已选 20 件"),"cross-page selection");
        Press("JournalClear");
        zone.SelectedItem="世界之核";
        Assert(count.Text.StartsWith("82 件")&&boss.Items.Count==9,"raid and boss list");
        boss.SelectedItem="维希拉斯";slot.SelectedItem="饰品";query.Text="注入器";
        var box=items.Children.OfType<CheckBox>().Single();
        Assert((string)box.Tag=="282519"&&box.ToolTip.ToString().Contains("实验型艾泽里特注入器"),"Chinese journal filter");
        CheckIt(box,true);
        level.Text="1301";Assert(!Find<Button>("JournalAdd").IsEnabled,"reject invalid trial level");
        level.Text="380";Press("JournalAdd");
        var plans=Preview(ui);
        Assert(plans.Length==3&&new[]{"trinket1","trinket2"}.All(k=>plans.Any(p=>((string)Field(p,"Profile")).Contains(k+"=,id=282519,ilevel=380"))),"journal both slots");
        Press("JournalSelect");Press("JournalAdd");
        Assert(Regex.Matches(Find<TextBox>("Extra").Text,"id=282519").Count==1,"repeat journal add");
        boss.SelectedIndex=0;query.Text="282516";
        Assert(items.Children.OfType<CheckBox>().Single().ToolTip.ToString().Contains("阿扎达斯的回响"),"journal item ID");
        Press("JournalSelect");Press("JournalAdd");
        Assert(Preview(ui).Length==5,"two journal trinkets");
        Find<RadioButton>("ItemsTab").IsChecked=true;Find<ComboBox>("OriginFilter").SelectedItem="手册";
        Assert(Cards().Length==2&&Cards().All(x=>x.IsChecked==true),"journal source");
        var locked=Find<WrapPanel>("Locks").Children.OfType<CheckBox>().Single(b=>(string)b.Tag=="trinket2");
        CheckIt(locked,true);Assert(Preview(ui).Length==3,"journal respects lock");
        CheckIt(locked,false);
        CheckIt(Cards().Single(x=>x.ToolTip.ToString().Contains("282516")),false);
        Assert(Preview(ui).Length==3,"single drop");
        Press("Start");PumpUntil(()=>Find<Button>("Start").Content.ToString()=="开始比较");
        Assert(Find<ListView>("Rank").Items.Count==3,"journal actual PTR batch");
        var drops=((System.Collections.IEnumerable)Field(ui,"displayed")).Cast<object>().Where(r=>((string)Field(r,"Label")).Contains("实验型艾泽里特注入器")).ToList();
        Assert(drops.Count==2&&drops.All(r=>{
            string html=File.ReadAllText(Path.Combine((string)Field(r,"DirectoryPath"),"report.html"));
            return html.Contains("实验型艾泽里特注入器</td><td>380</td><td>282519</td>")&&html.Contains("主动装备使用情况");
        }),"statless gear and usage in both slots");
        BatchPage(ui,3);
        Console.WriteLine("Journal 549 items / 20 areas, PTR trinket 282519 OK");
    }
    static void BatchPage(object ui,int count){
        Assert(Find<Button>("BatchReport").Visibility==Visibility.Visible,"comparison available");
        var comparison=ui.GetType().Assembly.GetType("SimCBot.Comparison");
        string path=(string)comparison.GetMethod("Write",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new[]{Field(ui,"displayed")});
        string html=File.ReadAllText(path);
        var links=Regex.Matches(html,@"href='([^']+/report\.html)'").Cast<Match>().Select(m=>m.Groups[1].Value).Distinct().ToList();
        Assert(html.Contains("全部方案")&&html.Contains("当前配置")&&html.Contains("</html>")&&links.Count==count&&
            links.All(x=>File.Exists(Path.Combine(Path.GetDirectoryName(path),Uri.UnescapeDataString(x)))),"comparison links");
        Assert(Regex.Matches(html,"<tr data-dps=").Count==count&&html.Contains("id='reset'")&&html.Contains("设为基准")&&
            html.Contains("id='plus'")&&!html.Contains("id='talent'"),"baseline controls for one talent group");
        Assert(((System.Collections.IEnumerable)Field(ui,"displayed")).Cast<object>().All(r=>(string)Field(r,"Mode")=="PTR"),"PTR batch results");
    }
    [STAThread] public static int Main(string[] args) {
        try {
            var app=new Application();
            var dir=AppDomain.CurrentDomain.BaseDirectory;
            var assembly=Assembly.LoadFrom(Path.Combine(dir,"SimCBot.exe"));
            var ty=assembly.GetType("SimCBot.Desktop");
            var ui=Activator.CreateInstance(ty,true);
            win=(Window)ty.GetField("Window",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(ui);
            var body=(FrameworkElement)win.Content;
            body.Measure(new Size(1152,780));body.Arrange(new Rect(0,0,1152,780));body.UpdateLayout();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            if(args.Length>0 && args[0]=="--online") {
                Press("EngineTab");Press("Check");
                PumpUntil(()=>Find<Button>("Check").IsEnabled);
                string msg=Find<TextBlock>("UpdateState").Text;
                Console.WriteLine(msg+" "+Find<TextBox>("Log").Text);
                Assert(msg.Contains("已是最新")||msg.Contains("发现新版本"),"updater");
                return 0;
            }
            var tier=Find<ComboBox>("Tier");var fight=Find<ComboBox>("Fight");
            Assert(Find<ScrollViewer>("Home").Visibility==Visibility.Visible&&Find<TextBox>("Profile").Text=="","neutral start");
            Press("Browse");
            var build=Find<TextBlock>("PTRBuild").Text;
            Assert(Regex.IsMatch(build,@"\d+\.\d+\.\d+\.\d+")&&Find<TextBlock>("Version").Text.Contains(build),"PTR build");
            CheckSamples(ui,dir);
            CheckSpecStatus(ui);
            if(((string)Field(ui,"current")).StartsWith("32e64b42")){
                Press("Probe");PumpUntil(()=>Field(ui,"probe")==null);
                var rev=(string)Field(ui,"current");
                string path=Path.Combine(dir,"cache","spec-"+rev+".tsv");
                var checks=File.ReadAllLines(path);
                Assert(checks.Length==32&&checks.Count(s=>s.EndsWith("\tok"))==30&&
                    checks.Contains("druid_balance\tfailed")&&checks.Contains("rogue_outlaw\tfailed")&&
                    Find<TextBlock>("SpecSummary").Text.Contains("30 个示例"),"built-in PTR probe");
                Press("Probe");Press("Probe");PumpUntil(()=>Field(ui,"probe")==null);
                Assert(Find<TextBlock>("ProbeStatus").Text.Contains("已停止")&&checks.SequenceEqual(File.ReadAllLines(path))&&
                    !Directory.Exists(Path.Combine(dir,"reports")),"cancel preserves earlier probe, no history");
                CheckSpecStatus(ui);
                Assert(Find<TextBlock>("ProbeStatus").Text.Contains("30 / 32"),"stored probe reloaded after switching");
                Console.WriteLine("PTR probe, cancellation, persisted results and isolation OK");
            }
            Find<ComboBox>("Class").SelectedItem="法师";
            Find<ComboBox>("Spec").SelectedItem="奥术";
            Press("Sample");var original=Find<TextBox>("Profile").Text;
            Assert(original.Contains("mage="),"select mage");
            Press("AdvancedTab");Assert(Find<Expander>("More").IsExpanded,"advanced");
            Press("HomeTab");Press("GearCard");
            Workbench(ui);
            Find<RadioButton>("Examples").IsChecked=true;Press("Sample");
            Assert(Find<TextBox>("Profile").Text==original,"restore original mage");
            var iterations=Find<ComboBox>("Iterations");
            iterations.Text="100";
            var extra=Find<TextBox>("Extra");
            extra.Text="finger1=band_of_the_swarmcaller,id=281029,bonus_id=13668,ilevel=344,gem_id=240898,enchant_id=7967";
            Find<ComboBox>("Slot").SelectedItem="戒指二";
            Find<TextBox>("ItemNumber").Text="252258";Find<TextBox>("Level").Text="334";Press("AddItem");
            Press("AllPicks");Assert(Find<WrapPanel>("Choices").Children.Count==2,"two items");
            foreach(string k in new[]{"Gear","Drops"}){
                if(k=="Drops"){Press("ReturnWork");Press("DropsTab");Press("AllPicks");}
                Press("Start");PumpUntil(()=>Find<Button>("Start").Content.ToString()=="开始比较");
                int n=Find<ListView>("Rank").Items.Count;
                Console.WriteLine(k+" "+n);
                Assert(n==(k=="Gear"?4:3),"plans");
                BatchPage(ui,n);
            }
            Press("ReturnWork");Press("ResetPicks");TestJournal(ui);
            Press("ReturnWork");Press("QuickTab");
            Find<RadioButton>("Examples").IsChecked=true;
            Find<ComboBox>("Class").SelectedItem="武僧";Find<ComboBox>("Spec").SelectedItem="踏风";Press("Sample");
            Assert(extra.Text==""&&Find<WrapPanel>("Choices").Children.Count==0,"reset candidates");
            Assert(Find<StackPanel>("Season").Visibility==Visibility.Visible&&tier.SelectedIndex==0,"PTR tier options");
            iterations.Text="1000";
            fight.SelectedIndex=1;
            Assert(Find<ComboBox>("Seconds").Text=="360","dungeon");
            for(int i=0;i<2;++i) {
                if(i==1) {
                    fight.SelectedIndex=0;
                    tier.SelectedIndex=3;
                    Assert(Find<ComboBox>("Seconds").Text=="300","normal");
                }
                Press("Start");
                PumpUntil(()=>Find<Button>("Start").Content.ToString()=="开始模拟");
                var dps=Find<TextBlock>("DPS").Text;
                string result=Find<TextBlock>("ResultTitle").Text+" "+dps+" "+Find<TextBlock>("ResultInfo").Text;
                Console.WriteLine(result);
                Assert(dps!="—" && (string)Field(Field(ui,"last"),"Mode")=="PTR","PTR simulation");
                Assert(Find<Button>("OpenReport").IsEnabled,"report");
                string path=Directory.GetDirectories(Path.Combine(dir,"reports")).OrderByDescending(x=>x).First();
                Assert(File.ReadAllLines(Path.Combine(path,"run.simc")).Where(s=>s.StartsWith("ptr=")).SequenceEqual(new[]{"ptr=1"}),"PTR engine input");
                string page=File.ReadAllText(Path.Combine(path,"report.html"));
                string plain=Regex.Replace(Regex.Replace(page,@"(?s)<(script|style)>.*?</\1>"," "),"<[^>]+>"," ");
                string summary=File.ReadAllText(Path.Combine(path,"summary.txt"));
                Assert(!Regex.IsMatch((plain+summary).Replace("PTR",""),"[a-zA-Z]"),"untranslated text");
                Assert(summary.Contains("战斗模拟摘要")&&summary.Contains("怒雷破")&&plain.Contains("平均层数曲线"),"Chinese output");
                Assert(File.Exists(Path.Combine(path,"原始数据","report.html.bak"))&&File.Exists(Path.Combine(path,"原始数据","summary.txt.bak")),"original backups");
            }
            Press("HistoryTab");
            var rows=Find<ListView>("Rows");
            Assert(rows.Items.Count>=12,"history");Find<TextBox>("Search").Text="踏风";Assert(rows.Items.Count>=2,"search");
            rows.SelectedIndex=1;Press("Restore");
            Assert((string)Field(Field(ui,"last"),"Mode")=="PTR" && fight.SelectedIndex==1 && tier.SelectedIndex==0,"restore PTR dungeon");
            Press("HistoryTab");rows.SelectedIndex=0;Press("Restore");
            Assert((string)Field(Field(ui,"last"),"Mode")=="PTR" && tier.SelectedIndex==3 && fight.SelectedIndex==0,"restore PTR tier");
            string newest=Directory.GetDirectories(Path.Combine(dir,"reports")).OrderByDescending(x=>x).First();
            string html=File.ReadAllText(Path.Combine(newest,"report.html"));
            Assert(html.Contains("</html>") && html.Contains("Content-Security-Policy") && !Regex.IsMatch(html,"src=\"https?://") && html.Contains("怒雷破") && html.Contains("已选天赋"),"offline report");
            Console.WriteLine("OK "+newest);
            return 0;
        } catch(Exception ex) {Console.WriteLine(ex.ToString());return 2;}
    }
}

