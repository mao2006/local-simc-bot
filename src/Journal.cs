using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace SimCBot {
    internal sealed partial class Desktop {
        sealed class Drop {
            public string Zone, Boss, Key, Id, Name;
            public string Provenance {get{return Zone+" · "+Boss;}}
        }
        static List<Drop> ReadJournal(){
            var rows=new List<Drop>();
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Loot.zh.tsv"))
            using(var reader=new StreamReader(stream,Encoding.UTF8)){
                string line;
                while((line=reader.ReadLine())!=null){
                    var p=line.Split('\t');
                    if(p.Length!=4||!Planner.Slots.ContainsKey(p[3])||Planner.GearOnly(p[3]))continue;
                    string name=ChineseReport.Lookup("item_"+p[2]);
                    rows.Add(new Drop{Zone=p[0],Boss=p[1],Id=p[2],Key=p[3],Name=name==""?"物品 "+p[2]:name});
                }
            }
            return rows;
        }
        void AddJournalItems(IEnumerable<Drop> requested,int level){
            if(!Comparing||level<1||level>1300)throw new ArgumentException("请填写 1 至 1300 的试穿装等。");
            var extra=Get<TextBox>("Extra");
            var proposed=new StringBuilder(extra.Text.TrimEnd());
            var existing=new HashSet<string>(Choices().Select(b=>((Candidate)b.Tag).Stamp));
            var selected=new HashSet<string>();
            foreach(var row in requested){
                string value=",id="+row.Id+",ilevel="+level;
                string stamp=Planner.JournalNote+Planner.OptionId(row.Key,value,false);
                if(!selected.Add(stamp)||existing.Contains(stamp))continue;
                if(proposed.Length>0)proposed.AppendLine();
                proposed.Append("# ").Append(Planner.JournalNote).Append(' ').AppendLine(row.Name);
                proposed.Append(row.Key).Append('=').Append(value);
            }
            string input=proposed.ToString();
            Planner.Parse(profile.Text,input,tool=="Gear");
            if(input!=extra.Text)extra.Text=input;
            int n=0;
            foreach(var box in Choices()){
                if(!selected.Contains(((Candidate)box.Tag).Stamp))continue;
                box.IsChecked=true;n++;
            }
            Count();
            Say("已选 "+n+" 件手册装备，试穿装等 "+level+"。"+(n<selected.Count?"与当前配置相同的装备已跳过。":"可在“已选”中核对方案。"));
        }
        void InitJournal(){
            foreach(var key in new[]{"Journal","Catalog","Number"}){
                Get<RadioButton>(key+"Mode").Checked+=delegate{
                    Show("Journal",key=="Journal");Show("ItemSearch",key=="Catalog");Show("NumberSearch",key=="Number");
                };
            }
            var rows=ReadJournal();
            var zones=Box("JournalZone");var bosses=Box("JournalBoss");var slots=Box("JournalSlot");
            var query=Get<TextBox>("JournalQuery");var ilvl=Get<TextBox>("JournalLevel");
            var list=Get<StackPanel>("JournalItems");
            var marks=new HashSet<string>();
            var visible=new List<Drop>();
            const int size=20;
            int index=0,hits=0,level=0;
            zones.ItemsSource=new[]{"全部区域"}.Concat(rows.Select(x=>x.Zone).Distinct()).ToArray();
            slots.ItemsSource=new[]{"全部部位"}.Concat(Planner.Slots.Keys.Where(k=>rows.Any(x=>x.Key==k)).Select(Part).Distinct()).ToArray();
            zones.SelectedIndex=slots.SelectedIndex=0;
            Func<Drop,bool> inZone=r=>zones.SelectedIndex<=0||r.Zone==(string)zones.SelectedItem;
            Action refresh=delegate{
                int pages=Math.Max(1,(hits+size-1)/size);
                bool valid=Int32.TryParse(ilvl.Text.Trim(),out level)&&level>=1&&level<=1300;
                Text("JournalCount").Text=hits+" 件装备    ·    "+(index+1)+" / "+pages+" 页    ·    跨页已选 "+marks.Count+" 件"+
                    (marks.Count>0&&!valid?"    请填写试穿装等（1 至 1300）":"");
                Btn("JournalPrev").IsEnabled=index>0;Btn("JournalNext").IsEnabled=index+1<pages;
                Btn("JournalSelect").IsEnabled=visible.Any(x=>!marks.Contains(x.Id));
                Btn("JournalClear").IsEnabled=marks.Count>0;
                Btn("JournalAdd").IsEnabled=marks.Count>0&&valid;
            };
            Action draw=delegate{
                string term=query.Text.Trim();
                Show("JournalPrompt",query.Text=="");
                var items=rows.Where(r=>inZone(r)&&(bosses.SelectedIndex<=0||r.Boss==(string)bosses.SelectedItem)&&
                    (slots.SelectedIndex<=0||Part(r.Key)==(string)slots.SelectedItem)&&
                    (term==""||r.Name.Contains(term)||r.Id.Contains(term)||r.Provenance.Contains(term)))
                    .GroupBy(r=>r.Id).ToList();
                hits=items.Count;visible.Clear();list.Children.Clear();
                Get<ScrollViewer>("JournalScroll").ScrollToHome();
                foreach(var group in items.Skip(index*size).Take(size)){
                    var row=group.First();visible.Add(row);
                    string origins=String.Join("、",group.Select(r=>r.Provenance));
                    var line=new Grid();
                    foreach(double width in new[]{1.2,1.3,0.65})
                        line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width,GridUnitType.Star)});
                    int i=0;
                    foreach(string s in new[]{row.Name,origins,Part(row.Key)+"  "+row.Id}){
                        var label=new TextBlock{Text=s,Foreground=Ink(i==0?"#E2EBF5":"#A2B5CD"),FontSize=i==0?13:12,
                            TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,1,0)};
                        if(i==2)label.TextAlignment=TextAlignment.Right;
                        Grid.SetColumn(label,i++);line.Children.Add(label);
                    }
                    var box=new CheckBox{Tag=row.Id,Content=line,ToolTip=row.Name+" · "+row.Id+"\n"+origins,
                        HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(3,6,2,6),IsChecked=marks.Contains(row.Id)};
                    box.Click+=delegate{if(box.IsChecked==true)marks.Add(row.Id);else marks.Remove(row.Id);refresh();};
                    list.Children.Add(box);
                }
                if(hits==0)list.Children.Add(new TextBlock{Style=(Style)Window.FindResource("Note"),Margin=new Thickness(6,10,6,10),
                    Text="手册没有匹配项。请调整筛选，或按编号添加。"});
                refresh();
            };
            Action filter=delegate{index=0;draw();};
            Action zoneChanged=delegate{
                bosses.ItemsSource=new[]{"全部首领"}.Concat(rows.Where(inZone).Select(x=>x.Boss).Distinct()).ToArray();
                bosses.SelectedIndex=0;filter();
            };
            zoneChanged();
            zones.SelectionChanged+=delegate{zoneChanged();};
            bosses.SelectionChanged+=delegate{filter();};slots.SelectionChanged+=delegate{filter();};
            query.TextChanged+=delegate{filter();};ilvl.TextChanged+=delegate{refresh();};
            Click("JournalPrev",()=>{index--;draw();});Click("JournalNext",()=>{index++;draw();});
            Click("JournalSelect",()=>{marks.UnionWith(visible.Select(x=>x.Id));draw();});
            Click("JournalClear",()=>{marks.Clear();draw();});
            Click("JournalAdd",()=>{
                AddJournalItems(rows.Where(x=>marks.Contains(x.Id)),level);
                marks.Clear();draw();
            });
            profile.TextChanged+=delegate{
                if(marks.Count>0){marks.Clear();draw();}
                if(ilvl.Text!="")ilvl.Clear();
            };
        }
    }
}
