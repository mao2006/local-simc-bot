using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using SimCBot;
using Map = System.Collections.Generic.Dictionary<string, object>;

// No UI or network. Test-Planner.ps1 stages an isolated engine and the public examples.
internal static class PlannerTest
{
    static int checks;
    static string root;
    const string Raw = "monk=\"测试 角色\"\r\nspec=windwalker\r\nlevel=90\r\n" +
        "talents=Base+AA/\r\nhead=old,id=11\r\nwrist=wrap,id=22\r\n" +
        "ring1=old_a,id=31\r\nfinger2=old_b,id=32\r\ntrinket1=a,id=51\r\ntrinket2=b,id=52\r\n" +
        "# 背包头盔\r\n# head=hat_a,id=12,bonus_id=100/200\r\n" +
        "# Saved Loadout: 单体天赋\r\n# talents=Other+AA/\r\n" +
        "# 自定义注释\r\nactions+=/tiger_palm,if=energy>50\r\n";
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        ++checks;
    }
    static void Reject(Action run, string message)
    {
        try { run(); }
        catch (ArgumentException) { ++checks; return; }
        throw new Exception("应拒绝 " + message);
    }
    static RunSpec Spec(string text, string tool)
    {
        return new RunSpec { Root=root, Profile=text, Mode="PTR", Tier="auto", Style="Patchwerk",
            Tool=tool, Targets=1, Seconds=60, Iterations=12, Threads=1 };
    }
    static List<Candidate> Items(int size)
    {
        return Enumerable.Range(1,size).Select(i=>new Candidate{Key="neck",Value="test,id="+i,Title="项链 "+i}).ToList();
    }
    static void LocksAndSupplies()
    {
        Check(Planner.FightName("HeavyMovement")=="高频移动" && Planner.FightName("CastingPatchwerk")=="目标施法" &&
            Planner.FightName("CleaveAdd")=="单怪增援","战斗场景名称");
        string items=Raw+"### Weekly Reward Choices\n# trinket1=one,id=64\n### End of Weekly Reward Choices\n"+
            "# 暮色饰品 (347)\n# trinket1=two,id=65\n";
        var choices=Planner.Parse(items,"",false);
        Check(choices.Count(c=>c.Source=="宝库")==1 && choices.Count(c=>c.Source=="背包")==2,"宝库段起止标记");
        var locked=Spec(items,"Gear");
        locked.LockedSlots=new HashSet<string>{"trinket1","head"};
        var paired=Planner.Build(locked,choices);
        Check(paired.Count==3 && paired.Count==Planner.CountPlans(locked,choices) && paired.All(p=>
            Planner.Equipped(p.Profile)["trinket1"]=="a,id=51" && Planner.Equipped(p.Profile)["head"]=="old,id=11"),
            "锁定第一栏后，背包与宝库均只能换第二栏");
        Check(Planner.EquippedNames(paired.Last().Profile)["trinket2"].Contains("暮色饰品"),"替换后的配置保留候选注释");
        locked.LockedSlots.Add("trinket2");
        Check(Planner.CountPlans(locked,choices)==1,"两个栏位都锁定时只保留基准");
        Reject(()=>Planner.Build(locked,choices),"没有可替换栏位");
        locked.Tool="Drops";locked.LockedSlots.Remove("trinket1");
        Check(Planner.Build(locked,choices).Skip(1).All(p=>Planner.Equipped(p.Profile)["trinket2"]=="b,id=52"),"逐件替换也遵守锁定");
        choices.Single(c=>c.Key=="head").Locked=true;
        Check(Planner.CountPlans(Spec(items,"Drops"),choices)==5,"候选的锁定标志");
        string supplies="food=harandar_celebration\nflask=flask_of_the_blood_knights_2\npotion=potion_of_recklessness_2\n"+
            "augmentation=void_touched\ntemporary_enchant=main_hand:thalassian_phoenix_oil_2/off_hand:thalassian_phoenix_oil_2\n"+
            "# 宝典甲\nomnium_talents=136822:1/136819:1";
        string player="monk=Test\nspec=windwalker\nfood=none\nomnium_talents=136817:1\nomnium_talents+=/136815:1\ntalents=T1\n"+
            "class_talents=1:1\nspec_talents+=/2:1\nhero_talents=3:1\n";
        var extras=Planner.Parse(player,supplies,true);
        string food=ChineseReport.Lookup("harandar_celebration");
        Check(extras.Count==6 && extras.All(c=>Planner.GearOnly(c.Key)) && Regex.IsMatch(food,@"[\u4e00-\u9fff]") &&
            extras.Any(c=>c.Key=="food" && c.Title.Contains(food)) && extras.Any(c=>c.Title.Contains("宝典甲")),"六种配装选项");
        Check(!Planner.EquippedNames(player).Any() && Planner.Equipped(player)["food"]=="none","消耗品与天赋不计入穿戴装备");
        Check(!Planner.Parse(player,supplies,false).Any() && Planner.CountPlans(Spec(player,"Drops"),extras)==1,
            "掉落模式忽略所有额外配装选项");
        var combined=Planner.Build(Spec(player,"Gear"),extras);
        Check(combined.Count==64 && !combined.Last().Profile.Contains("omnium_talents+=") &&
            combined.Last().Profile.Contains("class_talents=1:1") && !combined.Last().Profile.Contains("food=none"),"独立选择消耗品与宝典");
        var replace=Planner.Build(Spec(player,"Gear"),Planner.Parse(player,"talents=T2",true)).Last().Profile;
        Check(replace.Contains("talents=T2") && !replace.Contains("class_talents=") && !replace.Contains("spec_talents+=") &&
            !replace.Contains("hero_talents=") && replace.Contains("omnium_talents+="),"完整天赋不继承旧的分项覆盖，保留独立宝典");
        Console.WriteLine("场景名称、锁定栏位、消耗品、天赋及宝典已通过。");
    }
    static void VaultCopies()
    {
        string profile=Raw+"### Weekly Reward Choices\n# finger1=r1,id=63\n# finger1=r2,id=64\n"+
            "# trinket1=t1,id=66\n# feet=boots,id=67\n### End of Weekly Reward Choices\n";
        string copy="# "+Planner.VaultCopyNote+" ";
        string added=copy+"明月指环 · 换位\nfinger2=r1,id=63\n"+
            copy+"明月指环 · 换位，附魔 7967\nfinger1=r1,id=63,enchant_id=7967\n"+
            copy+"星海饰品 · 换位\ntrinket2=t1,id=66,ilevel=345\n"+
            copy+"长靴\nfeet=boots,id=67,ilevel=345\n"+
            "# 宝库之外的手动装备\nneck=chain,id=68\n";
        var choices=Planner.Parse(profile,added,false);
        var vault=choices.Where(c=>c.Source=="宝库").ToList();
        var copies=vault.Where(c=>c.VaultCopy).ToList();
        var manual=choices.Single(c=>c.Source=="手动");
        Check(vault.Count==8 && copies.Count==4 && manual.Key=="neck" && manual.Title.Contains("宝库之外"),
            "宝库复制备注只适用于紧随其后的候选，不影响普通手动项");
        Check(copies.All(c=>!c.Title.Contains(Planner.VaultCopyNote)) && copies[1].Title.Contains("明月指环 · 换位，附魔 7967") &&
            copies[2].Title.Contains("345 级"),"复制备注和装等完整，内部标记不出现在名称里");
        foreach(string tool in new[]{"Gear","Drops"}){
            var baseline=Spec(profile,tool);
            var rows=Planner.Build(baseline,copies);
            Check(rows.Count==5 && copies.All(c=>rows.Count(r=>Planner.Equipped(r.Profile).ContainsKey(c.Key)&&
                Planner.Equipped(r.Profile)[c.Key]==c.Value)==1),"复制件只尝试指定栏位，每组最多一件");
            baseline.LockedSlots=new HashSet<string>{"finger2","trinket2"};
            Check(Planner.CountPlans(baseline,copies)==3,"复制件遵守所选栏位锁定");
        }
        var gear=Spec(profile,"Gear");
        vault.Add(manual);
        var runs=Planner.Build(gear,vault);
        Check(runs.Count==22 && runs.Count==Planner.CountPlans(gear,vault) &&
            runs.All(r=>Planner.Equipped(r.Profile).Values.Count(v=>new[]{"63","64","66","67"}.Contains(Planner.ItemId(v)))<=1),
            "原件、重复复制和其他宝库奖励互斥，手动项可自由组合");
        var same=Planner.Parse("",copy+"指环\nfinger2=r1,id=63\nfinger2=r1,id=63\n"+copy+"重复\nfinger2=r1,id=63",true);
        Check(same.Count==2 && same.Select(c=>c.Stamp).Distinct().Count()==2 && same.Count(c=>c.Source=="手动")==1,
            "相同数据可单独选手动件或宝库复制件，重复复制同一配置只保留一次");
        Console.WriteLine("宝库复制、固定栏位和来源互斥已通过。");
    }
    static void Addon()
    {
        string pasted="monk=\"测试 角色\"\\\r\nregion= \\\r\nspec=windwalker\\\r\n"+
            "\\# 戒指一：流光之戒 (340)\\\r\n\\#\r\n\r\nring1=old_a,id=31,bonus_id=2\\\r\n"+
            "\\# 暮色之戒（装等 341）\\\r\nfinger2=old_b,id=32\\\r\n"+
            "talents=Base+AA/\r\n\\# Gear from Bags\\\r\n\\# 星海戒指 (345)\\\r\n\\#\\\r\n\r\n"+
            "\\# finger1=bag_a,id=41,bonus_id=5\\\r\n\\# finger2=bag_a,id=41,bonus_id=5\\\r\n"+
            "\\# 星海戒指 (347)\\\r\n\\# finger1=bag_b,id=42,bonus_id=6\\\r\n";
        string clean=Planner.Normalize(pasted);
        Check(clean.StartsWith("monk=\"测试 角色\"\r\nspec=windwalker\r\n# 戒指一：") && !clean.Contains("\\") &&
            Planner.Normalize(clean)==clean,"清理 Markdown 并保留原始换行");
        Check(Planner.Normalize("region=cn\n# region=\nregion=\"\"\n# C:\\test\nregion=")=="region=cn\n# region=\n# C:\\test\n",
            "仅删除空 region 选项，保留注释与其余内容");
        Check(Planner.Equipped(pasted)["finger2"]=="old_b,id=32","清理角色和装备");
        var names=Planner.EquippedNames(pasted);
        Check(names.Count==2 && names["finger1"].Contains("流光之戒") && names["finger1"].Contains("340") &&
            !names["finger1"].Contains("戒指一") && names["finger2"].Contains("暮色之戒") && names["finger2"].Contains("341"),
            "穿戴装备包含名称、装等，但不重复部位");
        var picks=Planner.Parse(pasted,"",true);
        Check(picks.Count==2 && picks.All(c=>c.Source=="背包") && picks[0].Title.Contains("星海戒指") &&
            picks[0].Title.Contains("345") && picks[1].Title.Contains("347"),"同件只显示一次，空注释间隔保留名称");
        foreach(string tool in new[]{"Gear","Drops"}){
            var baseline=Spec(pasted,tool);
            Check(Planner.CountPlans(baseline,picks.Take(1).ToList())==3,"一件背包装备可以试穿两个槽");
            Check(Planner.CountPlans(baseline,picks)==(tool=="Gear"?6:5) && baseline.Profile==pasted && baseline.Batch==null,
                "预估过滤换位，且不会改写输入");
            var runs=Planner.Build(baseline,picks);
            Check(runs.Count==Planner.CountPlans(baseline,picks) && runs[0].Profile==clean,"实际数量与预估一致");
            var pairs=runs.Select(r=>Planner.Equipped(r.Profile)).Select(eq=>String.Join(",",new[]{
                Planner.ItemId(eq["finger1"]),Planner.ItemId(eq["finger2"])}.OrderBy(x=>x))).ToList();
            Check(pairs.Distinct().Count()==runs.Count && new[]{"31,32","31,41","31,42","32,41","32,42"}.All(pairs.Contains)
                && pairs.Contains("41,42")==(tool=="Gear"),"仅配装可同时替换两件，过滤互换位置");
            Check(runs.Select(r=>r.Label).Distinct().Count()==runs.Count && runs.Any(r=>r.Label.Contains("戒指二")),"方案注明实际替换位置");
        }
        string trinkets=Raw+"# trinket1=t1,id=53\n# trinket1=t2,id=54\n# trinket1=t3,id=55\n";
        var three=Planner.Parse(trinkets,"",false).Where(c=>c.Key=="trinket1").ToList();
        Check(three.Count==3 && Planner.CountPlans(Spec(trinkets,"Gear"),three)==10 &&
            Planner.CountPlans(Spec(trinkets,"Drops"),three)==7,"三件饰品可两两组合，掉落逐件试穿");
        var variants=Planner.Parse(Raw+"# 灰色指环 (343)\n# finger1=,id=32,gem_id=1,enchant_id=9\n"+
            "# 灰色指环 (343)\n# finger1=,id=32,gem_id=2,enchant_id=8\n","",true).Where(c=>c.Key=="finger1").ToList();
        Check(variants.Count==2 && variants.Select(c=>c.Title).Distinct().Count()==2 &&
            variants[0].Title.Contains("附魔 9") && variants[1].Title.Contains("宝石 2"),"同装等的不同附魔和宝石可区分");
        var upgraded=Planner.Build(Spec(Raw,"Gear"),variants);
        Check(upgraded.Count==3 && upgraded.Skip(1).All(r=>Planner.Equipped(r.Profile)["finger1"]=="old_a,id=31"),
            "同编号的新版本仅替换已穿戴的同编号装备");
        var explicitSlot=Planner.Parse(Raw,"finger2=other,id=38\n",true).Where(c=>c.Key=="finger2").ToList();
        Check(explicitSlot.Single().Source=="手动" && Planner.CountPlans(Spec(Raw,"Gear"),explicitSlot)==2,"手动只替换指定槽位");
        var swapped=Planner.Parse("","finger1=old_b,id=32\nfinger2=old_a,id=31",true);
        Check(Planner.CountPlans(Spec(Raw,"Gear"),swapped)==1,"与当前配置完全一致的互换只保留基准");
        string vault=Raw+"# Saved Loadout: 多目标\n#\n\n# talents=Other+BB/\n"+
            "# Gear from Great Vault\n# shoulders=cap,id=61\n# feet=boots,id=62\n# finger1=r1,id=63\n# finger1=r2,id=64\n"+
            "# Gear from Bags\n# neck=,id=65\n";
        var choices=Planner.Parse(vault,"",true);
        Check(choices.Count(c=>c.Source=="宝库")==4 && choices.Count(c=>c.Source=="背包")==2 &&
            choices.Count(c=>c.Source=="天赋")==2 && choices.Any(c=>c.Title.Contains("多目标")),"正确识别背包、宝库和天赋名");
        var sets=Planner.Build(Spec(vault,"Gear"),choices);
        Check(sets.Count==7*2*2*3 && sets.Count==Planner.CountPlans(Spec(vault,"Gear"),choices),"宝库、背包和天赋组合总数");
        foreach(var set in sets){
            var eq=Planner.Equipped(set.Profile);
            Check(eq.Count(pair=>new[]{"61","62","63","64"}.Contains(Planner.ItemId(pair.Value)))<=1 &&
                Regex.Matches(set.Profile,"(?m)^talents=").Count==1,"每个方案最多一件宝库和一套天赋");
        }
        var tooMany=Planner.Parse(Raw+String.Join("\n",Enumerable.Range(1,100).Select(i=>"# finger1=,id="+(i+1000))),"",false);
        Check(Planner.CountPlans(Spec(Raw,"Gear"),tooMany)==129 && Planner.CountPlans(Spec(Raw,"Drops"),tooMany)==129,
            "超限快速返回 129");
        Console.WriteLine("插件文本清理、双栏位、宝库与天赋互斥、预估数量已通过。");
    }
    static void Unit()
    {
        var invalidMode=Spec(Raw,"Quick");
        invalidMode.Mode="unsupported";
        Reject(()=>Simulation.BuildInput(invalidMode),"非 PTR 模式");
        CheckPtrInput(Simulation.BuildInput(Spec(Raw+"ptr=0\nptr=1\n","Quick")));
        string more = "HEAD=\"old,id=11\"\nhead=hat_a,id=12,bonus_id=100/200\n" +
            "# 第二头盔\nhead=hat_b,id=13,ilevel=345\nwrists=wrap,id=22\nwrist=band,id=23\ntalents=Base+AA/";
        var eq = Planner.Equipped(Raw);
        Check(eq["wrists"]=="wrap,id=22" && eq["finger1"]=="old_a,id=31","部位别名");
        Check(Planner.Player(Raw)=="测试 角色" && Planner.Identify(Raw)=="踏风武僧","中文角色识别");
        Check(Planner.Identify("deathknight=X\nspec=unholy")=="邪恶死亡骑士","死亡骑士识别");
        Check(Planner.Identify("demonhunter=X\nspecialization=havoc")=="浩劫恶魔猎手","恶魔猎手识别");
        var gear = Planner.Parse(Raw,more,true);
        var drops = Planner.Parse(Raw,more,false);
        Check(gear.Count==4 && drops.Count==3,"跳过重复候选、已穿装备和掉落模式的天赋");
        Check(gear.Count(c=>c.Key=="head")==2 && gear.Count(c=>c.Key=="wrists")==1,"同一部位的可选项");
        Check(gear.Single(c=>c.Key=="talents").Value=="Other+AA/","天赋代码完整保留");
        Check(gear.Single(c=>c.Key=="talents").Title.Contains("单体天赋"),"天赋方案名称");
        Check(gear.Any(c=>c.Title.Contains("第二头盔") && c.Title.Contains("345")),"显示候选装备注释与等级");
        var baseline=Spec(Raw,"Gear");
        var plans=Planner.Build(baseline,gear);
        Check(plans.Count==12,"配装数量应为 3 × 2 × 2，含当前配置");
        Check(plans[0].Profile==Raw && baseline.Profile==Raw,"保留原始代码、换行与注释");
        Check(plans.All(p=>p.Batch==baseline.Batch) && !String.IsNullOrEmpty(baseline.Batch),"批次一致");
        var combinations=new HashSet<string>();
        foreach(var plan in plans)
        {
            var next=Planner.Equipped(plan.Profile);
            string input=Simulation.BuildInput(plan);
            foreach(string k in new[]{"head","wrist(?:s)?","talents"})
                Check(Regex.Matches(input,"(?m)^"+k+"=").Count==1,"同部位只能有一个生效值");
            Check(plan.Profile.Contains("# 自定义注释") && plan.Profile.Contains("actions+=/tiger_palm,if=energy>50"),"保留其他配置");
            Check(combinations.Add(next["head"]+"|"+next["wrists"]+"|"+next["talents"]),"组合不可重复");
        }
        Check(plans.Count(p=>Planner.Equipped(p.Profile)["talents"]=="Other+AA/")==6,"天赋参与配装组合");
        var single=Planner.Build(Spec(Raw,"Drops"),drops);
        Check(single.Count==4,"掉落只做逐件替换");
        Check(single.Skip(1).All(p=>Planner.Equipped(p.Profile).Count(t=>eq[t.Key]!=t.Value)==1),"每个掉落方案只替换一个部位");
        Check(single.All(p=>p.Profile.Contains("talents=Base+AA/")),"逐件替换不改变天赋");
        var conflicts=Planner.Parse("","ring1=same,id=32,bonus_id=2\ntrinket2=same,id=51,bonus_id=3",true);
        Reject(()=>Planner.Build(Spec(Raw,"Drops"),conflicts),"重复佩戴同一戒指或饰品");
        var swap=Planner.Build(Spec(Raw,"Gear"),Planner.Parse("","finger1=b,id=32\nfinger2=a,id=31",true));
        Check(swap.Count==2 && Planner.Equipped(swap[1].Profile)["finger2"]=="a,id=31","互换两枚戒指时仅保留完整组合");
        foreach(var tool in new[]{"Gear","Drops"})
        {
            Reject(()=>Planner.Build(Spec(Raw,tool),Items(0)),"没有候选的批次");
            Check(Planner.Build(Spec(Raw,tool),Items(127)).Count==128,"单批边界为含基础方案共 128 项");
            Reject(()=>Planner.Build(Spec(Raw,tool),Items(128)),"超限批次");
        }
        var many=Planner.Slots.Keys.Take(8).Select(k=>new Candidate{Key=k,Value="item,id=90",Title=k}).ToList();
        Reject(()=>Planner.Build(Spec(Raw,"Gear"),many),"组合数量超过限制");
        string bulk=String.Join("\n",Items(500).Select(c=>c.Key+"="+c.Value));
        Check(Planner.Parse("",bulk,true).Count==500,"允许导入 500 个候选");
        Reject(()=>Planner.Parse("",bulk+"\nneck=extra,id=501",true),"导入超过 500 项");
        foreach(string value in new[]{"input=../profile.simc","output=../out.txt","html=C:\\result.html","../profile.simc",
            "profileset.test+=head=foo","head=value output=out.txt","head=$(value)","head=bad\"quote"})
        {
            Reject(()=>Planner.Parse("",value,true),"候选中的附加指令或无效值");
            Reject(()=>Simulation.BuildInput(Spec(Raw+value,"Gear")),"角色代码中的附加指令或无效值");
        }
        Reject(()=>Simulation.BuildInput(Spec(Raw+"mage=Another","Quick")),"一个配置包含多个角色");
        Check(Planner.Build(Spec(Raw,"Quick"),gear).Count==1,"普通模拟不展开候选");
        Check(Planner.Build(Spec(Raw,"Advanced"),gear).Count==1,"高级模拟不展开候选");
        Console.WriteLine("候选解析、组合、互斥、原始代码和批量限制已通过。");
    }
    static void CheckPtrInput(string input)
    {
        Check(Regex.Matches(input,@"(?im)^ptr\s*=").Count==1 && Regex.IsMatch(input,@"(?m)^ptr=1\r?$"),
            "模拟输入只能使用 PTR，忽略角色配置中的重复版本选项");
    }
    static string Example(string key,string fallback)
    {
        string examples=Path.Combine(root,"examples");
        string path=Path.Combine(examples,key+"_PTR.simc");
        return File.Exists(path)?path:Path.Combine(examples,fallback);
    }
    static void Catalog()
    {
        string examples=Path.Combine(root,"examples");
        var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var classes=new HashSet<string>();
        var overrides=new HashSet<string>();
        foreach(string row in File.ReadAllLines(Path.Combine(examples,"catalog.tsv")))
        {
            if(String.IsNullOrWhiteSpace(row))continue;
            var cells=row.Split('\t');
            Check(cells.Length==5,"示例目录列数");
            string expected=cells[3]+cells[2];
            string path=Example(cells[0]+"_"+cells[1],cells[4]);
            string profile=File.ReadAllText(path);
            Check(files.Add(path),"目录中存在重复示例 "+path);
            classes.Add(cells[0]);
            if(path.EndsWith("_PTR.simc",StringComparison.OrdinalIgnoreCase))overrides.Add(path);
            Check(Planner.Identify(profile)==expected,"示例专精与目录不符 "+path);
            CheckPtrInput(Simulation.BuildInput(Spec(profile,"Quick")));
        }
        Check(classes.Count==13 && files.Count>=32,"PTR 示例目录覆盖 13 个职业和全部已收录专精");
        Check(overrides.SetEquals(Directory.GetFiles(examples,"*_PTR.simc")),"示例目录应覆盖全部 PTR 专用文件");
        Console.WriteLine("{0} 个职业、{1} 份 PTR 示例的专精和输入已通过，其中 {2} 份使用专用文件。",classes.Count,files.Count,overrides.Count);
    }
    static void RunBatch(string tool, string example, string specialization, string options)
    {
        string path=Example(example,example+".simc");
        string profile=File.ReadAllText(path);
        var b=Spec(profile,tool);
        string commit=File.ReadAllText(Path.Combine(root,"active.txt")).Trim();
        b.Revision=commit;
        var candidates=Planner.Parse("",options,tool=="Gear");
        var runs=Planner.Build(b,candidates);
        Check(runs.Count==(tool=="Gear"?4:3),"两件装备对应的方案数");
        var reader=new JavaScriptSerializer {MaxJsonLength=67108864};
        foreach(var run in runs)
        {
            var result=Simulation.Run(run,null,CancellationToken.None);
            Check(result.Spec==specialization && result.Tool==tool && result.Batch==b.Batch && result.Label==run.Label,"结果与方案匹配");
            Check(result.Dps>0 && result.Mode=="PTR" && result.Commit==commit,"PTR 内核修订号、游戏版本和正值伤害");
            string dir=result.DirectoryPath;
            CheckPtrInput(File.ReadAllText(Path.Combine(dir,"run.simc")));
            Check(File.ReadAllText(Path.Combine(dir,"profile.simc"))==run.Profile,"保存的方案与原始输入一致");
            var data=(Map)reader.DeserializeObject(File.ReadAllText(Path.Combine(dir,"report.json")));
            var dbc=(Map)((Map)((Map)data["sim"])["options"])["dbc"];
            Check((string)dbc["version_used"]=="PTR" && (string)((Map)dbc["PTR"])["wow_version"]==result.Version,
                "内核实际使用的 PTR 数据版本与结果一致");
            var player=(Map)((object[])((Map)data["sim"])["players"])[0];
            var eq=Planner.Equipped(run.Profile);
            foreach(string k in candidates.Select(c=>c.Key))
            {
                string encoded=(string)((Map)((Map)player["gear"])[k])["encoded_item"];
                Check(Planner.ItemId(encoded)==Planner.ItemId(eq[k]),"内核实际使用计划中的装备");
            }
            string html=File.ReadAllText(Path.Combine(dir,"report.html"));
            Check(html.Contains(specialization) && html.Contains("首位伤害来源") && html.Contains("已选天赋") &&
                html.Contains("Content-Security-Policy") && !html.Contains("<iframe") && html.Contains("</html>"),"离线中文报告");
            Check(File.ReadAllText(Path.Combine(dir,"summary.txt")).Contains(specialization),"中文文本摘要");
            var collected=(Map)player["collected_data"];
            if(tool=="Gear")
            {
                double owner=Convert.ToDouble(((Map)collected["dmg"])["mean"]);
                double total=Convert.ToDouble(((Map)collected["compound_dmg"])["mean"]);
                Check(((Map)player["stats_pets"]).Count>0 && total>owner && html.Contains("宠物与召唤物占"),"宠物输出已计入");
            } else {
                Check((string)player["role"]=="tank" && collected.ContainsKey("dtps") && html.Contains("每秒吸收量"),"坦克统计");
            }
        }
        Check(Simulation.History(root).Count(r=>r.Batch==b.Batch)==runs.Count,"历史记录完整且属于同一批次");
        Check(b.Profile==profile && File.ReadAllText(path)==profile,"原始角色代码与样例文件不变");
        Console.WriteLine("{0} · {1} · {2} 个方案通过",specialization,Planner.ToolName(tool),runs.Count);
    }
    static int Main(string[] args)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        try {
            root=AppDomain.CurrentDomain.BaseDirectory;
            Check(!Directory.Exists(Path.Combine(root,"reports")),"请使用独立的空测试目录");
            Unit();
            Addon();
            VaultCopies();
            LocksAndSupplies();
            var limit=Spec("mage=\"示例\"\nspec=frost\nhead=,id=271564\nchest=,id=271567\nhands=,id=271565\nlegs=,id=271563\nshoulder=,id=123","Gear");
            limit.MinimumSet=4;
            var swaps=Planner.Parse(limit.Profile,"head=,id=456\nshoulder=,id=271562",true);
            Check(Planner.Build(limit,swaps).Count==3&&Planner.CountPlans(limit,swaps)==3,"套装换位时保留同批换入的组合");
            limit.DisabledBuffs="bloodlust,invalid";
            var text=Simulation.BuildInput(limit);
            Check(text.Contains("override.bloodlust=0")&&!text.Contains("invalid"),"只传入真实团队增益");
            Catalog();
            RunBatch("Gear","hunter_beast_mastery","野兽控制猎人",
                "finger1=pilfered_precious_band,id=251148,bonus_id=10835/12854/13440,gem_id=240914,enchant_id=7967\n"+
                "finger2=loa_worshipers_band,id=251513,bonus_id=13751/13836/12497,gem_id=240914,enchant_id=7967");
            RunBatch("Drops","monk_brewmaster","酒仙武僧",
                "finger1=band_of_the_swarmcaller,id=281029,bonus_id=13668,ilevel=334,gem_id=240898,enchant_id=7967\n"+
                "finger2=sickening_signet_of_atroxus,id=252258,bonus_id=13668,ilevel=334,gem_id=240898,enchant_id=7967");
            var history=Simulation.History(root);
            Check(history.Count==7 && history.All(r=>r.Mode=="PTR"),"真实模拟历史均为 PTR");
            var invalid=Spec(Raw,"Quick"); invalid.Revision="../other";
            try { Simulation.Run(invalid,null,CancellationToken.None); throw new Exception("版本路径未拒绝"); }
            catch(InvalidDataException) {++checks;}
            foreach(string path in new[]{@"head=..\profile.simc","head=../profile.simc",@"talents=C:\test.simc"})
                Reject(()=>Planner.Parse("",path,true),"非候选文件路径");
            Console.WriteLine("全部通过，共 {0} 项检查，含 7 次真实内核模拟。",checks);
            return 0;
        } catch(Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
