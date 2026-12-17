using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace SimCBot {
    internal class Candidate {
        public string Key, Value, Title, Source;
        public bool Locked=false;
        public bool VaultCopy;
        public string Stamp {get{return (Source=="手册"?Planner.JournalNote:"")+Planner.OptionId(Key,Value,VaultCopy);}}
        public override string ToString(){return Title;}
    }
    internal static class Planner {
        internal static readonly Dictionary<string,string> Slots = new Dictionary<string,string>{
            {"head","头部"},{"neck","颈部"},{"shoulders","肩部"},{"back","背部"},{"chest","胸部"},{"wrists","手腕"},
            {"hands","手部"},{"waist","腰部"},{"legs","腿部"},{"feet","脚部"},{"finger1","戒指一"},{"finger2","戒指二"},
            {"trinket1","饰品一"},{"trinket2","饰品二"},{"main_hand","主手"},{"off_hand","副手"},{"talents","天赋"},
            {"food","食物"},{"flask","合剂"},{"potion","药水"},{"augmentation","强化符文"},
            {"temporary_enchant","武器强化"},{"omnium_talents","宝典"}
        };
        internal static bool GearOnly(string key){
            return key=="talents"||key=="food"||key=="flask"||key=="potion"||key=="augmentation"||
                key=="temporary_enchant"||key=="omnium_talents";
        }
        static readonly Dictionary<string,string> Aliases=new Dictionary<string,string>{
            {"wrist","wrists"},{"hand","hands"},{"foot","feet"},{"shoulder","shoulders"},{"leg","legs"},{"ring1","finger1"},{"ring2","finger2"}
        };
        internal static string Canon(string k){k=k.Trim().ToLowerInvariant();return Aliases.ContainsKey(k)?Aliases[k]:k;}
        static readonly Regex Actor=new Regex(@"(?im)^[ \t]*(deathknight|demonhunter|druid|evoker|hunter|mage|monk|paladin|priest|rogue|shaman|warlock|warrior)[ \t]*=[ \t]*([^\r\n]+)");
        internal static string Identify(string text){
            var a=Actor.Match(text);
            if(!a.Success)return "";
            var k=a.Groups[1].Value.ToLowerInvariant().Replace("deathknight","death_knight").Replace("demonhunter","demon_hunter");
            var spec=Regex.Match(text,"(?im)^[ \\t]*(?:spec|specialization)[ \\t]*=[ \\t]*\"?([a-z_]+)").Groups[1].Value;
            string name=ChineseReport.Lookup(spec+"_"+k);
            return name!=""?name:ChineseReport.Lookup(k);
        }
        internal static string Player(string text){
            string value=Actor.Match(text).Groups[2].Value.Trim().Trim('"');
            if(Regex.IsMatch(value,@"^MID\d+_"))return "示例角色";
            return value;
        }
        internal static string ToolName(string key){
            return key=="Gear"?"配装优化":key=="Drops"?"掉落评估":key=="Advanced"?"高级模拟":"快速模拟";
        }
        internal static string FightName(string key){
            return key=="DungeonSlice"?"地下城片段":key=="HecticAddCleave"?"频繁增援":key=="LightMovement"?"轻度移动":
                key=="HeavyMovement"?"高频移动":key=="CastingPatchwerk"?"目标施法":key=="CleaveAdd"?"单怪增援":"站桩输出";
        }
        internal static string Normalize(string text){
            // Pasting a Markdown-formatted export can escape comments and append hard line breaks.
            string clean=text??"";
            if(clean.Contains("\\")){
                clean=Regex.Replace(clean,@"(?m)^([ \t]*)((?:\\#)+)",m=>m.Groups[1].Value+m.Groups[2].Value.Replace("\\",""));
                clean=Regex.Replace(clean,@"(?m)^([ \t]*)\\+#","$1#");
                clean=Regex.Replace(clean,@"(?m)\\+[ \t]*(?=\r?$)","");
            }
            return Regex.Replace(clean,@"(?im)^[ \t]*region[ \t]*=[ \t]*(?:"""")?[ \t]*(?:\r?\n|\z)","");
        }
        internal static string ItemId(string value){return Regex.Match(value,@"(?:^|,)id=(\d+)").Groups[1].Value;}
        static string Family(string key){
            if(key=="finger1"||key=="finger2")return "finger";
            if(key=="trinket1"||key=="trinket2")return "trinket";
            return key;
        }
        static bool Flexible(Candidate c){
            return !c.VaultCopy&&(c.Source=="背包"||c.Source=="宝库"||c.Source=="手册")&&Family(c.Key)!=c.Key;
        }
        // A copy may have the original's exact stats but a user-selected slot.
        internal const string VaultCopyNote="[宝库复制]";
        internal const string JournalNote="[手册掉落]";
        internal static string OptionId(string key,string value,bool vaultCopy){
            return (vaultCopy?VaultCopyNote:"")+key+"="+value;
        }
        static string Field(string value,string field){
            return Regex.Match(value,@"(?:^|,)"+field+@"=([^,]+)").Groups[1].Value;
        }
        static string Describe(string slot,string value,string comment,int index){
            if(slot=="talents"||slot=="omnium_talents")return comment!=""?comment:"方案 "+index;
            string id=ItemId(value);
            string name=id==""?"":ChineseReport.Lookup("item_"+id);
            if(name=="")name=ChineseReport.Lookup(value.Split(',')[0]);
            string level=Field(value,"(?:ilevel|ilvl)");
            var m=Regex.Match(comment,@"(?i)\s*[(（]\s*(?:(?:ilvl|装备等级|装等)\s*[:：]?\s*)?(\d{1,4})\s*级?\s*[)）]\s*$");
            if(m.Success){
                if(level=="")level=m.Groups[1].Value;
                comment=comment.Substring(0,m.Index).Trim();
            }
            if(Regex.IsMatch(comment,@"[\u4e00-\u9fff]")&&comment.Length<=90)
                name=Regex.Replace(comment,"^"+Slots[slot]+@"\s*[·:：]\s*","");
            if(name=="")name=id!=""?"物品 "+id:index==0?"已配置":"候选 "+index;
            return name+(level!=""?"  "+level+" 级":"");
        }
        static string Value(string s){return s.Trim().Trim('"');}
        static Dictionary<string,string> ReadEquipped(string profile,bool names){
            var eq=new Dictionary<string,string>();
            string note="";
            foreach(string raw in Normalize(profile).Split('\n')){
                string l=raw.Trim();
                if(l=="")continue;
                if(l.StartsWith("#")){
                    string comment=l.TrimStart('#',' ','\t');
                    if(comment!="")note=comment.Contains("=")?"":comment;
                    continue;
                }
                var pos=l.IndexOf('=');
                string oldNote=note;note="";
                if(pos<1)continue;
                var k=Canon(l.Substring(0,pos));
                if(!Slots.ContainsKey(k)||(names&&GearOnly(k)))continue;
                string v=Value(l.Substring(pos+1));
                eq[k]=names?Describe(k,v,oldNote,0):v;
            }
            return eq;
        }
        internal static Dictionary<string,string> Equipped(string profile){return ReadEquipped(profile,false);}
        internal static Dictionary<string,string> EquippedNames(string profile){return ReadEquipped(profile,true);}
        static void Disambiguate(List<Candidate> all){
            // Same item at several upgrade levels or with different sockets/enchants.
            foreach(var group in all.GroupBy(c=>c.Title).Where(g=>g.Count()>1)){
                int n=0;
                var fields=new Dictionary<string,string>{{"enchant_id","附魔"},{"gem_id","宝石"},{"bonus_id","奖励"},{"crafted_stats","属性"}};
                var differing=fields.Where(f=>group.Select(c=>Field(c.Value,f.Key)).Distinct().Count()>1).ToList();
                foreach(var c in group){
                    c.Title+="  #"+(++n);
                    foreach(var f in differing){
                        string v=Field(c.Value,f.Key);
                        if(v!="")c.Title+="  "+f.Value+" "+v;
                    }
                }
            }
        }
        internal static List<Candidate> Parse(string profile,string added,bool gear){
            var eq=Equipped(profile);
            var all=new List<Candidate>();
            var seen=new HashSet<string>();
            foreach(var isExtra in new[]{false,true}){
                string note="",source=isExtra?"手动":"背包";
                int line=0;
                foreach(string raw in Normalize(isExtra?added:profile).Split('\n')){
                    line++;
                    string l=raw.Trim();
                    if(l.Length==0)continue;
                    bool commented=l.StartsWith("#");
                    if(!commented&&!isExtra){note="";continue;}
                    if(commented)l=l.TrimStart('#',' ','\t');
                    if(l=="")continue;
                    string oldNote=note;note="";
                    int pos=l.IndexOf('=');
                    string k=pos>0?Canon(l.Substring(0,pos)):"";
                    if(!Slots.ContainsKey(k)){
                        if(isExtra&&!commented)throw new ArgumentException("候选第 "+line+" 行不是装备或天赋。请粘贴完整的物品行。");
                        if(!isExtra&&Regex.IsMatch(l,@"(?i)^(?:gear from (?:the )?)?(?:(?:great |weekly )?vault|weekly rewards?|宏伟宝库|伟大宝库|宝库|每周奖励)(?:\s|[：:装奖]|$)"))
                            source="宝库";
                        else if(!isExtra&&Regex.IsMatch(l,@"(?i)^(?:end of (?:weekly rewards?|great vault)|additional character info|(?:gear from (?:the )?)?(?:bags?|inventory|背包)(?:\s|[：:装]|$))"))
                            source="背包";
                        else if(pos<0)note=Regex.Replace(l,@"(?i)^saved loadout\s*[:：]\s*","").Trim();
                        continue;
                    }
                    if(!gear&&GearOnly(k))continue;
                    string v=Value(l.Substring(pos+1));
                    if(v=="" || v.Any(Char.IsWhiteSpace)||v.Contains("\"")||v.Contains("$(")||v.Any(Char.IsControl)
                        ||v.Contains("\\")||v.Contains("../")||v.Contains("://")||v.Contains(":/" )||v.StartsWith("/"))
                        throw new ArgumentException("请检查候选的"+Slots[k]+"数据，每行填写一个完整选项。");
                    // This marker belongs to one extra item, never to the rest of the input.
                    bool vaultCopy=isExtra&&!GearOnly(k)&&(oldNote==VaultCopyNote||
                        oldNote.StartsWith(VaultCopyNote+" ",StringComparison.Ordinal));
                    if(vaultCopy)oldNote=oldNote.Substring(VaultCopyNote.Length).TrimStart();
                    bool journal=isExtra&&!vaultCopy&&!GearOnly(k)&&oldNote.StartsWith(JournalNote+" ",StringComparison.Ordinal);
                    if(journal)oldNote=oldNote.Substring(JournalNote.Length).TrimStart();
                    var c=new Candidate{Key=k,Value=v,VaultCopy=vaultCopy,
                        Source=vaultCopy?"宝库":journal?"手册":k=="talents"||k=="omnium_talents"?"天赋":source};
                    bool both=Flexible(c);
                    string family=Family(k);
                    if(both&&eq.Any(p=>Family(p.Key)==family&&p.Value==v))continue;
                    if((eq.ContainsKey(k)&&eq[k]==v)||!seen.Add(c.Stamp))continue;
                    if(both)seen.Add((journal?JournalNote:"")+family+(k.EndsWith("1")?"2":"1")+"="+v);
                    string slot=both?(family=="finger"?"戒指":"饰品"):Slots[k];
                    c.Title=slot+" · "+Describe(k,v,oldNote,all.Count+1);
                    all.Add(c);
                    if(all.Count>500)throw new ArgumentException("候选超过 500 项，请分批导入。");
                }
            }
            Disambiguate(all);
            return all;
        }
        internal static string Apply(string text,List<Candidate> changes){
            var b=new StringBuilder();var keys=new HashSet<string>(changes.Select(x=>x.Key));
            if(keys.Contains("omnium_talents"))keys.Add("omnium_talents+");
            if(keys.Contains("talents")){
                // A full loadout supersedes component overrides. Omnium remains independent.
                foreach(string k in new[]{"class_talents","spec_talents","hero_talents"}){
                    keys.Add(k);keys.Add(k+"+");
                }
            }
            foreach(string raw in text.Split('\n')){
                int i=raw.IndexOf('=');
                if(i>0&&keys.Contains(Canon(raw.Substring(0,i))))continue;
                b.AppendLine(raw.TrimEnd('\r'));
            }
            foreach(var c in changes){
                if(!GearOnly(c.Key))b.Append("# ").AppendLine(c.Title);
                b.Append(c.Key).Append('=').AppendLine(c.Value);
            }
            return b.ToString();
        }
        static Candidate InSlot(Candidate c,string key){
            if(!Flexible(c))return c;
            int split=c.Title.IndexOf(" · ",StringComparison.Ordinal);
            return new Candidate{Source=c.Source,Key=key,Value=c.Value,
                Title=Slots[key]+(split<0?" · "+c.Title:c.Title.Substring(split))};
        }
        static string PairKey(string a,string b){
            return String.CompareOrdinal(a,b)<=0?a+"\n"+b:b+"\n"+a;
        }
        // Per-class item ids from the engine's MID1, MID2 and MID3 set definitions (12.2.0.71509).
        static readonly string[] sets="1:1:249955,249953,249952,249951,249950 1:2:249964,249962,249961,249960,249959 1:3:249991,249989,249988,249987,249986 1:4:250009,250007,250006,250005,250004 1:5:250052,250051,250050,250054,250049 1:6:249973,249971,249970,249969,249968 1:7:249982,249980,249979,249978,249977 1:8:250063,250061,250060,250059,250058 1:9:250043,250042,250041,250045,250040 1:10:250018,250016,250015,250014,250013 1:11:250027,250025,250024,250023,250022 1:12:250036,250034,250033,250032,250031 1:13:250000,249998,249997,249996,249995 2:1:271459,271457,271456,271455,271454 2:2:271468,271466,271465,271464,271463 2:3:271495,271493,271492,271491,271490 2:4:271513,271511,271510,271509,271508 2:5:271556,271555,271554,271558,271553 2:6:271477,271475,271474,271473,271472 2:7:271486,271484,271483,271482,271481 2:8:271567,271565,271564,271563,271562 2:9:271547,271546,271545,271549,271544 2:10:271522,271520,271519,271518,271517 2:11:271531,271529,271528,271527,271526 2:12:271540,271538,271537,271536,271535 2:13:271504,271502,271501,271500,271499 3:1:281760,281758,281757,281756,281755 3:2:281769,281767,281766,281765,281764 3:3:281796,281794,281793,281792,281791 3:4:281814,281812,281811,281810,281809 3:5:281857,281856,281855,281854,281859 3:6:281778,281776,281775,281774,281773 3:7:281787,281785,281784,281783,281782 3:8:281868,281866,281865,281864,281863 3:9:281848,281847,281846,281850,281845 3:10:281823,281821,281820,281819,281818 3:11:281832,281830,281829,281828,281827 3:12:281841,281839,281838,281837,281836 3:13:281805,281803,281802,281801,281800".Split(' ');
        static readonly string[] classNames="none warrior paladin hunter rogue priest deathknight shaman mage warlock monk druid demonhunter evoker".Split(' ');
        static readonly string[] setParts={"head","shoulders","chest","hands","legs"};
        internal static HashSet<string> SetItems(string text,out string label){
            var equipped=Equipped(text);
            int cls=Array.IndexOf(classNames,Actor.Match(text).Groups[1].Value.ToLowerInvariant());
            label="";
            int best=0;
            var items=new HashSet<string>();
            foreach(var code in sets.Reverse()){
                var part=code.Split(':');
                if(part[1]!=cls.ToString())continue;
                var ids=new HashSet<string>(part[2].Split(','));
                int count=setParts.Count(k=>equipped.ContainsKey(k)&&ids.Contains(ItemId(equipped[k])));
                if(count>best){
                    label="第 "+part[0]+" 赛季   ·   已穿 "+count+" 件";
                    best=count;items=ids;
                }
            }
            return items;
        }
        static bool LegalPair(string a,string b,HashSet<string> seen){
            string id=ItemId(a);
            return (id==""||id!=ItemId(b))&&seen.Add(PairKey(a,b));
        }
        static IEnumerable<List<Candidate>> Options(IGrouping<string,Candidate> group,
            Dictionary<string,string> equipped,bool drops,HashSet<string> locked){
            string family=group.Key;
            if(family!="finger"&&family!="trinket"){
                if(!locked.Contains(family))foreach(var c in group)yield return new List<Candidate>{c};
                yield break;
            }
            string k1=family+"1",k2=family+"2";
            string a=equipped.ContainsKey(k1)?equipped[k1]:"",b=equipped.ContainsKey(k2)?equipped[k2]:"";
            var first=new List<Candidate>();
            var second=new List<Candidate>();
            // Generate singles first. Preserve the occupied slot when one ring/trinket stays equipped.
            var seen=new HashSet<string>{PairKey(a,b)};
            foreach(var c in group){
                if(!locked.Contains(k1)&&(c.Key==k1||Flexible(c))){
                    var x=InSlot(c,k1);
                    first.Add(x);
                    if(LegalPair(x.Value,b,seen))yield return new List<Candidate>{x};
                }
                if(!locked.Contains(k2)&&(c.Key==k2||Flexible(c))){
                    var y=InSlot(c,k2);
                    second.Add(y);
                    if(LegalPair(a,y.Value,seen))yield return new List<Candidate>{y};
                }
            }
            if(drops)yield break;
            foreach(var x in first)foreach(var y in second){
                if(x.Value==y.Value||(x.Source=="宝库"&&y.Source=="宝库"))continue;
                if(LegalPair(x.Value,y.Value,seen))yield return new List<Candidate>{x,y};
            }
        }
        // Counting and execution use exactly the same legal combinations. Never materialize
        // the full Cartesian product when the user selects hundreds of items at once.
        static List<List<Candidate>> Groups(RunSpec baseline,List<Candidate> selected){
            var groups=new List<List<Candidate>>{new List<Candidate>()};
            if(baseline.Tool!="Drops"&&baseline.Tool!="Gear")return groups;
            bool drops=baseline.Tool=="Drops";
            var equipped=Equipped(baseline.Profile);
            var locked=new HashSet<string>(selected.Where(c=>c.Locked).Select(c=>c.Key));
            if(baseline.LockedSlots!=null)locked.UnionWith(baseline.LockedSlots.Select(Canon));
            var families=selected.Where(c=>!c.Locked).GroupBy(c=>Family(c.Key));
            HashSet<string> fixedPieces=null,ids=null;
            if(baseline.MinimumSet>0&&!drops){
                string label;
                ids=SetItems(baseline.Profile,out label);
                fixedPieces=new HashSet<string>(setParts.Where(k=>equipped.ContainsKey(k)&&ids.Contains(ItemId(equipped[k]))));
                if(fixedPieces.Count<baseline.MinimumSet)return groups;
                // Once a slot is processed its piece count cannot change again. Process
                // potential gains before losses so a legal swap across slots is retained.
                families=families.OrderBy(g=>!setParts.Contains(g.Key)?2:fixedPieces.Contains(g.Key)?1:0);
            }
            foreach(var family in families){
                if(drops&&GearOnly(family.Key))continue;
                int previous=drops?1:groups.Count;
                foreach(var option in Options(family,equipped,drops,locked)){
                    bool vault=option.Any(c=>c.Source=="宝库");
                    for(int i=0;i<previous;i++){
                        if(vault&&groups[i].Any(c=>c.Source=="宝库"))continue;
                        var plan=new List<Candidate>(groups[i]);
                        plan.AddRange(option);
                        if(fixedPieces!=null){
                            int remain=fixedPieces.Count+plan.Where(c=>setParts.Contains(c.Key)).Sum(c=>(ids.Contains(ItemId(c.Value))?1:0)-(fixedPieces.Contains(c.Key)?1:0));
                            if(remain<baseline.MinimumSet)continue;
                        }
                        groups.Add(plan);
                        if(groups.Count>128)return groups;
                    }
                }
            }
            return groups;
        }
        internal static int CountPlans(RunSpec baseline,List<Candidate> selected){
            return Groups(baseline,selected).Count;
        }
        internal static List<RunSpec> Build(RunSpec baseline,List<Candidate> selected){
            var results=new List<RunSpec>();
            baseline.Label="当前配置";
            baseline.Profile=Normalize(baseline.Profile);
            results.Add(baseline);
            Simulation.BuildInput(baseline);
            if(baseline.Tool!="Drops"&&baseline.Tool!="Gear")return results;
            if(selected.Count==0)throw new ArgumentException("请勾选至少一件候选装备或一套天赋。");
            baseline.Batch=Guid.NewGuid().ToString("N");
            var groups=Groups(baseline,selected);
            if(groups.Count>128)throw new ArgumentException("超过单批 128 个方案，请减少所选候选项或分批模拟。");
            foreach(var list in groups.Skip(1)){
                var run=baseline.Copy();run.Profile=Apply(baseline.Profile,list);
                run.Label=String.Join("  ＋  ",list.Select(c=>c.Title));
                Simulation.BuildInput(run);
                results.Add(run);
            }
            if(results.Count==1)throw new ArgumentException("没有可用组合，请检查栏位锁定、套装件数及戒指、饰品是否重复。");
            return results;
        }
    }
}
