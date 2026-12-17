using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace SimCBot
{
    internal sealed partial class Desktop
    {
        // Each entry has a display name, the value accepted by SimC, and optional import aliases.
        sealed class BonusChoice
        {
            public readonly string Name, Value;
            readonly string[] aliases;
            public BonusChoice(string name, string value, params string[] other)
            {
                Name = name; Value = value; aliases = other;
            }
            public override string ToString() { return Name; }
            public bool Matches(string value)
            {
                return String.Equals(Value, value, StringComparison.OrdinalIgnoreCase) ||
                    aliases.Contains(value, StringComparer.OrdinalIgnoreCase);
            }
        }

        sealed class BonusLine
        {
            public string Key;
            public ComboBox Pick;
            public Button Add;
            public BonusChoice Current;
        }

        readonly List<BonusLine> suppliesRows = new List<BonusLine>();
        readonly List<ComboBox> folioRows = new List<ComboBox>();
        TextBlock suppliesHint, folioHint;
        TextBox folioCode;
        Button folioAdd, folioCopy, folioReset;
        string originalFolio = "";
        bool changingFolio, bonusReady;

        static TextBlock BonusText(string text)
        {
            return new TextBlock { Text=text, Foreground=Ink("#ADC0D5"), FontSize=13,
                VerticalAlignment=VerticalAlignment.Center, TextWrapping=TextWrapping.Wrap };
        }
        static Button BonusButton(string text)
        {
            return new Button { Content=text, Padding=new Thickness(10,6,10,6), MinHeight=34 };
        }
        static ComboBox BonusPicker(StackPanel panel, string label, Button button, BonusChoice[] choices)
        {
            var row = new DockPanel { Margin=new Thickness(0,4,0,4) };
            var caption = BonusText(label);
            caption.Width = 78;
            DockPanel.SetDock(caption,Dock.Left);
            row.Children.Add(caption);
            if (button != null)
            {
                button.Margin = new Thickness(8,0,0,0);
                DockPanel.SetDock(button,Dock.Right);
                row.Children.Add(button);
            }
            var box = new ComboBox { ItemsSource=choices, SelectedIndex=0, Height=36 };
            row.Children.Add(box);
            panel.Children.Add(row);
            return box;
        }
        void Supply(string key, string label, params BonusChoice[] items)
        {
            var button = BonusButton("添加");
            var choices = items.Concat(new[] { new BonusChoice("不使用"+label,"disabled") }).ToArray();
            var line = new BonusLine { Key=key, Add=button,
                Pick=BonusPicker(Get<StackPanel>("Supplies"),label,button,choices) };
            suppliesRows.Add(line);
            line.Pick.SelectionChanged += delegate { RefreshSupply(line); };
            button.Click += delegate {
                var pick = line.Pick.SelectedItem as BonusChoice;
                if (!bonusReady || pick==null || pick==line.Current) return;
                try { AddOption(key,pick.Value,pick.Name); }
                catch (Exception e) { suppliesHint.Text = e.Message; }
            };
        }
        void RefreshSupply(BonusLine line)
        {
            line.Add.IsEnabled = bonusReady && line.Pick.SelectedItem!=null && line.Pick.SelectedItem!=line.Current;
            line.Add.ToolTip = line.Pick.SelectedItem==line.Current ? "当前角色已使用此项" : "加入配装候选";
        }
        void FolioNode(string label, params BonusChoice[] items)
        {
            var choices = new[] {new BonusChoice("未选择","")}.Concat(items).ToArray();
            var box = BonusPicker(Get<StackPanel>("Folio"),label,null,choices);
            folioRows.Add(box);
            box.SelectionChanged += delegate {
                if (changingFolio || folioCode==null) return;
                WriteFolioCode();
            };
        }

        void InitBonuses()
        {
            if (folioCode!=null) return;
            var supplies = Get<StackPanel>("Supplies");
            suppliesHint = BonusText("");
            suppliesHint.Margin = new Thickness(0,2,0,8);
            supplies.Children.Add(suppliesHint);
            Supply("food","食物",
                new BonusChoice("哈籁恩达尔庆典大餐","harandar_celebration"),
                new BonusChoice("银月城浮华大餐","silvermoon_parade"),
                new BonusChoice("皇家烤肉","royal_roast"),
                new BonusChoice("盛放筵席","blooming_feast"));
            Supply("flask","合剂",
                new BonusChoice("血骑士合剂","flask_of_the_blood_knights_2","blood_knights_2"),
                new BonusChoice("魔导师合剂","flask_of_the_magisters_2","magisters_2"),
                new BonusChoice("破碎残阳合剂","flask_of_the_shattered_sun_2","shattered_sun_2"),
                new BonusChoice("萨拉斯抗性合剂","flask_of_thalassian_resistance_2","thalassian_resistance_2"));
            Supply("potion","战斗药水",
                new BonusChoice("鲁莽药水","potion_of_recklessness_2"),
                new BonusChoice("圣光潜力","lights_potential_2"),
                new BonusChoice("液态光泽","liquid_luster_2"),
                new BonusChoice("狂放恣意饮剂","draught_of_rampant_abandon_2"));
            Supply("augmentation","强化符文",
                new BonusChoice("虚触强化符文","void_touched_augment_rune","void_touched"));
            Supply("temporary_enchant","武器油",
                new BonusChoice("萨拉斯凤凰之油（主手）","main_hand:thalassian_phoenix_oil_2"),
                new BonusChoice("萨拉斯凤凰之油（双持）","main_hand:thalassian_phoenix_oil_2/off_hand:thalassian_phoenix_oil_2"));
            supplies.Children.Add(BonusText("合剂、药水和武器油均为二星。双持选项仅适用于两把可涂油的武器。"));

            var folio = Get<StackPanel>("Folio");
            folioHint = BonusText("");
            folioHint.Margin = new Thickness(0,2,0,8);
            folio.Children.Add(folioHint);
            // SimulationCraft 32e64b42, trait_data[_ptr].inc, tree 6. Row four has two independent nodes.
            FolioNode("一 · 核心",
                new BonusChoice("虚空之触宝珠符文","136825","rune_of_voidtouched_orbs","rune_of_void_touched_orbs"),
                new BonusChoice("释放火焰符文","136822","rune_of_unleashed_fire"));
            FolioNode("二 · 防御",
                new BonusChoice("自愈符文","136819","rune_of_selfmending","rune_of_self_mending"),
                new BonusChoice("虚空侵染外壳符文","136816","rune_of_voidtainted_shell","rune_of_void_tainted_shell"),
                new BonusChoice("山猫敏捷符文","136823","rune_of_lynxlike_reflexes"));
            FolioNode("三 · 持续",new BonusChoice("萦绕符文","136817","rune_of_lingering"));
            FolioNode("四 · 属性",
                new BonusChoice("爆击力量符文","136815","rune_of_critical_power"),
                new BonusChoice("燃烧急速符文","136821","rune_of_burning_haste"),
                new BonusChoice("精通狡诈符文","136818","rune_of_masterful_cunning"),
                new BonusChoice("全能勇士符文","136820","rune_of_the_versatile_warrior"));
            FolioNode("四 · 强化",new BonusChoice("强化符文","141294","rune_of_empowerment"));
            FolioNode("五 · 效果",
                new BonusChoice("过载符文","141201","rune_of_overload"),
                new BonusChoice("残余能量符文","141200","rune_of_residual_energy"),
                new BonusChoice("回响符文","141199","rune_of_echoes"));
            FolioNode("六 · 终结",new BonusChoice("临界爆发符文","141198","rune_of_critical_mass"));
            folio.Children.Add(BonusText("可直接粘贴宝典代码，或逐行修改后添加。请按角色已解锁的节点选择。"));
            folioCode = new TextBox { TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,7,0,8),
                MaxLength=1024, MaxHeight=95, VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
            folio.Children.Add(folioCode);
            folioCode.TextChanged += delegate { if (!changingFolio) ParseFolio(); };
            var commands = new WrapPanel();
            folioAdd = BonusButton("添加宝典方案");
            folioAdd.Foreground = Ink("#76E5C6");
            folioCopy = BonusButton("复制代码");
            folioReset = BonusButton("恢复角色选择");
            foreach (var b in new[] {folioAdd,folioCopy,folioReset})
            {
                b.Margin = new Thickness(0,0,7,5);
                commands.Children.Add(b);
            }
            folio.Children.Add(commands);
            folioReset.Click += delegate { LoadFolio(originalFolio); };
            folioCopy.Click += delegate {
                try { Clipboard.SetText("omnium_talents="+FolioValue()); folioHint.Text="已复制当前宝典代码。"; }
                catch (Exception) { folioHint.Text="暂时无法访问剪贴板，请手动复制下方代码。"; }
            };
            folioAdd.Click += delegate {
                if (!folioAdd.IsEnabled) return;
                try { AddOption("omnium_talents",FolioValue(),String.Join(" · ",SelectedRunes().Select(c=>c.Name))); }
                catch (Exception e) { folioHint.Text=e.Message; }
            };
            ReadBonuses("");
        }

        IEnumerable<BonusChoice> SelectedRunes()
        {
            return folioRows.Select(b=>b.SelectedItem as BonusChoice).Where(c=>c!=null && c.Value!="");
        }
        string FolioValue()
        {
            return String.Join("/",SelectedRunes().Select(c=>c.Value+":1"));
        }
        void LoadFolio(string code)
        {
            changingFolio=true;
            try { folioCode.Text=String.IsNullOrEmpty(code)?"":"omnium_talents="+code; }
            finally { changingFolio=false; }
            ParseFolio();
        }
        void WriteFolioCode()
        {
            LoadFolio(FolioValue());
        }
        void ParseFolio()
        {
            string value=Regex.Replace(folioCode.Text.Trim(),@"(?i)^omnium_talents\s*=\s*","").Trim('"');
            var matches = new Dictionary<ComboBox,BonusChoice>();
            bool valid=true;
            if (value.Length>0) foreach (string part in value.Split('/'))
            {
                string token=Regex.Replace(part.Trim(),":1$","");
                var box=folioRows.FirstOrDefault(b=>b.Items.Cast<BonusChoice>().Any(c=>c.Value!="" && c.Matches(token)));
                if (box==null || matches.ContainsKey(box)) { valid=false; break; }
                matches.Add(box,box.Items.Cast<BonusChoice>().First(c=>c.Matches(token)));
            }
            changingFolio=true;
            try
            {
                foreach (var box in folioRows)
                    box.SelectedItem=valid && matches.ContainsKey(box) ? matches[box] : box.Items[0];
            }
            finally { changingFolio=false; }
            bool core = valid && matches.ContainsKey(folioRows[0]);
            folioAdd.IsEnabled=folioCopy.IsEnabled=bonusReady && core;
            folioHint.Text=!bonusReady?"请先导入角色或载入职业示例。":
                !valid?"代码中有未识别或重复的节点，请核对代码或重新选择。":
                !core?"请先选择第一行的核心符文。":
                "已选 "+matches.Count+" 个节点。添加后，当前角色配置仍会保留用于比较。";
        }
        void ReadBonuses(string profileText)
        {
            if (folioCode==null) return;
            string text=Planner.Normalize((profileText??"").TrimStart('\uFEFF'));
            bonusReady=!String.IsNullOrWhiteSpace(text) && Planner.Player(text)!="";
            var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in text.Split('\n'))
            {
                int pos=line.IndexOf('=');
                if (pos<1) continue;
                string key=line.Substring(0,pos).Trim(), value=line.Substring(pos+1).Trim().Trim('"');
                if (String.Equals(key,"omnium_talents+",StringComparison.OrdinalIgnoreCase))
                {
                    string previous;
                    values.TryGetValue("omnium_talents",out previous);
                    values["omnium_talents"]=(previous??"")+value;
                }
                else values[key]=value;
            }
            var current = new List<string>();
            foreach (var line in suppliesRows)
            {
                string raw;
                if (!values.TryGetValue(line.Key,out raw)) raw="";
                line.Current=line.Pick.Items.Cast<BonusChoice>().FirstOrDefault(c=>c.Matches(raw));
                line.Pick.SelectedItem=line.Current ?? line.Pick.Items[0];
                line.Pick.IsEnabled=bonusReady;
                if (line.Current!=null) current.Add(line.Current.Name);
                RefreshSupply(line);
            }
            suppliesHint.Text=!bonusReady?"请先导入角色或载入职业示例。":
                current.Count==0?"选择消耗品并添加为候选，原配置会保留。":"当前已识别    "+String.Join(" · ",current);
            foreach (var box in folioRows) box.IsEnabled=bonusReady;
            folioCode.IsEnabled=folioReset.IsEnabled=bonusReady;
            if (!values.TryGetValue("omnium_talents",out originalFolio)) originalFolio="";
            LoadFolio(originalFolio);
        }
    }
}
