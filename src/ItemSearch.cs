using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace SimCBot
{
    internal sealed partial class Desktop
    {
        // Snapshot 32e64b42: PTR SimC report gear.ilevel for sample lines without an
        // explicit ilevel, keyed by item id and exact bonus_id. Never write these
        // display hints into a profile or assume a level for a user-supplied item.
        static Dictionary<string,int> ExampleItemLevels(){
            var result=new Dictionary<string,int>();
            foreach(string code in "239656:8960/12214/12214/12384/13622/13667/9627 244573:1808/8790/8960/12066/12214/12384/13622/13667/9627 244576:1808/8790/8960/12066/12214/12384/13622/13667/9627 244584:1808/8960/12214/12214/12384/13622/13667/9627".Split(' ')) result[code]=285;
            foreach(string code in "193701:3148/4786/12806 193712:12806/13577 249913:1808/3170/4786/4800/12806 250022:12806/13574/13574/13574/13574/13574/13574/13574 250023:12806/13575/13575/13575/13575/13575/13575/13575 250025:12806/13574/13574/13574/13574/13574/13574/13574 250027:12806/13575/13575/13575/13575/13575/13575/13575 251093:12806/13577/13668 251096:12806/13577/13668 251162:4786/12806 251210:12806/13577 251217:12806/13577/13668 260235:12806/13577".Split(' ')) result[code]=289;
            foreach(string code in "237828:8790/8960/12384/13751/13836/12497 237828:8793/8960/12214/12384/13751/13836/9627 237828:8960/12384/13751/13836/9627 237832:8960/12384/13750/13751/13836/9627 237834:8790/8960/12384/13750/13751/13836/12497 237834:8790/8960/13454/13750/13751/13836/9627 237834:8791/8960/12214/12384/13667/13750/13751/13836/12497 237834:8793/8960/12384/13750/13751/13836/12497 237834:8960/12384/13750/13751/13836/9627 237840:8791/8960/12214/13751/13771/13836/9627 237847:8793/8960/13751/13771/13836/12497 239649:8790/8960/12384/13750/13751/13836/9627 244569:8793/12384/13751/13836/12497 244576:8790/8960/12214/12384/13750/13751/13836/9627 244576:8791/10835/12384/13751/13836/12497 244576:8795/10835/13454/13751/13836/12497 244576:8960/12214/12384/13750/13751/13836/9627 244577:8790/8960/12214/12384/13751/13836/9627 244584:8790/8960/12214/12384/13750/13751/13836/9627 244584:8790/8960/12384/13750/13751/13836/9627 245769:8791/8960/12214/13751/13771/13836/9627 245769:8795/8960/12214/13751/13771/13836/9627 245769:8960/13751/13771/13836/9627 251513:13751/13836/12497 251513:8960/12214/13751/13836/9627".Split(' ')) result[code]=331;
            foreach(string code in "158366:12854/13662/13750 159304:12854/13440 159459:12854/12854/13440 239048:12854/13662 250215:12854/13662 251124:12854/13662 251136:12854/13662/13668 251148:10835/12854/13440 251154:4786/12854/13750 251155:10835/12854 251222:12854/13662/13750 252258:12854/12854/13440 252258:12854/13335 252258:4786/12854/13750 268249:12854/13335 268249:12854/13662/13668 268252:12854/13662/13668 268252:12854/13750 268252:4786/4800/12854/13750 268254:12854/13662/13750 268260:12854/13335 268262:12854/13662 270164:12854/13662 271440:12854/13662 271454:12854/13335 271456:12854/13335/13750 271457:12854/13335 271463:12854/13694/13697 271465:12854/13692/13698/13750 271472:40/12854/13335/13694/13697 271472:4786/12854/13691/13697 271474:40/12854/13335/13692/13696/13698 271474:4786/12854/13692/13698/13750 271475:40/12854/13335/13691/13697 271475:4786/12854/13691/13697 271483:12854/13692/13698/13750 271484:12854/13691/13697 271484:12854/13691/13697/14049 271508:12854/13694/13697 271511:12854/13691/13697 271513:12854/13690/13698 271517:12854/13335 271520:12854/13335 271522:12854/13335 271535:12854/13694/13697 271545:12854/13693/13698 271549:12854/13690/13698 271562:4786/4800/12854/13694/13697 271563:4786/4800/12854/13693/13698/14049 271567:4786/4800/12854/13690/13698 273649:12854/13662 273792:12854/12854/13440 273792:12854/13662/13668 273796:12854/13662 281029:12854/13662/13668 281029:4786/4800/12854/13750".Split(' ')) result[code]=334;
            foreach(string code in "237850:8790/8960/13751/13771/13836/9627/13852".Split(' ')) result[code]=337;
            foreach(string code in "268202:13847/13848 268209:13335/13848 268209:13662/13848 268209:13848 268213:13335/13848 268213:40/13335/13848 268215:13846/13848 268222:13335/13848 268253:13335/13848 268253:13662/13848 268253:13848 268255:13662/13848 268256:10835/13848 268256:13662/13750/13848 268259:13335/13750/13848 268259:13662/13750/13848 268265:10835/13708/13848 268265:13335/13668/13848/13987 268265:13335/13708/13848 268265:13335/13848/13987 268265:13662/13668/13708/13848 268265:13662/13668/13848/13987 268265:40/13335/13668/13848/13987 270168:13335/13848 270168:13662/13848 270173:13335/13848 270173:13662/13848 270173:40/13335/13848 270175:13335/13848 270175:13662/13848 270175:40/13335/13848 271092:13662/13848 271092:40/13335/13848 271093:13662/13848 271455:13693/13698/13846/13848 271459:13335/13848 271464:13693/13698/13708/13848 271468:13690/13698/13848 271477:13690/13698/13848 271481:13694/13697/13848 271481:13848 271482:13662/13848 271482:13693/13698/13848 271486:13662/13846/13848 271486:13690/13698/13846/13848 271509:13693/13698/13848 271510:13692/13698/13750/13847/13848 271518:13848 271519:10835/13847/13848 271519:13692/13698/13750/13847/13848 271536:13693/13698/13848 271537:13692/13698/13750/13847/13848 271545:13693/13698/13848 271547:13691/13697/13848 271564:13692/13698/13750/13846/13848 271565:13691/13697/13848 271874:13662/13750/13846/13848 271874:40/13335/13663/13695/13696/13846/13848 271878:13335/13708/13848".Split(' ')) result[code]=344;
            return result;
        }
        // 32e64b42: join MID3 in item_set_bonus_ptr.inc to item_data_ptr.inc by item
        // and set ID. Inventory types 1 / 3 / 5 or 20 / 10 / 7, in this order.
        static readonly string[] TrialSlots={"head","shoulders","chest","hands","legs"};
        static readonly Dictionary<string,string[]> TrialClasses=new Dictionary<string,string[]>{
            {"warrior","战士 281757 281755 281760 281758 281756".Split(' ')},
            {"paladin","圣骑士 281766 281764 281769 281767 281765".Split(' ')},
            {"hunter","猎人 281793 281791 281796 281794 281792".Split(' ')},
            {"rogue","潜行者 281811 281809 281814 281812 281810".Split(' ')},
            {"priest","牧师 281856 281854 281859 281857 281855".Split(' ')},
            {"deathknight","死亡骑士 281775 281773 281778 281776 281774".Split(' ')},
            {"shaman","萨满祭司 281784 281782 281787 281785 281783".Split(' ')},
            {"mage","法师 281865 281863 281868 281866 281864".Split(' ')},
            {"warlock","术士 281847 281845 281850 281848 281846".Split(' ')},
            {"monk","武僧 281820 281818 281823 281821 281819".Split(' ')},
            {"druid","德鲁伊 281829 281827 281832 281830 281828".Split(' ')},
            {"demonhunter","恶魔猎手 281838 281836 281841 281839 281837".Split(' ')},
            {"evoker","唤魔师 281802 281800 281805 281803 281801".Split(' ')}
        };
        static readonly HashSet<string> TrialIds=new HashSet<string>(TrialClasses.Values.SelectMany(a=>a.Skip(1)));
        static string TrialClass(string data){
            var m=Regex.Match(data,@"(?im)^[ \t]*("+String.Join("|",TrialClasses.Keys)+@")[ \t]*=");
            return m.Success?TrialClasses[m.Groups[1].Value.ToLowerInvariant()][0]:"";
        }
        static List<SearchEquipment> TrialRows(){
            var rows=new List<SearchEquipment>();
            foreach(var cls in TrialClasses.Values)for(int i=0;i<TrialSlots.Length;i++){
                string key=TrialSlots[i],id=cls[i+1],name=ChineseReport.Lookup("item_"+id);
                var row=new SearchEquipment{Season=3,Key=key,Id=id,Value=",id="+id,
                    Name=name!=""?name:"第三赛季 · "+cls[0]+"套装"+Planner.Slots[key]};
                row.Classes.Add(cls[0]);row.Specs.Add("测试服 12.2.0.71509 · "+cls[0]+" · 假设试穿");
                rows.Add(row);
            }
            return rows;
        }
        // Membership only, from engine/dbc/generated/item_set_bonus_ptr.inc.
        static Dictionary<string,int> ExampleItemSets(){
            var result=new Dictionary<string,int>();
            foreach(string id in "249995 249996 249997 250000 250022 250023 250024 250025 250027".Split(' ')) result[id]=1;
            foreach(string id in "271454 271455 271456 271457 271459 271463 271464 271465 271466 271468 271472 271473 271474 271475 271477 271481 271482 271483 271484 271486 271490 271491 271493 271495 271508 271509 271510 271511 271513 271517 271518 271519 271520 271522 271526 271527 271528 271529 271531 271535 271536 271537 271538 271540 271544 271545 271547 271549 271554 271555 271556 271558 271562 271563 271564 271565 271567".Split(' ')) result[id]=2;
            foreach(string id in TrialIds)result[id]=3;
            return result;
        }
        sealed class SearchEquipment {
            internal string Key, Value, Name, Id;
            internal int Level, Season;
            internal readonly List<string> Classes=new List<string>();
            internal readonly List<string> Specs=new List<string>();
            internal string Caption { get {return Name+(Level>0?" ("+Level+")":"");} }
        }
        Dictionary<string,int> WornLevels(List<SearchEquipment> examples){
            var levels=new Dictionary<string,int>();
            var names=Planner.EquippedNames(profile.Text);
            foreach(var p in Planner.Equipped(profile.Text)){
                if(!TrialSlots.Contains(p.Key))continue;
                int n;
                string name;
                if(names.TryGetValue(p.Key,out name)&&Int32.TryParse(Regex.Match(name,@"(\d+) 级$").Groups[1].Value,out n)&&n>0)
                    levels[p.Key]=n;
                else {
                    // Only use recorded sample levels for an exact match of the entire item.
                    var exact=examples.FirstOrDefault(e=>e.Key==p.Key&&e.Value==p.Value&&e.Level>0);
                    if(exact!=null)levels[p.Key]=exact.Level;
                }
            }
            return levels;
        }

        static string EquipmentField(string value,string key){
            return Regex.Match(value,@"(?:^|,)"+key+"=([^,]+)").Groups[1].Value;
        }
        static SearchEquipment EquipmentRow(string key,string value,string note,Dictionary<string,int> levels,Dictionary<string,int> sets){
            string id=Planner.ItemId(value);
            string name=ChineseReport.Lookup("item_"+id);
            if(name=="")name=ChineseReport.Lookup(value.Split(',')[0]);
            int level,season;
            Int32.TryParse(EquipmentField(value,"ilevel"),out level);
            if(levels!=null&&level==0)levels.TryGetValue(id+":"+EquipmentField(value,"bonus_id"),out level);
            if(!String.IsNullOrEmpty(note)){
                string label=Regex.Replace(note,@"^.*? · ","");
                var m=Regex.Match(label,@"\s+(\d{1,4}) 级$");
                if(m.Success){
                    if(level==0)Int32.TryParse(m.Groups[1].Value,out level);
                    label=label.Substring(0,m.Index);
                }
                if(label.Length>0)name=label;
            }
            sets.TryGetValue(id,out season);
            return new SearchEquipment{Key=key,Value=value,Name=name!=""?name:"物品 "+id,Id=id,Level=level,Season=season};
        }

        List<SearchEquipment> ReadEquipmentExamples(Dictionary<string,int> sets){
            var levels=ExampleItemLevels();
            var items=new Dictionary<string,SearchEquipment>();
            foreach(string line in File.ReadAllLines(Here("examples","catalog.tsv"),utf8)){
                var cells=line.Split('\t');
                if(cells.Length!=5)continue;
                string ptrExample=cells[0]+"_"+cells[1]+"_PTR.simc";
                string file=File.Exists(Here("examples",ptrExample))?ptrExample:cells[4];
                {
                    if(!Regex.IsMatch(file,@"^\w+\.simc$"))continue;
                    string path=Here("examples",file);
                    if(!File.Exists(path))continue;
                    foreach(var pair in Planner.Equipped(File.ReadAllText(path,utf8))){
                        if(Planner.GearOnly(pair.Key)||Planner.ItemId(pair.Value)=="")continue;
                        string code=pair.Key+"="+pair.Value;
                        SearchEquipment row;
                        if(!items.TryGetValue(code,out row))items[code]=row=EquipmentRow(pair.Key,pair.Value,"",levels,sets);
                        if(!row.Classes.Contains(cells[2]))row.Classes.Add(cells[2]);
                        string spec=cells[3]+cells[2];
                        if(!row.Specs.Contains(spec))row.Specs.Add(spec);
                    }
                }
            }
            return items.Values.OrderBy(r=>Planner.Slots.Keys.ToList().IndexOf(r.Key))
                .ThenBy(r=>r.Name).ThenByDescending(r=>r.Level).ToList();
        }
        void InitItemSearch(){
            InitJournal();
            var panel=Get<StackPanel>("ItemSearch");
            var sets=ExampleItemSets();
            var trials=TrialRows();
            var byId=trials.ToDictionary(r=>r.Id);
            var examples=new List<SearchEquipment>();
            try{examples=ReadEquipmentExamples(sets);}
            catch(IOException e){Say("本地装备示例读取失败。"+e.Message);}
            var custom=new List<SearchEquipment>();
            var chosen=new HashSet<SearchEquipment>();
            var visible=new List<SearchEquipment>();
            var note=(Style)Window.FindResource("Note");
            var hint=new TextBlock{Style=note,Margin=new Thickness(0,0,0,8),
                Text="本地职业示例含 "+examples.Select(x=>x.Id).Distinct().Count()+" 件装备。装等来自示例或随包内核的测试服报告。"};
            panel.Children.Add(hint);
            var source=new ComboBox{ItemsSource=new[]{"全部职业","粘贴的清单"}.Concat(TrialClasses.Values.Select(a=>a[0]).OrderBy(x=>x)).ToList(),SelectedIndex=0};
            var slot=new ComboBox{ItemsSource=new[]{"全部部位"}.Concat(Planner.Slots.Where(k=>!Planner.GearOnly(k.Key)).Select(k=>k.Value)).ToList(),SelectedIndex=0};
            var tierFilter=new ComboBox{ItemsSource=new[]{"常规装备","第一季套装","第二季套装","第三季套装"},SelectedIndex=0,
                ToolTip="第三赛季套装有独立的试穿装等，请选择第三季套装查看。"};
            var level=new ComboBox();
            var trialLevel=new TextBox{Height=37,MaxLength=4,Visibility=Visibility.Collapsed,Margin=new Thickness(0,0,7,0),
                VerticalContentAlignment=VerticalAlignment.Center,ToolTip="手填试穿装等，留空按清单或身上同部位已知装等"};
            var trialPrompt=new TextBlock{Text="试穿装等",Style=note,Margin=new Thickness(10,0,0,0),
                Visibility=Visibility.Collapsed,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center};
            string hintText=hint.Text;
            var worn=WornLevels(examples);
            string actor=TrialClass(profile.Text);
            Func<SearchEquipment,int> resolveLevel=delegate(SearchEquipment item){
                if(item.Season!=3)return item.Level;
                int n;
                if(trialLevel.Text.Trim()!="")return Int32.TryParse(trialLevel.Text.Trim(),out n)&&n>=1&&n<=1300?n:0;
                if(item.Level>0)return item.Level;
                return worn.TryGetValue(item.Key,out n)?n:0;
            };
            Func<SearchEquipment,bool> available=r=>r.Season!=3||
                (byId[r.Id].Key==r.Key&&byId[r.Id].Classes.Contains(actor));
            Action setLevels=delegate{
                var pool=source.SelectedIndex==1?custom:examples;
                level.ItemsSource=new[]{"全部装等"}.Concat(pool.Select(x=>x.Level).Distinct().OrderByDescending(x=>x)
                    .Select(n=>n==0?"未知":n+" 级")).ToList();
                level.SelectedIndex=0;
            };
            setLevels();
            var filters=new Grid{Margin=new Thickness(0,0,0,8)};
            int col=0;
            foreach(var box in new[]{source,slot,level,tierFilter}){
                filters.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(col==0?1.26:1,GridUnitType.Star)});
                if(col<3)box.Margin=new Thickness(0,0,7,0);
                Grid.SetColumn(box,col++);
                filters.Children.Add(box);
            }
            Grid.SetColumn(trialLevel,2);Grid.SetColumn(trialPrompt,2);
            filters.Children.Add(trialLevel);filters.Children.Add(trialPrompt);
            panel.Children.Add(filters);
            var editor=new TextBox{Height=37,MaxLength=100,VerticalContentAlignment=VerticalAlignment.Center};
            var prompt=new TextBlock{Style=note,Text="输入装备中文名或物品编号",Margin=new Thickness(12,0,0,0),
                IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center};
            var search=new Grid{Margin=new Thickness(0,0,0,8)};
            search.Children.Add(editor);search.Children.Add(prompt);panel.Children.Add(search);
            var list=new StackPanel();
            var scroller=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=205,Background=Ink("#111925"),Padding=new Thickness(8,3,7,3)};
            panel.Children.Add(scroller);
            var status=new TextBlock{Style=note,Margin=new Thickness(0,6,0,6)};
            panel.Children.Add(status);
            var controls=new WrapPanel();
            Func<string,Button> button=delegate(string text){
                var b=new Button{Content=text,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,6,6)};
                controls.Children.Add(b);return b;
            };
            var previousPage=button("上一页");var nextPage=button("下一页");
            var pickPage=button("选本页");var clear=button("清空选择");var add=button("加入候选");
            add.Style=(Style)Window.FindResource("Go");
            panel.Children.Add(controls);
            const int pageSize=20;
            int page=0,hits=0;
            Action numbers=delegate{
                int pages=Math.Max(1,(hits+pageSize-1)/pageSize);
                status.Text="匹配 "+hits+" 项    ·    "+(page+1)+" / "+pages+" 页    ·    已选 "+chosen.Count+" 项（含其他页）";
                previousPage.IsEnabled=page>0;nextPage.IsEnabled=page+1<pages;
                pickPage.IsEnabled=visible.Any(available);
                clear.IsEnabled=chosen.Count>0;
                add.IsEnabled=chosen.Count>0&&chosen.All(r=>available(r)&&(r.Season!=3||(resolveLevel(r)>0&&resolveLevel(r)<=1300)));
                if(chosen.Count>0&&!add.IsEnabled)status.Text+="    请填写有效装等（1 至 1300）";
            };
            var footer=new TextBlock{Style=note,Margin=new Thickness(0,0,0,9)};
            Action render=delegate{
                string term=editor.Text.Trim();
                prompt.Visibility=term==""?Visibility.Visible:Visibility.Collapsed;
                bool trial=tierFilter.SelectedIndex==3;
                bool pasted=source.SelectedIndex==1;
                var pool=pasted?custom:trial?trials:examples;
                level.Visibility=trial?Visibility.Collapsed:Visibility.Visible;
                trialLevel.Visibility=trial?Visibility.Visible:Visibility.Collapsed;
                trialPrompt.Visibility=trial&&trialLevel.Text==""?Visibility.Visible:Visibility.Collapsed;
                hint.Text=!trial?hintText:
                    "第三赛季 · "+(actor==""?"请先导入角色":actor+"可试穿本职业套装")+"。按编号和装等试穿，装等留空时取清单或身上同部位已知值。";
                footer.Text=trial?(pasted?"清单保留自填的宝石、附魔和其他属性。":"内置试穿件不带附魔和宝石。")+"试穿不代表游戏内可以转化。":
                    "沿用原装备行的部位、宝石与附魔。悬停查看来源和完整装备行。";
                var items=pool.Where(r=>
                    (r.Season!=3||trial)&&
                    (source.SelectedIndex<2||r.Classes.Contains((string)source.SelectedItem))&&
                    (slot.SelectedIndex<=0||Planner.Slots[r.Key]==(string)slot.SelectedItem)&&
                    (tierFilter.SelectedIndex<=0||r.Season==tierFilter.SelectedIndex)&&
                    (trial||level.SelectedIndex<=0||(r.Level==0?"未知":r.Level+" 级")==level.SelectedItem as string)&&
                    (term==""||r.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0||r.Id.Contains(term))).ToList();
                hits=items.Count;
                visible=items.Skip(page*pageSize).Take(pageSize).ToList();
                list.Children.Clear();scroller.ScrollToHome();
                if(hits==0)list.Children.Add(new TextBlock{Style=note,Text="没有匹配项。可调整筛选、粘贴清单或在下方按编号添加。",Margin=new Thickness(5,9,5,9)});
                foreach(var row in visible){
                    string info=String.Join("、",row.Specs);
                    int shown=resolveLevel(row);
                    string detail=Planner.Slots[row.Key]+"    "+(shown==0?"待填装等":shown+" 级")+"    "+row.Id+
                        (row.Season>0&&!trial?"    第"+(row.Season==1?"一":"二")+"季套装":"");
                    if(!available(row))detail+="    职业或部位不符";
                    var line=new DockPanel{LastChildFill=true};
                    var meta=new TextBlock{Text=detail,Foreground=Ink("#9CB1C9"),FontSize=12,VerticalAlignment=VerticalAlignment.Center};
                    DockPanel.SetDock(meta,Dock.Right);line.Children.Add(meta);
                    var same=items.Where(r=>r.Id==row.Id&&r.Level==row.Level&&r.Key==row.Key).ToList();
                    string variant=same.Count>1?"  ·  "+(same.IndexOf(row)+1)+"  "+row.Specs.FirstOrDefault():"";
                    line.Children.Add(new TextBlock{Text=row.Name+variant,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(7,0,10,0)});
                    var check=new CheckBox{Content=line,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(2,6,2,6),
                        ToolTip=info+"\n"+row.Key+"="+row.Value,Tag=row,IsChecked=chosen.Contains(row),IsEnabled=available(row)};
                    check.Click+=delegate{if(check.IsChecked==true)chosen.Add(row);else chosen.Remove(row);numbers();};
                    list.Children.Add(check);
                }
                numbers();
            };
            SelectionChangedEventHandler change=delegate{page=0;render();};
            source.SelectionChanged+=delegate{
                page=0;
                if(tierFilter.SelectedIndex==3)chosen.Clear();
                setLevels();render();
            };
            slot.SelectionChanged+=change;level.SelectionChanged+=change;
            tierFilter.SelectionChanged+=delegate{
                page=0;
                if(tierFilter.SelectedIndex==3){
                    chosen.Clear();
                    actor=TrialClass(profile.Text);worn=WornLevels(examples);
                    if(source.SelectedIndex==0&&actor!="")source.SelectedItem=actor;
                    slot.SelectedIndex=0;
                }else chosen.RemoveWhere(r=>r.Season==3);
                trialLevel.Clear();render();
            };
            trialLevel.TextChanged+=delegate{render();};
            profile.TextChanged+=delegate{
                chosen.Clear();
                if(tierFilter.SelectedIndex!=3){if(add.IsEnabled)render();return;}
                actor=TrialClass(profile.Text);trialLevel.Clear();
                worn=WornLevels(examples);
                if(tierFilter.SelectedIndex==3&&source.SelectedIndex!=1){
                    if(actor=="")source.SelectedIndex=0;else source.SelectedItem=actor;
                }
                page=0;render();
            };
            editor.TextChanged+=delegate{page=0;render();};
            previousPage.Click+=delegate{page--;render();};
            nextPage.Click+=delegate{page++;render();};
            pickPage.Click+=delegate{chosen.UnionWith(visible.Where(available));render();};
            clear.Click+=delegate{chosen.Clear();render();};
            add.Click+=delegate{
                int count=0;
                try{
                    bool trial=chosen.Any(x=>x.Season==3);
                    foreach(var item in chosen.ToArray()){
                        if(item.Season==3){
                            int n=resolveLevel(item);
                            if(!available(item)||n<1||n>1300)throw new ArgumentException("请核对游戏版本、职业、部位和装等。");
                            string data=Regex.Replace(item.Value,@",(?:ilevel|ilvl)=[^,]*","")+",ilevel="+n;
                            AddOption(item.Key,data,item.Name+" ("+n+")");
                        }else AddOption(item.Key,item.Value,item.Caption);
                        chosen.Remove(item);count++;
                    }
                    render();
                    Say("已处理 "+count+" 项。"+(trial?"已按指定装等加入试穿，请核对套装和装备效果。":"保留完整装备行，请核对已选候选、附魔和宝石。"));
                }catch(Exception e){render();Alert(e.Message);}
            };
            var paste=new StackPanel();
            paste.Children.Add(new TextBlock{Style=note,Text="每行一件，使用完整 SimC 装备行。例如 trinket1=,id=270175,ilevel=344。可在上一行用 # 备注中文名。"});
            var input=new TextBox{Height=84,MaxLength=262144,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,6,0,6)};
            paste.Children.Add(input);
            var read=new Button{Content="读取并筛选清单",HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(10,6,10,6)};
            paste.Children.Add(read);
            read.Click+=delegate{
                try{
                    var imported=Planner.Parse("",input.Text,false);
                    if(imported.Count==0||imported.Any(c=>Planner.ItemId(c.Value)==""))
                        throw new ArgumentException("请为每件装备提供部位与物品编号。");
                    var parsed=imported.Select(c=>EquipmentRow(c.Key,c.Value,c.Title,null,sets)).ToList();
                    foreach(var row in parsed){
                        row.Specs.Add("本次粘贴的清单");
                        if(row.Season==3&&row.Name.StartsWith("物品 "))row.Name=byId[row.Id].Name;
                    }
                    chosen.ExceptWith(custom);custom=parsed;
                    page=0;source.SelectedIndex=1;slot.SelectedIndex=tierFilter.SelectedIndex=0;
                    bool anyThird=parsed.Any(x=>x.Season==3);
                    if(parsed.All(x=>x.Season==3))tierFilter.SelectedIndex=3;
                    editor.Clear();setLevels();render();
                    Say("已读取 "+parsed.Count+" 项。"+(anyThird?"第三季装备请在“第三季套装”中查看。":"勾选后点“加入候选”。"));
                }catch(Exception e){Alert(e.Message);}
            };
            panel.Children.Add(new Expander{Header="粘贴本地掉落清单",Content=paste,Margin=new Thickness(0,4,0,13)});
            panel.Children.Add(footer);
            render();
        }
    }
}
