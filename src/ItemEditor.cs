using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace SimCBot
{
    internal sealed partial class Desktop
    {
        EquipmentEditor equipmentEditor;

        void InitItemEditor()
        {
            if (equipmentEditor == null)
                equipmentEditor = new EquipmentEditor(Get<StackPanel>("Enhance"), AddOption);
        }

        void ReadItems(string profileText, List<Candidate> candidates)
        {
            InitItemEditor();
            equipmentEditor.Refresh(profileText ?? "", candidates ?? new List<Candidate>());
        }

        void EditItem(string key, string value, string name, bool vaultCopy)
        {
            InitItemEditor();
            equipmentEditor.Open(Planner.Canon(key), value, name, vaultCopy);
        }

        sealed class EquipmentEditor
        {
            sealed class Entry
            {
                internal string Key, Value, Name, Origin;
                internal bool VaultCopy;
                public override string ToString() { return Origin + " · " + Name; }
            }

            // Midnight quality 2. Numbers are SimC's enchant IDs, not the scroll item IDs.
            static readonly Dictionary<string,string[]> Enchants = new Dictionary<string,string[]> {
                {"head",new[]{"8017 强化闪避符文","7961 强化吸血妖术","7991 强化加速祝福","8015 闪避符文","7959 吸血妖术","7989 加速祝福"}},
                {"shoulders",new[]{"8001 阿梅达希尔之赐","8031 银月城治愈","7973 埃基尔松的迅捷","7971 鹰翔长空","7999 自然的优雅","8029 萨拉斯复原"}},
                {"chest",new[]{"7987 世界之魂印记","8013 魔导师印记","7957 纳洛拉克印记","7985 护根者印记"}},
                {"legs",new[]{"8159 森林猎手的护甲片","8163 血骑士的护甲片","8161 萨拉斯斥候护甲片","7937 奥纹魔线","7935 阳炎丝绸魔线","7939 光明亚麻魔线"}},
                {"feet",new[]{"7963 山猫之敏","7993 莎拉达希尔之根","8019 远行者的狩猎"}},
                {"finger",new[]{"7997 自然之怒 · 爆击","8025 银月城之捷 · 急速","7969 祖尔金的精通","8027 银月城之韧 · 全能","7967 鹰眼神视","7995 自然之愤 · 爆击","8021 萨拉斯急速","7965 阿曼尼精通","8023 萨拉斯全能"}},
                {"weapon",new[]{"8689 哈谢仪式","8039 朗多雷之锐","8041 奥术精通","7983 狂战士之怒","8037 辛多雷之焰","7981 加亚莱的精准","7979 哈尔拉兹之力","8009 世界之魂的庇护","8007 世界之魂的摇篮","8011 世界之魂的坚韧","8615 远行者的鹰眼（远程）","8613 私运者的山猫之眼（远程）"}}
            };
            // Gem IDs refer to the socketable items. Put the higher allocation first.
            static readonly string[] Gems = {
                "240904 无瑕致命榴石 · 爆击","240888 无瑕迅捷榄石 · 急速","240896 无瑕精湛紫晶 · 精通","240912 无瑕万能青金石 · 全能",
                "240906 无瑕迅捷榴石 · 爆击＋急速","240908 无瑕精湛榴石 · 爆击＋精通","240910 无瑕万能榴石 · 爆击＋全能",
                "240890 无瑕致命榄石 · 急速＋爆击","240892 无瑕精湛榄石 · 急速＋精通","240894 无瑕万能榄石 · 急速＋全能",
                "240898 无瑕致命紫晶 · 精通＋爆击","240900 无瑕迅捷紫晶 · 精通＋急速","240902 无瑕万能紫晶 · 精通＋全能",
                "240914 无瑕致命青金石 · 全能＋爆击","240916 无瑕迅捷青金石 · 全能＋急速","240918 无瑕精湛青金石 · 全能＋精通",
                "240967 强能之永歌钻石 · 主属性＋爆击效果","240983 费解之永歌钻石 · 主属性","240969 御土之永歌钻石 · 主属性＋法力","240971 坚韧之永歌钻石 · 主属性＋护甲"
            };
            static readonly string[] Crafted = {
                "32/36 爆击＋急速","32/49 爆击＋精通","32/40 爆击＋全能",
                "36/32 急速＋爆击","36/49 急速＋精通","36/40 急速＋全能",
                "49/32 精通＋爆击","49/36 精通＋急速","49/40 精通＋全能",
                "40/32 全能＋爆击","40/36 全能＋急速","40/49 全能＋精通"
            };
            // These missives replace both stat placeholders before SimC reads crafted_stats.
            static readonly Dictionary<string,string> Missives = new Dictionary<string,string> {
                {"8790","32/36"},{"8791","32/49"},{"8792","36/40"},
                {"8793","49/36"},{"8794","49/40"},{"8795","32/40"}
            };
            readonly Action<string,string,string,bool> add;
            readonly StackPanel root, form = new StackPanel();
            readonly ComboBox part = new ComboBox(), source = new ComboBox(), target = new ComboBox();
            readonly ComboBox enchant = Selector(), crafted = Selector();
            readonly ComboBox[] gems = { Selector(), Selector(), Selector(), Selector() };
            readonly TextBox level = new TextBox { Height=37, MaxLength=4 };
            readonly TextBlock hint, info;
            readonly Button submit, reset;
            readonly Expander extra;
            readonly List<Entry> items = new List<Entry>();
            readonly List<string> parts = new List<string>();
            bool changing;
            Entry item;
            string[] targets = new string[0];

            static ComboBox Selector()
            {
                return new ComboBox { IsEditable=true, IsTextSearchEnabled=false, StaysOpenOnEdit=true };
            }
            TextBlock Note(string caption)
            {
                return new TextBlock { Text=caption, Style=(Style)root.FindResource("Note"), TextWrapping=TextWrapping.Wrap };
            }
            StackPanel Field(string title, Control control)
            {
                var cell=new StackPanel();
                var label=Note(title);
                label.Margin=new Thickness(0,0,0,4);
                cell.Children.Add(label);
                cell.Children.Add(control);
                System.Windows.Automation.AutomationProperties.SetName(control,title);
                return cell;
            }
            static Grid Pair(FrameworkElement left, FrameworkElement right, double ratio)
            {
                var row=new Grid { Margin=new Thickness(0,0,0,10) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(ratio, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(10) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(right,2);
                row.Children.Add(left);
                row.Children.Add(right);
                return row;
            }
            internal EquipmentEditor(StackPanel pane, Action<string,string,string,bool> onAdd)
            {
                root=pane; add=onAdd;
                hint=Note("导入角色或添加一件装备，即可复制并修改。");
                root.Children.Add(hint);
                root.Children.Add(form);
                form.Visibility=Visibility.Collapsed;
                form.Children.Add(Pair(Field("来源部位",part),Field("复制装备",source),0.42));
                form.Children.Add(Pair(Field("替换部位",target),Field("指定装等（留空保留）",level),1));
                form.Children.Add(Pair(Field("附魔或护甲片",enchant),Field("制造属性（仅限可定制装备）",crafted),1));
                form.Children.Add(Pair(Field("宝石一",gems[0]),Field("宝石二",gems[1]),1));
                extra=new Expander { Header="第三、第四个插槽", Margin=new Thickness(0,0,0,6),
                    Content=Pair(Field("宝石三",gems[2]),Field("宝石四",gems[3]),1) };
                form.Children.Add(extra);
                form.Children.Add(Note("可从菜单选择品质 2 的附魔或宝石，也可直接输入编号。请按装备实际插槽数填写。"));
                info=Note("");
                info.Margin=new Thickness(0,9,0,9);
                form.Children.Add(info);
                var actions=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
                reset=new Button { Content="重置修改", Margin=new Thickness(0,0,9,0) };
                submit=new Button { Content="加入比较", Style=(Style)root.FindResource("Go") };
                actions.Children.Add(reset);
                actions.Children.Add(submit);
                form.Children.Add(actions);
                part.SelectionChanged+=delegate { if(!changing) SelectPart(null); };
                source.SelectionChanged+=delegate { if(!changing) Load(source.SelectedItem as Entry); };
                target.SelectionChanged+=delegate { Preview(); };
                level.TextChanged+=delegate { Preview(); };
                foreach(var field in gems.Concat(new[]{enchant,crafted}))
                {
                    field.AddHandler(TextBoxBase.TextChangedEvent,new TextChangedEventHandler(delegate { Preview(); }));
                    field.SelectionChanged+=delegate { Preview(); };
                    field.GotKeyboardFocus+=delegate {
                        var edit=field.Template.FindName("PART_EditableTextBox",field) as TextBox;
                        if(edit!=null)edit.SelectAll();
                    };
                }
                level.ToolTip="输入 1 至 1300 的整数，留空沿用原装等。";
                crafted.ToolTip="选择两项副属性，或输入属性编号，例如 32/49 代表暴击和精通。";
                enchant.ToolTip="输入附魔编号，不是卷轴的物品编号。";
                foreach(var g in gems) g.ToolTip="选择宝石或输入宝石物品编号。";
                reset.Click+=delegate { Load(item); };
                submit.Click+=delegate {
                    try {
                        string title;
                        string value=Build(out title);
                        add(targets[target.SelectedIndex],value,title,item.Origin=="宝库");
                    }
                    catch(Exception ex) { Feedback(ex.Message,true); }
                };
            }

            static string CleanName(string name,string key,string value)
            {
                string text=Regex.Replace(name??"", @"^(?:"+Planner.Slots[key]+@"|戒指|饰品)\s*·\s*","").Trim();
                if(text=="")text=ChineseReport.Lookup(value.Split(',')[0]);
                if(text=="")text="物品 "+Planner.ItemId(value);
                return text;
            }
            static bool IsEquipment(string key)
            {
                return !String.IsNullOrEmpty(key) && Planner.Slots.ContainsKey(key) && !Planner.GearOnly(key);
            }
            internal void Refresh(string profile,List<Candidate> candidates)
            {
                var current=Planner.Equipped(profile);
                var names=Planner.EquippedNames(profile);
                var sourceItems=new List<Entry>();
                foreach(var k in Planner.Slots.Keys.Where(IsEquipment))
                {
                    string value,name;
                    if(!current.TryGetValue(k,out value)||String.IsNullOrWhiteSpace(value)||value=="none")continue;
                    names.TryGetValue(k,out name);
                    sourceItems.Add(new Entry{Key=k,Value=value,Origin="已装备",Name=CleanName(name,k,value)});
                }
                foreach(var c in candidates)
                {
                    if(!IsEquipment(c.Key)||String.IsNullOrWhiteSpace(c.Value)||c.Value=="none")continue;
                    sourceItems.Add(new Entry{Key=c.Key,Value=c.Value,Origin=c.Source??"候选",VaultCopy=c.VaultCopy,Name=CleanName(c.Title,c.Key,c.Value)});
                }
                if(items.Count==sourceItems.Count && items.Zip(sourceItems,(a,b)=>a.Key==b.Key && a.Value==b.Value &&
                    a.Name==b.Name && a.Origin==b.Origin && a.VaultCopy==b.VaultCopy).All(same=>same))return;
                items.Clear();
                items.AddRange(sourceItems);
                Rebind(item);
            }

            void Rebind(Entry previous)
            {
                var keep=previous==null?null:items.FirstOrDefault(e=>e.Key==previous.Key && e.Value==previous.Value && e.VaultCopy==previous.VaultCopy);
                parts.Clear();
                parts.AddRange(Planner.Slots.Keys.Where(k=>items.Any(e=>e.Key==k)));
                changing=true;
                try {
                    part.ItemsSource=parts.Select(k=>Planner.Slots[k]).ToArray();
                    part.SelectedIndex=parts.Count==0?-1:keep==null?0:parts.IndexOf(keep.Key);
                    form.Visibility=parts.Count==0?Visibility.Collapsed:Visibility.Visible;
                    hint.Visibility=parts.Count==0?Visibility.Visible:Visibility.Collapsed;
                } finally {changing=false;}
                SelectPart(keep);
            }
            void SelectPart(Entry keep)
            {
                changing=true;
                try {
                    string k=part.SelectedIndex<0?"":parts[part.SelectedIndex];
                    source.ItemsSource=items.Where(e=>e.Key==k).ToArray();
                    if(keep!=null)source.SelectedItem=keep;
                    else source.SelectedIndex=source.Items.Count==0?-1:0;
                } finally {changing=false;}
                if(keep==null)Load(source.SelectedItem as Entry);
                else {item=keep;Preview();}
            }
            internal void Open(string key,string value,string name,bool vaultCopy)
            {
                if(!IsEquipment(key)||String.IsNullOrWhiteSpace(value))return;
                var entry=items.FirstOrDefault(e=>e.Key==key && e.Value==value && e.VaultCopy==vaultCopy);
                if(entry==null){
                    entry=new Entry { Key=key, Value=value, Name=CleanName(name,key,value),
                        Origin=vaultCopy?"宝库":"候选", VaultCopy=vaultCopy };
                    items.Add(entry);
                }
                Rebind(entry);
                Load(entry);
                root.BringIntoView();
            }

            static string FieldValue(string value,string field)
            {
                return Regex.Match(value,@"(?:^|,)(?:"+field+@")=([^,]*)",RegexOptions.IgnoreCase).Groups[1].Value;
            }
            static string[] Sockets(string value)
            {
                return value.Length==0?new string[0]:value.Split('/',':');
            }
            static string EffectiveStats(string raw)
            {
                foreach(string bonus in FieldValue(raw,"bonus_id").Split('/',':'))
                {
                    string pair;
                    if(Missives.TryGetValue(bonus,out pair))return pair;
                }
                return FieldValue(raw,"crafted_stats");
            }
            static string WithoutMissive(string raw)
            {
                return Regex.Replace(raw,@",bonus_id=([^,]*)", m=>{
                    string ids=Regex.Replace(m.Groups[1].Value,@"(?:^|[/:])([^/:]+)",
                        b=>Missives.ContainsKey(b.Groups[1].Value)?"":b.Value).TrimStart('/',':');
                    return ids==""?"":",bonus_id="+ids;
                },RegexOptions.IgnoreCase);
            }
            static string ReadAt(string[] a,int i)
            {
                return i<a.Length && a[i]!="0"?a[i]:"";
            }
            static void Fill(ComboBox selector,string current,string[] presets)
            {
                string chosen=presets.FirstOrDefault(x=>x.StartsWith(current+" ",StringComparison.Ordinal));
                string label=chosen==null?current:chosen.Substring(chosen.IndexOf(' ')+1)+" · "+current;
                var choices=new List<string>{"保留"+(label==""?"（无）":" · "+label),"移除"};
                choices.AddRange(presets.Select(x=>x.Substring(x.IndexOf(' ')+1)+" · "+x.Split(' ')[0]));
                selector.ItemsSource=choices;
                selector.SelectedIndex=0;
                selector.Text=choices[0];
            }
            void Load(Entry entry)
            {
                item=entry;
                if(item==null)return;
                changing=true;
                try {
                    string k=item.Key,raw=item.Value;
                    targets=k.StartsWith("finger")?new[]{"finger1","finger2"}:
                        k.StartsWith("trinket")?new[]{"trinket1","trinket2"}:
                        k.EndsWith("_hand")?new[]{"main_hand","off_hand"}:new[]{k};
                    target.ItemsSource=targets.Select(x=>Planner.Slots[x]).ToArray();
                    target.SelectedIndex=Array.IndexOf(targets,k);
                    target.IsEnabled=targets.Length>1;
                    level.Clear();
                    string[] options;
                    if(!Enchants.TryGetValue(k.StartsWith("finger")?"finger":k.EndsWith("_hand")?"weapon":k,out options))
                        options=new string[0];
                    Fill(enchant,FieldValue(raw,"enchant_id|enchant"),options);
                    Fill(crafted,EffectiveStats(raw),Crafted);
                    string[] ids=Sockets(FieldValue(raw,"gem_id"));
                    string legacy=FieldValue(raw,"gems");
                    for(int i=0;i<gems.Length;i++)
                        Fill(gems[i],i==0 && ids.Length==0?legacy:ReadAt(ids,i),Gems);
                    extra.IsExpanded=ids.Length>2;
                } finally {changing=false;}
                Preview();
            }

            // Only fields explicitly edited are serialized anew. Preserve opaque bonus IDs,
            // redirections, content tuning, upgrade data and the item's original name.
            static string ReplaceField(string line,string aliases,string field,string value)
            {
                string filtered=Regex.Replace(line,@",(?:"+aliases+@")=[^,]*","",RegexOptions.IgnoreCase);
                return value==""?filtered:filtered+","+field+"="+value;
            }
            static string Selection(ComboBox box,string field,bool stats)
            {
                string s=box.Text.Trim();
                if(s=="" || (box.Items.Count>0 && s==(string)box.Items[0]))return null;
                if(s=="移除")return "";
                if(box.Items.Contains(s))s=s.Substring(s.LastIndexOf(' ')+1);
                if(stats)
                {
                    if(!Regex.IsMatch(s,@"^(32|36|40|49)(/(32|36|40|49))?$") ||
                        (s.Contains("/") && s.Split('/')[0]==s.Split('/')[1]))
                        throw new ArgumentException("制造属性请选择预设，或填写两个不同的属性编号，例如 32/49。");
                }
                else if(!Regex.IsMatch(s,@"^[1-9][0-9]{0,8}$"))
                    throw new ArgumentException(field+"请从菜单中选择，或直接输入正整数编号。");
                return s;
            }
            static string GemList(string[] ids)
            {
                int count=ids.Length;
                while(count>0 && (String.IsNullOrEmpty(ids[count-1])||ids[count-1]=="0"))count--;
                return String.Join("/",ids.Take(count).Select(x=>String.IsNullOrEmpty(x)?"0":x));
            }
            static string SocketExtras(string raw,string field,bool[] changed)
            {
                var old=FieldValue(raw,field);
                if(old=="")return raw;
                var parts=old.Split('/');
                for(int i=0;i<parts.Length && i<changed.Length;i++)if(changed[i])parts[i]="";
                return ReplaceField(raw,field,field,GemList(parts));
            }

            string Build(out string title)
            {
                if(item==null||target.SelectedIndex<0)throw new ArgumentException("请选择来源装备。");
                var notes=new List<string>();
                string raw=item.Value;
                string newLevel=level.Text.Trim();
                int n;
                if(newLevel!="" && (!Int32.TryParse(newLevel,NumberStyles.None,CultureInfo.InvariantCulture,out n)||n<1||n>1300))
                    throw new ArgumentException("装等应为 1 至 1300 的整数，或留空沿用原装等。");
                if(newLevel!="" && newLevel!=FieldValue(raw,"ilevel|ilvl"))
                {
                    raw=ReplaceField(raw,"ilevel|ilvl","ilevel",newLevel);
                }
                string id=Selection(enchant,"附魔",false);
                if(id!=null && (id!=FieldValue(raw,"enchant_id")||FieldValue(raw,"enchant")!=""))
                {
                    raw=ReplaceField(raw,"enchant_id|enchant","enchant_id",id);
                    notes.Add(id==""?"无附魔":"附魔 "+id);
                }
                string stats=Selection(crafted,"制造属性",true);
                if(stats!=null && stats!=EffectiveStats(raw))
                {
                    raw=ReplaceField(WithoutMissive(raw),"crafted_stats","crafted_stats",stats);
                    string preset=Crafted.FirstOrDefault(t=>t.StartsWith(stats+" ",StringComparison.Ordinal));
                    notes.Add(stats==""?"清除制造属性":preset==null?"制造属性 "+stats:preset.Split(' ')[1]);
                }
                string[] initial=Sockets(FieldValue(raw,"gem_id"));
                string[] ids=new string[gems.Length];
                bool[] changed=new bool[gems.Length];
                bool legacy=FieldValue(raw,"gems")!="";
                for(int i=0;i<gems.Length;i++)
                {
                    string before=ReadAt(initial,i);
                    string pick=Selection(gems[i],"宝石"+(i+1),false);
                    ids[i]=pick??before;
                    changed[i]=before!=ids[i] || (legacy && pick!=null);
                }
                if(changed.Any(b=>b))
                {
                    if(legacy && !changed[0])throw new ArgumentException("来源使用合并宝石属性，请从宝石一开始重新指定。");
                    string list=GemList(ids);
                    raw=ReplaceField(raw,"gem_id|gems","gem_id",list);
                    raw=SocketExtras(SocketExtras(raw,"gem_bonus_id",changed),"gem_ilevel",changed);
                    notes.Add(list==""?"无宝石":"宝石 "+list);
                }
                if(raw==item.Value && item.Key==targets[target.SelectedIndex])
                    throw new ArgumentException("修改任一项后加入比较。原装备和其他属性会保留。");
                string name=item.Name;
                // Planner adds the explicit item level when parsing the new candidate.
                if(FieldValue(raw,"ilevel|ilvl")!="")name=Regex.Replace(name,@"\s+\d{1,4}\s*级(?=\s*(?:·|$))","");
                if(item.Key!=targets[target.SelectedIndex])notes.Add("换位");
                title=Regex.Replace(name,@"[\r\n#=]"," ").Trim();
                if(notes.Count!=0)title+=" · "+String.Join("，",notes);
                return raw;
            }
            void Feedback(string message,bool error)
            {
                info.Text=message;
                info.Foreground=Ink(error?"#F2C98C":"#83DCC6");
            }
            void Preview()
            {
                if(changing||item==null)return;
                try {
                    string title;
                    string raw=Build(out title);
                    info.ToolTip=targets[target.SelectedIndex]+"="+raw;
                    string ilvl=FieldValue(raw,"ilevel|ilvl");
                    Feedback(title+(ilvl==""?"":"  "+ilvl+" 级"),false);
                    submit.IsEnabled=true;
                }
                catch(ArgumentException e)
                {
                    info.ToolTip=item.Value;
                    bool idle=e.Message.StartsWith("修改任一项",StringComparison.Ordinal);
                    Feedback(e.Message,!idle);
                    if(idle)info.Foreground=Ink("#A2B0C4");
                    submit.IsEnabled=false;
                }
            }
        }
    }
}
