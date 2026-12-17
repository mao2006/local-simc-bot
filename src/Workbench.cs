using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SimCBot {
    internal sealed partial class Desktop {
        readonly string[] pages={"Intro","Items","Find","Enhance","Supplies","Folio","Talents","Picked"};
        readonly HashSet<string> locks=new HashSet<string>();
        readonly HashSet<string> checkedGear=new HashSet<string>();
        string page="Items";
        bool rebuilding;
        int SetFloor {get{return tool=="Gear"&&Get<FrameworkElement>("SetLimit").Visibility==Visibility.Visible?Math.Max(0,Box("Minimum").SelectedIndex)*2:0;}}
        IEnumerable<CheckBox> BuffOptions(){return Get<System.Windows.Controls.Primitives.UniformGrid>("BuffGrid").Children.OfType<CheckBox>();}
        void SetBuffs(string disabled){
            var off=(disabled??"").Split(',');
            foreach(var b in BuffOptions())b.IsChecked=!off.Contains((string)b.Tag);
            Get<Expander>("BuffSettings").IsEnabled=!Checked("NoBuff");
        }
        static string Part(string key){
            return key.StartsWith("finger")?"戒指":key.StartsWith("trinket")?"饰品":Planner.Slots[key];
        }
        void InitWorkbench(){
            InitBonuses();InitItemEditor();InitItemSearch();
            Box("Minimum").SelectedIndex=0;
            Box("Minimum").SelectionChanged+=delegate{if(ready)Count();};
            foreach(var pair in Simulation.RaidBuffs){
                var b=new CheckBox{Tag=pair.Key,Content=pair.Value,Margin=new Thickness(0,4,0,4),IsChecked=true};
                b.Click+=delegate{ClearResult();};
                Get<System.Windows.Controls.Primitives.UniformGrid>("BuffGrid").Children.Add(b);
            }
            Get<CheckBox>("NoBuff").Click+=delegate{Get<Expander>("BuffSettings").IsEnabled=!Checked("NoBuff");};
            foreach(string k in pages)Get<RadioButton>(k+"Tab").Checked+=delegate{SetPage(k);};
            Click("EditSource",()=>SetPage("Intro"));
            Click("CopyProfile",()=>{if(profile.Text.Length>0){Clipboard.SetText(profile.Text);Say("已复制角色配置。");}});
            Click("Zoom",delegate{
                Get<RadioButton>("Addon").IsChecked=true;
                var edit=new TextBox{Text=profile.Text,AcceptsReturn=true,AcceptsTab=true,FontFamily=profile.FontFamily,FontSize=15,
                    Background=Ink("#101620"),Foreground=Ink("#E2EBF5"),CaretBrush=Ink("#6EEEE1"),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(16)};
                var apply=new Button{Content="应用修改",Style=(Style)Window.FindResource("Go"),HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(12)};
                var body=new DockPanel();DockPanel.SetDock(apply,Dock.Bottom);body.Children.Add(apply);body.Children.Add(edit);
                var dlg=new Window{Owner=Window,Title="编辑角色配置 · 关闭窗口放弃修改",Content=body,Background=Ink("#19212E"),WindowState=WindowState.Maximized};
                apply.Click+=delegate{dlg.DialogResult=true;};
                if(dlg.ShowDialog()==true&&edit.Text!=profile.Text)LoadText(edit.Text);
            });
            Click("CopyTalent",delegate{
                var c=Box("SavedTalent").SelectedItem as Candidate;
                if(c!=null&&c.Value!=""){Clipboard.SetText(c.Value);Say("已复制"+c.Title+"的天赋代码。");}
            });
            Click("AddTalent",delegate{
                var code=Regex.Replace(Get<TextBox>("TalentCode").Text.Trim(),@"(?i)^talents\s*=\s*","").Trim('"');
                if(!Regex.IsMatch(code,@"\A[A-Za-z0-9+/]{10,4096}={0,2}\z"))throw new ArgumentException("请粘贴游戏内导出的完整天赋代码。");
                string title=Get<TextBox>("TalentName").Text.Trim();
                AddOption("talents",code,title==""?"自定义天赋 "+Box("SavedTalent").Items.Count:title);
                Get<TextBox>("TalentCode").Clear();Get<TextBox>("TalentName").Clear();
            });
            Click("ResetPicks",delegate{
                ClearPlan();Get<TextBox>("Extra").Clear();RefreshCandidates();SetPage("Items");Say("已清空候选选择，角色原始配置保持不变。");
            });
            Box("TalentPicker").SelectionChanged+=delegate{ClearResult();};
            Box("PartFilter").ItemsSource=new[]{"全部部位"}.Concat(Planner.Slots.Keys.Where(k=>!Planner.GearOnly(k)).Select(Part).Distinct()).ToList();
            Box("OriginFilter").ItemsSource=new[]{"全部来源","背包","宝库","手册","手动"};
            Box("PartFilter").SelectedIndex=Box("OriginFilter").SelectedIndex=0;
            foreach(string k in new[]{"OriginFilter","PartFilter"})Box(k).SelectionChanged+=delegate{FilterPicks();};
            Get<TextBox>("ItemFilter").TextChanged+=delegate{FilterPicks();};
            Get<CheckBox>("Precise").Click+=delegate{ClearResult();};
        }
        void ClearPlan(){
            locks.Clear();checkedGear.Clear();Get<WrapPanel>("Choices").Children.Clear();
            Box("Minimum").SelectedIndex=0;
            Get<TextBox>("TalentName").Clear();Get<TextBox>("TalentCode").Clear();
            Box("OriginFilter").SelectedIndex=Box("PartFilter").SelectedIndex=0;
            Get<TextBox>("ItemFilter").Clear();
        }
        void SetPage(string k){
            if(!Comparing)return;
            if(tool=="Drops"&&(k=="Supplies"||k=="Folio"||k=="Talents"))k="Items";
            page=k;
            var tab=Get<RadioButton>(k+"Tab");
            if(tab.IsChecked!=true){tab.IsChecked=true;return;}
            WorkspaceLayout();
            Get<ScrollViewer>("LeftScroll").ScrollToHome();
        }
        void WorkspaceLayout(){
            bool gear=tool=="Gear",intro=!Comparing||page=="Intro",empty=Planner.Identify(profile.Text)=="";
            Show("Sections",Comparing);Show("SourceArea",intro||empty);Show("EditSource",!intro&&!empty);
            Get<Border>("Identity").Margin=new Thickness(0,intro||empty?13:0,0,0);
            Show("QuickTalent",!Comparing&&Box("TalentPicker").Items.Count>1);
            Show("Candidates",!intro);Show("Explanation",!Comparing);
            Show("Precise",Comparing);
            Show("SetLimit",gear&&Text("SetInfo").Text!="");
            foreach(string k in pages.Skip(1)){
                Show(k,page==k);Show(k+"Tab",gear||!(k=="Supplies"||k=="Folio"||k=="Talents"));
            }
            Show("Manual",page=="Find"||page=="Picked"||page=="Items"||parseError!="");
            Show("AllPicks",page!="Picked"&&page!="Find");Show("ClearPicks",page!="Find");
            switch(page){
                case "Items": SectionText(gear?"装备组合":"逐件试穿",gear?"背包戒指和饰品会自动尝试两栏。锁定要保留的装备，每组最多选一件宝库奖励。":"每次仅换一件。可从背包、宝库或物品库挑选装备。");break;
                case "Find": SectionText("物品库","按副本与首领筛选掉落，或从职业示例、套装和自定义清单添加装备。");break;
                case "Enhance": SectionText("复制与修改","以现有物品为起点，调整装等、附魔、宝石或制造属性。原装备保留用于比较。");break;
                case "Supplies": SectionText("消耗品","每类选择一个或多个候选。未更改的项目沿用角色原配置和内核默认值。");break;
                case "Folio": SectionText("宝典配置","复制当前符文组合并调整节点，加入比较后可继续创建其他方案。");break;
                case "Talents": SectionText("天赋方案","勾选游戏内保存的方案，或添加自定义代码。每套天赋都将与所选装备组合。");break;
                case "Picked": SectionText("本次选择","取消勾选即可移出比较。预览模拟输入可逐个检查最终配置。");break;
            }
            FilterPicks();
        }
        void SectionText(string heading,string hint){Text("CandidateTitle").Text=heading;Text("CandidateHelp").Text=hint;}
        void FilterPicks(){
            if(!ready||!Comparing||rebuilding)return;
            string term=Get<TextBox>("ItemFilter").Text.Trim();
            Show("SearchHint",term=="");
            int visible=0;
            foreach(var b in Choices()){
                var c=(Candidate)b.Tag;
                bool item=!Planner.GearOnly(c.Key);
                bool hit=page=="Items"?item&&(Box("PartFilter").SelectedIndex<=0||Part(c.Key)==Box("PartFilter").SelectedItem as string)
                    &&(Box("OriginFilter").SelectedIndex<=0||c.Source==Box("OriginFilter").SelectedItem as string)
                    &&(c.Title+" "+Planner.ItemId(c.Value)).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0:
                    page=="Picked"?b.IsChecked==true:page=="Talents"?c.Key=="talents":page=="Folio"?c.Key=="omnium_talents":
                    page=="Supplies"?!item&&c.Key!="talents"&&c.Key!="omnium_talents":
                    page=="Enhance"||page=="Find"?item&&(c.Source=="手动"||c.Source=="手册"||c.VaultCopy):false;
                b.Visibility=hit?Visibility.Visible:Visibility.Collapsed;
                if(hit)visible++;
            }
            Text("NoChoices").Text=visible>0||parseError!=""?"":page=="Items"?"当前筛选下没有装备。可切换到物品库添加候选。":
                page=="Talents"?"未发现其他天赋，可添加自定义天赋。":page=="Picked"?"还没有勾选方案。":"添加后可在此查看候选。";
            Btn("AllPicks").IsEnabled=visible>0;
        }
        void VersionNote(string text){
            string build=Regex.Match(text,@"(?im)^#\s*WoW\s+(\d+\.\d+\.\d+\.\d+)").Groups[1].Value;
            bool match=build==""||build==Text("PTRBuild").Text;
            Text("VersionNotice").Text=match?"使用测试服数据  ·  "+Text("PTRBuild").Text:
                "导出版本 "+build+" 与测试服 "+Text("PTRBuild").Text+" 不同，仍按测试服模拟。请核对天赋和装备。";
            Text("VersionNotice").Foreground=Ink(match?"#7BE6C9":"#FFC780");
        }
        void ReadCharacter(string text){
            VersionNote(text);
            var names=Planner.EquippedNames(text);var values=Planner.Equipped(text);
            string info;
            var ids=Planner.SetItems(text,out info);
            Text("SetInfo").Text=info;
            int worn=names.Keys.Count(k=>ids.Contains(Planner.ItemId(values[k])));
            for(int i=1;i<=2;i++)((ComboBoxItem)Box("Minimum").Items[i]).IsEnabled=worn>=i*2;
            if(Box("Minimum").SelectedIndex*2>worn)Box("Minimum").SelectedIndex=0;
            var pane=Get<WrapPanel>("Loadout");pane.Children.Clear();
            var pinned=Get<WrapPanel>("Locks");pinned.Children.Clear();
            locks.RemoveWhere(k=>!names.ContainsKey(k));
            var levels=new List<int>();
            foreach(var pair in names){
                string key=pair.Key, name=pair.Value,v=values[key];
                var m=Regex.Match(name,@"(\d+) 级");
                if(m.Success)levels.Add(Int32.Parse(m.Groups[1].Value));
                var tile=new Button{Content=Planner.Slots[key]+"   "+name,ToolTip="复制并修改\n"+v,Margin=new Thickness(0,4,8,2),
                    FontSize=13,Foreground=Ink("#BFDAE4"),Padding=new Thickness(10,8,10,8),MinWidth=215,HorizontalContentAlignment=HorizontalAlignment.Left};
                tile.Click+=delegate{OpenItem(key,v,name);};
                pane.Children.Add(tile);
                if(key.StartsWith("finger")||key.StartsWith("trinket")){
                    var box=new CheckBox{Content="锁定"+Planner.Slots[key],Tag=key,IsChecked=locks.Contains(key),ToolTip=name,Margin=new Thickness(0,3,16,6),FontSize=13};
                    box.Click+=delegate{if(box.IsChecked==true)locks.Add(key);else locks.Remove(key);Count();};
                    pinned.Children.Add(box);
                }
            }
            if(levels.Count>0&&levels.Count==names.Count){
                if(levels.Count==15&&!names.ContainsKey("off_hand")&&names.ContainsKey("main_hand"))
                    levels.Add(Int32.Parse(Regex.Match(names["main_hand"],@"(\d+) 级").Groups[1].Value));
                Text("ProfileMeta").Text+="    ·    平均装等 "+levels.Average().ToString("F1");
            }
            Show("Equipped",names.Count>0);
            ReadBonuses(text);
            var talents=new List<Candidate>();
            if(values.ContainsKey("talents"))talents.Add(new Candidate{Title="当前天赋",Key="talents",Value=values["talents"]});
            try{talents.AddRange(Planner.Parse(text,"",true).Where(c=>c.Key=="talents"));}catch(ArgumentException){}
            Box("TalentPicker").ItemsSource=talents;Box("TalentPicker").SelectedIndex=talents.Count>0?0:-1;
            if(!Comparing)Show("QuickTalent",talents.Count>1);
        }
        void OpenItem(string key,string value,string name,bool vaultCopy=false){
            try{
                if(!Comparing)StartTool("Gear");
                SetPage("Enhance");EditItem(key,value,name,vaultCopy);
            }catch(Exception e){Alert(e.Message);}
        }
        void AddOption(string key,string value,string title,bool vaultCopy=false){
            if(!Comparing||!Planner.Slots.ContainsKey(key)||String.IsNullOrWhiteSpace(value))return;
            key=Planner.Canon(key);value=value.Trim();
            if(value.Any(Char.IsWhiteSpace)||value.Any(Char.IsControl))throw new ArgumentException("请检查候选项，不能包含空格或换行。");
            title=Regex.Replace(title??"",@"[\r\n=#]+"," ").Trim();
            if(vaultCopy)title=Planner.VaultCopyNote+" "+title;
            var extra=Get<TextBox>("Extra");
            string id=Planner.OptionId(key,value,vaultCopy);
            Func<CheckBox> find=()=>Choices().FirstOrDefault(b=>((Candidate)b.Tag).Stamp==id);
            var hit=find();
            if(hit==null){
                var eq=Planner.Equipped(profile.Text);
                if(eq.ContainsKey(key)&&eq[key]==value){Say("与当前配置相同，无需重复添加。");return;}
                string proposed=(extra.Text.TrimEnd()+"\n"+(title==""?"":"# "+title+"\n")+key+"="+value).Trim();
                Planner.Parse(profile.Text,proposed,tool=="Gear");
                extra.Text=proposed;hit=find();
            }
            if(hit==null){Say("该候选与现有配置相同，或不适用于当前工具。");return;}
            hit.IsChecked=true;Count();Say("已加入比较   ·   "+((Candidate)hit.Tag).Title);
        }
        CheckBox OptionCard(Candidate c,bool marked){
            var card=new StackPanel{Width=238,Margin=new Thickness(5,0,0,0)};
            var line=new DockPanel();
            var source=new TextBlock{Text=c.Source,FontSize=12,Foreground=Ink("#82E6CE"),VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(source,Dock.Right);line.Children.Add(source);
            line.Children.Add(new TextBlock{Text=c.Title,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Ink("#E5EBF6"),Margin=new Thickness(0,0,7,0)});
            card.Children.Add(line);
            var sub=new DockPanel{Margin=new Thickness(0,4,0,0)};
            bool item=!Planner.GearOnly(c.Key);
            if(item||c.Key=="talents"){
                var edit=new Button{Content=item?"复制修改":"复制代码",Foreground=Ink("#8BDCCE"),FontSize=12,Padding=new Thickness(7,3,7,3)};
                edit.Click+=delegate(object s,RoutedEventArgs e){
                    e.Handled=true;
                    if(item)OpenItem(c.Key,c.Value,c.Title,c.VaultCopy);
                    else try{Clipboard.SetText(c.Value);Say("已复制天赋代码。");}catch(Exception ex){Alert(ex.Message);}
                };
                DockPanel.SetDock(edit,Dock.Right);sub.Children.Add(edit);
            }
            var detail=item?"编号 "+Planner.ItemId(c.Value)+(c.Value.Contains("gem_id=")?"  ·  宝石":"")+(c.Value.Contains("enchant_id=")?"  ·  附魔":""):
                c.Key=="talents"?"天赋代码  ·  "+c.Value.Length+" 位":c.Key=="omnium_talents"?"宝典  ·  "+c.Value.Split('/').Length+" 项":"消耗品";
            sub.Children.Add(new TextBlock{Text=detail,FontSize=12,Foreground=Ink("#9CB1C9"),VerticalAlignment=VerticalAlignment.Center});
            card.Children.Add(sub);
            var box=new CheckBox{Content=card,IsChecked=marked,ToolTip=c.Title+"\n"+c.Key+"="+c.Value,Tag=c,Margin=new Thickness(0,7,15,7)};
            box.Click+=delegate{Count();};return box;
        }
        void UpdateChoices(){
            if(!Comparing||loading)return;
            var pane=Get<WrapPanel>("Choices");
            rebuilding=true;parseError="";
            try{
                var list=Planner.Parse(profile.Text,Get<TextBox>("Extra").Text,tool=="Gear");
                pane.Children.Clear();
                foreach(var c in list.OrderBy(x=>Planner.Slots.Keys.ToList().IndexOf(x.Key)))
                    pane.Children.Add(OptionCard(c,checkedGear.Contains(c.Stamp)));
                var talents=list.Where(c=>c.Key=="talents").ToList();
                var eq=Planner.Equipped(profile.Text);
                if(eq.ContainsKey("talents"))talents.Insert(0,new Candidate{Title="当前天赋",Key="talents",Value=eq["talents"]});
                Box("SavedTalent").ItemsSource=talents;Box("SavedTalent").SelectedIndex=talents.Count>0?0:-1;
                Btn("CopyTalent").IsEnabled=talents.Count>0;
                ReadItems(profile.Text,list);
            }catch(ArgumentException e){parseError=e.Message;pane.Children.Clear();}
            finally{rebuilding=false;}
            WorkspaceLayout();Count();
        }
        void Count(){
            if(rebuilding||!Comparing)return;
            var sel=SelectedPicks();
            foreach(var b in Choices()){
                string id=((Candidate)b.Tag).Stamp;
                if(b.IsChecked==true)checkedGear.Add(id);else checkedGear.Remove(id);
            }
            int n=Planner.CountPlans(new RunSpec{Profile=profile.Text,Tool=tool,LockedSlots=locks,MinimumSet=SetFloor},sel);
            string count=sel.Count+" 项已选    ·    "+(n>128?"超过 128 个方案，请减少选择":n==1&&sel.Count>0?"没有可替换的组合，请检查锁定栏位":"共 "+n+" 个方案（含当前配置）");
            Text("Count").Text=parseError!=""?parseError:count;
            Text("Count").Foreground=Ink(parseError!=""||n>128||n==1&&sel.Count>0?"#FFBA87":"#7AE4CA");
            Text("PlanInfo").Text=Text("Count").Text;
            Get<RadioButton>("PickedTab").Content=sel.Count>0?"已选 "+sel.Count:"已选";
            FilterPicks();ClearResult();
        }
    }
}
