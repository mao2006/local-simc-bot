using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace SimCBot
{
    internal sealed partial class Desktop
    {
        // The addon indexes upgrade tracks independently of equipment slot numbers.
        static readonly string[] UpgradeParts={
            "头部","颈部","肩部","胸部","腰部","腿部","脚部","腕部","手部",
            "戒指","饰品","披风","双手武器","主手限定","单手武器","第二把单手","副手"
        };
        static readonly string[] UpgradeKeys={
            "head","neck","shoulders","chest","waist","legs","feet","wrists","hands",
            "finger1,finger2","trinket1,trinket2","back"
        };
        static readonly Regex UpgradeField=new Regex(
            @"(?im)^[ \t]*#+[ \t]*(slot_high_watermarks|upgrade_currencies|catalyst_currencies|bonus_roll_currencies)[ \t]*=[ \t]*([^\r\n]*)");
        static string CurrentUpgradeLevel(int slot,Dictionary<string,string> names){
            // Equipment slots do not uniquely identify the five weapon tracks.
            if(slot>=UpgradeKeys.Length)return "—";
            return String.Join(" / ",UpgradeKeys[slot].Split(',').Select(key=>{
                string label;
                if(!names.TryGetValue(key,out label))return "—";
                var match=Regex.Match(label,@"(\d+) 级$");
                return match.Success?match.Groups[1].Value:"—";
            }));
        }
        static TextBlock UpgradeCell(string value,string color,bool title){
            return new TextBlock{Text=value,FontSize=13,Foreground=Ink(color),
                FontWeight=title?FontWeights.SemiBold:FontWeights.Normal,
                TextWrapping=TextWrapping.Wrap,Margin=new Thickness(3,3,3,3)};
        }
        static void UpgradeRow(Grid grid,bool header,params string[] columns){
            int row=grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            for(int i=0;i<columns.Length;i++){
                var cell=UpgradeCell(columns[i],header?"#9FB3CB":i==1?"#7BE6C9":"#DCE7F4",header);
                cell.TextAlignment=i==0?TextAlignment.Left:TextAlignment.Center;
                Grid.SetRow(cell,row);Grid.SetColumn(cell,i);grid.Children.Add(cell);
            }
        }
        static string UpgradeMaterial(bool item,string id){
            string label=ChineseReport.Lookup((item?"item_":"currency_")+id);
            return String.IsNullOrEmpty(label)?(item?"物品 ":"货币 ")+id:label;
        }
        void ReadUpgradeInfo(string text){
            var panel=Get<Expander>("UpgradeInfo");
            var balances=Get<StackPanel>("UpgradeBalances");
            var grid=Get<Grid>("UpgradeLevels");
            balances.Children.Clear();
            grid.Children.Clear();grid.RowDefinitions.Clear();
            Text("UpgradeSummary").Text=Text("UpgradeNote").Text="";
            var levels=new SortedDictionary<int,string[]>();
            var kinds=new[]{"upgrade_currencies","catalyst_currencies","bonus_roll_currencies"};
            var labels=new[]{"升级材料","化生台","额外拾取"};
            var resources=kinds.Select(k=>new Dictionary<string,string>()).ToArray();
            foreach(Match line in UpgradeField.Matches(Planner.Normalize(text))){
                string key=line.Groups[1].Value.ToLowerInvariant();
                int group=Array.IndexOf(kinds,key);
                foreach(string entry in line.Groups[2].Value.Split('/')){
                    var fields=entry.Trim().Split(':').Select(f=>f.Trim()).ToArray();
                    if(key=="slot_high_watermarks"){
                        int slot,player,account;
                        if(fields.Length!=3||!Int32.TryParse(fields[0],out slot)||slot<0||slot>=UpgradeParts.Length||
                            !Int32.TryParse(fields[1],out player)||player<0||!Int32.TryParse(fields[2],out account)||account<0)continue;
                        levels[slot]=new[]{player.ToString(),account.ToString()};
                        continue;
                    }
                    if(group<0||fields.Length!=(group==0?3:2))continue;
                    string type=group==0?fields[0].ToLowerInvariant():"c";
                    int id;long count;
                    if((type!="c"&&type!="i")||!Int32.TryParse(fields[fields.Length-2],out id)||id<=0||
                        !Int64.TryParse(fields.Last(),out count)||count<0)continue;
                    resources[group][type+id]=count.ToString("N0",CultureInfo.InvariantCulture);
                }
            }
            int total=resources.Sum(g=>g.Count);
            if(total==0&&levels.Count==0){
                panel.Visibility=Visibility.Collapsed;panel.IsExpanded=false;
                return;
            }
            panel.Visibility=Visibility.Visible;
            var summary=new List<string>();
            if(total>0)summary.Add(total+" 项材料与货币");
            if(levels.Count>0)summary.Add(levels.Count+" 个部位");
            Text("UpgradeSummary").Text=String.Join("  ·  ",summary);
            for(int i=0;i<kinds.Length;i++){
                if(resources[i].Count==0)continue;
                var title=UpgradeCell(labels[i],"#9FB3CB",true);
                balances.Children.Add(title);
                var line=new WrapPanel{Margin=new Thickness(0,0,0,7)};
                foreach(var resource in resources[i]){
                    bool item=resource.Key[0]=='i';
                    string id=resource.Key.Substring(1);
                    var balance=UpgradeCell(UpgradeMaterial(item,id)+"  × "+resource.Value,"#DCE7F4",false);
                    balance.ToolTip=(item?"物品编号 ":"货币编号 ")+id;
                    balance.Margin=new Thickness(3,1,16,2);
                    line.Children.Add(balance);
                }
                balances.Children.Add(line);
            }
            grid.Visibility=levels.Count>0?Visibility.Visible:Visibility.Collapsed;
            if(levels.Count>0){
                var names=Planner.EquippedNames(text);
                UpgradeRow(grid,true,"部位","当前装等","角色最高","账号最高");
                foreach(var entry in levels){
                    int slot=entry.Key;
                    UpgradeRow(grid,false,UpgradeParts[slot],CurrentUpgradeLevel(slot,names),entry.Value[0],entry.Value[1]);
                }
            }
            Text("UpgradeNote").Text="数据以插件导出时为准，不估算升级或转化费用。"+
                (levels.Count==0?"":"缺少当前装等或无法确认武器类别时显示“—”。");
        }
    }
}
