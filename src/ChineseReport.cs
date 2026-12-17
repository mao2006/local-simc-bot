using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Reflection;
using System.Globalization;
using System.Net;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace SimCBot
{
    internal sealed class ChineseReport
    {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static readonly Encoding Utf8=new UTF8Encoding(false);
        static readonly Map Empty=new Map();
        static readonly Dictionary<string,string> Lex=LoadNames();
        static readonly Dictionary<string,string> Client=ClientNames();
        static Dictionary<string,string> ClientNames(){
            var table=new Dictionary<string,string>(180000,StringComparer.Ordinal);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Client.zh.tsv"))
            using(var reader=new StreamReader(stream,Utf8)){
                string line;
                while((line=reader.ReadLine())!=null){
                    int i=line.IndexOf('\t');
                    if(i>0)table[line.Substring(0,i)]=line.Substring(i+1);
                }
            }
            return table;
        }
        static string ClientLabel(string key){
            string name;return Client.TryGetValue(key,out name)?name:"";
        }
        // SimC's native talent table provides a token but no spell ID.
        // Use the narrowest unambiguous client mapping for this specialization.
        static readonly string[] Classes={"","warrior","paladin","hunter","rogue","priest","death_knight",
            "shaman","mage","warlock","monk","druid","demon_hunter","evoker"};
        static readonly Dictionary<string,string> Specializations=
            ("arms_warrior:71 fury_warrior:72 protection_warrior:73 holy_paladin:65 protection_paladin:66 retribution_paladin:70 "+
             "beast_mastery_hunter:253 marksmanship_hunter:254 survival_hunter:255 assassination_rogue:259 outlaw_rogue:260 subtlety_rogue:261 "+
             "discipline_priest:256 holy_priest:257 shadow_priest:258 blood_death_knight:250 frost_death_knight:251 unholy_death_knight:252 "+
             "elemental_shaman:262 enhancement_shaman:263 restoration_shaman:264 arcane_mage:62 fire_mage:63 frost_mage:64 "+
             "affliction_warlock:265 demonology_warlock:266 destruction_warlock:267 brewmaster_monk:268 windwalker_monk:269 mistweaver_monk:270 "+
             "balance_druid:102 feral_druid:103 guardian_druid:104 restoration_druid:105 havoc_demon_hunter:577 vengeance_demon_hunter:581 "+
             "devourer_demon_hunter:1480 devastation_evoker:1467 preservation_evoker:1468 augmentation_evoker:1473")
            .Split(' ').ToDictionary(x=>x.Split(':')[0],x=>x.Split(':')[1]);
        readonly string specCode,classCode;
        readonly HashSet<string> fallback=new HashSet<string>();
        string TalentLabel(string token){
            string k=Key(token);
            foreach(string prefix in new[]{"spec_"+specCode+"_","talent_"+classCode+"_","talent_","tree_","effect_"}){
                string name=ClientLabel(prefix+k);
                if(name!="")return name;
            }
            string result=Lookup(token);
            if(result!="")fallback.Add(result);
            return result;
        }
        readonly StringBuilder h=new StringBuilder(160000);
        readonly Dictionary<string,int> unknown=new Dictionary<string,int>();
        readonly List<object> actions=new List<object>();
        readonly List<object> hits;
        readonly Dictionary<object,string> summons=new Dictionary<object,string>();
        readonly object report,sim,p,d,opt;
        readonly string raw,player,mode,version,specialization;
        readonly double dps,seconds,error,totalDamage;
        readonly bool example;
        readonly int iterations;
        int charts;

        static string Resource(string name) {
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using(var rd=new StreamReader(s,Utf8)) return rd.ReadToEnd();
        }
        static Dictionary<string,string> LoadNames() {
            var dict=new Dictionary<string,string>();
            foreach(string l in Resource("Names.zh.tsv").Split('\n')){
                var cells=l.Trim().Split('\t');
                if(cells.Length==2) dict[cells[0]]=cells[1];
            }
            foreach(string s in ("energy 能量|chi 真气|mana 法力值|rage 怒气|focus 集中值|runes 符文|runic_power 符文能量|combo_points 连击点|holy_power 神圣能量|health 生命值|pain 痛苦值|astral_power 星界能量|maelstrom 漩涡值|soul_shard 灵魂碎片|soul_shards 灵魂碎片|fury 恶魔之怒|essence 精华|insanity 狂乱值|stagger 醉拳|rune 符文|rune_power 符文能量|lunar_power 星界能量|arcane_charges 奥术充能|"+
            "head 头部|neck 颈部|shoulders 肩部|back 背部|chest 胸部|wrists 手腕|hands 手部|waist 腰部|legs 腿部|feet 脚部|finger1 戒指一|finger2 戒指二|trinket1 饰品一|trinket2 饰品二|main_hand 主手|off_hand 副手|shirt 衬衣|tabard 战袍|ranged 远程武器|"+
            "stragiint 主属性|stragi 力量或敏捷|agiint 敏捷或智力|strint 力量或智力|agility 敏捷|intellect 智力|strength 力量|stamina 耐力|armor 护甲|crit_rating 暴击|haste_rating 急速|mastery_rating 精通|versatility_rating 全能|avoidance_rating 闪避|speed_rating 移动速度|leech_rating 吸血|attack_power 攻击强度|spell_power 法术强度|"+
            "physical 物理|holy 神圣|arcane 奥术|frost 冰霜|shadow 暗影|fire 火焰|nature 自然|chaos 混乱|bleed 流血|crit 暴击|hit 普通命中|miss 未命中|parry 招架|glance 偏斜|dodge 躲闪|block 格挡|immune 免疫|resist 抵抗|patchwerk 站桩判断|none 无|"+
            "arms_warrior 武器战士|fury_warrior 狂怒战士|protection_warrior 防护战士|retribution_paladin 惩戒圣骑士|protection_paladin 防护圣骑士|holy_paladin 神圣圣骑士|beast_mastery_hunter 野兽控制猎人|marksmanship_hunter 射击猎人|survival_hunter 生存猎人|assassination_rogue 刺杀潜行者|outlaw_rogue 狂徒潜行者|subtlety_rogue 敏锐潜行者|shadow_priest 暗影牧师|discipline_priest 戒律牧师|holy_priest 神圣牧师|unholy_death_knight 邪恶死亡骑士|frost_death_knight 冰霜死亡骑士|blood_death_knight 鲜血死亡骑士|elemental_shaman 元素萨满祭司|enhancement_shaman 增强萨满祭司|restoration_shaman 恢复萨满祭司|arcane_mage 奥术法师|fire_mage 火焰法师|frost_mage 冰霜法师|affliction_warlock 痛苦术士|demonology_warlock 恶魔学识术士|destruction_warlock 毁灭术士|balance_druid 平衡德鲁伊|feral_druid 野性德鲁伊|guardian_druid 守护德鲁伊|restoration_druid 恢复德鲁伊|havoc_demon_hunter 浩劫恶魔猎手|vengeance_demon_hunter 复仇恶魔猎手|devourer_demon_hunter 噬灭恶魔猎手|devastation_evoker 湮灭唤魔师|augmentation_evoker 增辉唤魔师|preservation_evoker 恩护唤魔师").Split('|')){
                var a=s.Split(' '); dict[a[0]]=a[1];
            }
            return dict;
        }
        static Map Dict(object obj) { return obj as Map ?? Empty; }
        static object F(object o,string path){
            foreach(var k in path.Split('.')) {object value;if(!Dict(o).TryGetValue(k,out value))return null;o=value;}return o;
        }
        static string S(object o,string path) {return Convert.ToString(F(o,path),Inv)??"";}
        static double Num(object o) {
            double n;return Double.TryParse(Convert.ToString(o,Inv),NumberStyles.Float,Inv,out n) && !Double.IsNaN(n) && !Double.IsInfinity(n)?n:0;
        }
        static double N(object o,string path){return Num(F(o,path));}
        static object[] A(object o,string path){return F(o,path) as object[]??new object[0];}
        static string E(string x){return WebUtility.HtmlEncode(x??"");}
        static string Val(double x,int decimals=0){return x.ToString("N"+decimals,Inv);}
        static string Svg(double x){return x.ToString("0.##",Inv);}
        static string V(object o,string k,int digits=0){return F(o,k)==null?"—":Val(N(o,k),digits);}
        static string Pct(double x,int digits=2){return Val(x,digits)+"%";}
        static string Key(string value){return Regex.Replace((value??"").ToLowerInvariant(),"[^a-z0-9]+","_").Trim('_');}
        internal static string Lookup(string name){
            string key=Key(name),v;
            if((key.StartsWith("item_")||key.StartsWith("currency_")||key.StartsWith("tree_"))&&Client.TryGetValue(key,out v))return v;
            if(Lex.TryGetValue(key,out v))return v;
            if(Lex.TryGetValue(Key((name??"").Replace("'","").Replace("’","")),out v))return v;
            if(Regex.IsMatch(key,@"_\d+$") && Lex.TryGetValue(Regex.Replace(key,@"_\d+$",""),out v))return v;
            return ClientLabel("effect_"+key);
        }
        internal static string Player(string name){
            if(!Regex.IsMatch(name??"", @"^MID\d+_",RegexOptions.IgnoreCase))return name;
            string key=Regex.Replace(Key(name),@"^mid\d+_","").Replace("deathknight_","death_knight_").Replace("demonhunter_","demon_hunter_");
            foreach(var cls in new[]{"death_knight","demon_hunter","druid","evoker","hunter","mage","monk","paladin","priest","rogue","shaman","warlock","warrior"}){
                if(!key.StartsWith(cls+"_"))continue;
                string spec=key.Substring(cls.Length+1),v;
                while(spec.Length>0){
                    if(Lex.TryGetValue(spec+"_"+cls,out v))return v+"示例";
                    int at=spec.LastIndexOf('_');if(at<0)break;
                    spec=spec.Substring(0,at);
                }
                return Lex.TryGetValue(cls,out v)?v+"示例":"职业示例";
            }
            return "职业示例";
        }
        internal static string Mode(string key){return key=="PTR"?"测试服":"其他版本";}
        static string Label(string key,string alt){var s=Lookup(key);return E(s!=""?s:alt);}
        readonly Dictionary<string,string> knownEffects=new Dictionary<string,string>();
        string EffectName(object o,string token,string manual){
            string key=Key(token);
            double id=N(o,"spell");if(id<=0)id=N(o,"id");
            string name=id>2?ClientLabel("spell_"+Svg(id)):"";
            if(name==""){
                if(knownEffects.ContainsKey(key))return knownEffects[key];
                name=ClientLabel("effect_"+key);
            }
            if(name=="")return "";
            // Same client spell can have multiple rows for sources, stats and hands.
            var stat=Regex.Match(key,@"_(penalty_)?(crit|mastery|haste|vers|agility|intellect|strength)$");
            var suffix=Regex.Match(manual,@"（[^（）]+）$");
            if(stat.Success&&(key.Contains("infusion")||key.Contains("potion_of_"))){
                string attribute=stat.Groups[2].Value;
                name+="（"+(attribute=="vers"?"全能":attribute=="haste"?"急速":attribute=="mastery"?"精通":Lookup(attribute))+
                    (stat.Groups[1].Success?"惩罚":"")+"）";
            }else if(key=="stand_ready"||key=="teachings_of_the_monastery"){
                string source=TalentLabel(key);
                if(source!=""&&name!=source)name+="（"+source+"）";
            }else if(suffix.Success&&!name.EndsWith(suffix.Value,StringComparison.Ordinal))name+=suffix.Value;
            else if(key.EndsWith("_mh"))name+="（主手）";
            else if(key.EndsWith("_oh"))name+="（副手）";
            if(id>2)knownEffects[key]=name;
            return name;
        }
        string Name(object o,string type="技能"){
            string key=S(o,"name"), name=Lookup(key);
            if(type=="物品"){
                var item=ClientLabel("item_"+Regex.Match(S(o,"encoded_item"),@"\bid=(\d+)").Groups[1].Value);
                if(item!="")return E(item);
            }else{
                string exact=EffectName(o,key,name);
                if(exact!="")return E(exact);
            }
            if(name=="")name=Lookup(S(o,"spell_name"));
            if(name==""){
                var suffix=Regex.Match(key,@"_(damage|proc|mh|oh)$");
                if(suffix.Success){
                    name=Lookup(key.Substring(0,suffix.Index));
                    if(name!="")name+=suffix.Value=="_mh"?"（主手）":suffix.Value=="_oh"?"（副手）":suffix.Value=="_proc"?"（触发）":"（伤害）";
                }
            }
            if(name!=""){
                if((N(o,"id")>2||N(o,"spell")>2)&&type!="物品")fallback.Add(name);
                return E(name);
            }
            double id=N(o,"id");if(id<=0)id=N(o,"spell");
            if(id<=0)id=Num(Regex.Match(S(o,"encoded_item"),@"\bid=(\d+)").Groups[1].Value);
            if(id>0&&type=="物品"&&Lookup("item_"+Svg(id))!="")return E(Lookup("item_"+Svg(id)));
            if(id>0)return type+" "+Svg(id);
            if(!unknown.ContainsKey(key))unknown[key]=unknown.Count+1;
            return type+"（序号 "+unknown[key]+"）";
        }
        static string Explain(string msg){
            if(msg.StartsWith("Rune of Unleashed Fire"))return "释放火焰符文的触发方式仍待验证。模拟假定效果作用于原目标，造成伤害时触发伤害，施加治疗或光环时触发治疗。";
            if(msg.StartsWith("Rune of Voidtouched Orbs")||msg.StartsWith("Rune of Void-Touched Orbs"))return "虚空之触宝珠符文的触发方式仍待验证。模拟假定造成伤害或治疗后可触发宝珠，所有宝珠会同时独立作用于原目标，脱战时也能累积。";
            if(msg.StartsWith("Chronosurge"))return "时流涌动的触发条件仍待验证。当前只在成功施法时判定触发。";
            if(msg.Contains("does not support fight style"))return "该专精不支持所选战斗场景，模拟结果不可靠。";
            return Label(msg.Split(':')[0],"部分效果")+"的模拟方式尚待核对，建议结合实战验证。";
        }
        internal static string Warning(string msg){
            if(String.IsNullOrEmpty(msg))return "";
            if(!Regex.IsMatch(msg,"[A-Za-z]"))return msg;
            var t=msg.Split('·').Last().Split('（')[0].Trim();
            var name=Lookup(t.Split(':')[0]);
            return (name.Length>0?name:"部分效果")+"的触发机制尚待验证，详见报告。";
        }
        ChineseReport(object data,string native,int requested,bool isSample){
            report=data;raw=native;sim=F(report,"sim");opt=F(sim,"options");p=A(sim,"players").FirstOrDefault();d=F(p,"collected_data");
            if(p==null || F(d,"dps.mean")==null)throw new InvalidDataException("模拟结果缺少角色或每秒伤害统计。");
            string use=S(opt,"dbc.version_used");
            mode=Mode(use); version=E(S(opt,"dbc."+use+".wow_version"));
            player=E(Player(S(p,"name")));specialization=Label(S(p,"specialization"),"角色");
            string specKey=Key(S(p,"specialization"));
            Specializations.TryGetValue(specKey,out specCode);
            classCode=Array.FindLastIndex(Classes,k=>k!=""&&specKey.EndsWith("_"+k,StringComparison.Ordinal)).ToString(Inv);
            dps=N(d,"dps.mean");seconds=N(d,"fight_length.mean");error=1.96*N(d,"dps.mean_std_dev");
            totalDamage=F(d,"compound_dmg.mean")!=null?N(d,"compound_dmg.mean"):N(d,"dmg.mean");
            iterations=requested>0?requested:(int)N(d,"dps.count");example=isSample;
            foreach(var x in A(p,"stats"))Collect(x);
            int count=0;
            foreach(var pet in Dict(F(p,"stats_pets"))){
                string source=Label(pet.Key,"召唤物 "+(++count));
                foreach(var x in pet.Value as object[]??A(pet.Value,"stats"))Collect(x,source);
            }
            hits=actions.Where(a=>S(a,"type")=="damage"&&Contribution(a)>0).OrderByDescending(Share).ToList();
            foreach(var a in hits)hitNames[a]=BaseActionName(a);
            foreach(var group in hits.GroupBy(x=>hitNames[x]).Where(g=>g.Count()>1).ToList()){
                foreach(var a in group){
                    string token=Key(S(a,"name"));
                    string origin=DamageOrigin(token);
                    if(origin!="")hitNames[a]+="（"+E(origin)+"）";
                }
                foreach(var same in group.GroupBy(x=>hitNames[x]).Where(g=>g.Count()>1).ToList()){
                    int i=0;
                    foreach(var a in same)hitNames[a]+=" · 分项 "+(++i);
                }
            }
        }
        readonly Dictionary<object,string> hitNames=new Dictionary<object,string>();
        static readonly Dictionary<string,string> DamageLabels=new Dictionary<string,string>{
            {"_first_attack","第一击"},{"_second_attack","第二击"},{"_third_attack","第三击"},
            {"_instant","直接伤害"},{"_dot","持续伤害"},{"_proc","触发"},{"_shadow_clone","分身"},
            {"_second_hit","第二击"},{"_main_hand","主手"},{"_offhand","副手"},{"_off_hand","副手"},
            {"_explosion","爆炸"},{"_overload","过载"},{"_repeat","重复触发"},{"_frost","冰霜伤害"},
            {"_shadow","暗影伤害"},{"_aoe","范围伤害"},{"_st","单体伤害"},{"_init","初始伤害"},
            {"_finisher","终结技"},{"_damage","直接伤害"},{"_tick","周期伤害"},{"_player","本体"}
        };
        static string DamageOrigin(string token){
            var bonus=Regex.Match(token,@"_mid(\d+)_(\d+)pc$");
            if(bonus.Success)return "第 "+bonus.Groups[1].Value+" 赛季 "+bonus.Groups[2].Value+" 件套";
            if(token.EndsWith("_convoke"))return ClientLabel("talent_convoke_the_spirits");
            if(token.StartsWith("orb_barrage_"))return ClientLabel("talent_orb_barrage");
            foreach(var part in DamageLabels)if(token.EndsWith(part.Key,StringComparison.Ordinal))return part.Value;
            return "";
        }
        void Collect(object a,string source=null){
            actions.Add(a);
            if(source!=null)summons[a]=source;
            foreach(var x in A(a,"children"))Collect(x,source);
        }
        string BaseActionName(object a){
            return (summons.ContainsKey(a)?summons[a]+" · ":"")+Name(a);
        }
        string ActionName(object a){return hitNames.ContainsKey(a)?hitNames[a]:BaseActionName(a);}
        // portion_aps counts only the actor's active time. A short-lived summon
        // needs portion_apse for its contribution over the entire encounter.
        static double Contribution(object a){
            return F(a,"portion_apse.mean")!=null?N(a,"portion_apse.mean"):N(a,"portion_aps.mean");
        }
        void Add(string s){h.Append(s);}
        void Section(int i,string anchor,string title){Add("<section id='"+anchor+"'><h2><i>"+i.ToString("00")+"</i>"+title+"</h2>");}
        void Metrics(params string[] values){
            Add("<div class='metrics'>");for(int i=0;i<values.Length;i+=3)
                Add("<div><small>"+values[i]+"</small><b>"+values[i+1]+"</b><span>"+values[i+2]+"</span></div>");
            Add("</div>");
        }
        void Table(string fields,string style=""){
            Add("<div class='scroll'><table class='"+style+"'><thead><tr><th>"+fields.Replace("|","</th><th>")+"</th></tr></thead><tbody>");
        }
        void Row(params string[] cells){Add("<tr><td>"+String.Join("</td><td>",cells)+"</td></tr>");}
        void End(){Add("</tbody></table></div>");}
        string Bar(double value){return "<div class='bar'><i style='width:"+Svg(Math.Max(0,Math.Min(100,value)))+"%'></i></div>";}
        void Curve(object item,string title,string unit,string color){
            var v=A(item,"data").Select(Num).ToArray();
            if(v.Length<2)return;
            int id=++charts;
            double peak=v.Max(),hi=peak>0?peak:1; int step=Math.Max(1,(int)Math.Ceiling(v.Length/900.0));
            double scale=1000.0/(v.Length-1);
            var path=new StringBuilder();
            for(int i=0;i<v.Length;i+=step)path.Append(Svg(72+i*scale)+","+Svg(182-160*v[i]/hi)+" ");
            if((v.Length-1)%step!=0)path.Append("1072,"+Svg(182-160*v.Last()/hi)+" ");
            Add("<div class='chart'><div class='cap'><b>"+title+"</b><output>峰值 "+Val(peak,peak<10?2:peak<100?1:0)+unit+"</output></div>");
            Add("<svg viewBox='0 0 1100 218' role='img' aria-label='"+title+"变化趋势' data-unit='"+unit+"' data-points='"+String.Join(",",v.Select(Svg))+"'><defs><linearGradient id='g"+id+"' x2='0' y2='1'><stop stop-color='"+color+"' stop-opacity='.23'/><stop offset='1' stop-color='"+color+"' stop-opacity='.01'/></linearGradient></defs>");
            for(int i=0;i<=4;i++){
                double y=22+i*40,mark=hi*(4-i)/4;
                Add("<path d='M72 "+y+" H1072' stroke='#dee8e7'/><text x='60' y='"+(y+5)+"' text-anchor='end'>"+(mark>=10000?Val(mark/10000,1)+"万":Val(mark,hi<=1?2:hi<10?1:0))+"</text>");
            }
            for(int i=0;i<=5;i++)Add("<text x='"+(72+200*i)+"' y='207' text-anchor='middle'>"+Val((v.Length-1)*i/5.0)+" 秒</text>");
            Add("<polygon points='72,182 "+path+"1072,182' fill='url(#g"+id+")'/><polyline fill='none' stroke='"+color+"' stroke-width='2' points='"+path+"'/><path class='cursor' stroke='#365961' stroke-dasharray='4 4' d='M72 22V182' visibility='hidden'/></svg></div>");
        }
        double Share(object a){
            if(F(a,"portion_amount")!=null)return 100*N(a,"portion_amount");
            if(totalDamage>0&&F(a,"actual_amount.mean")!=null)return 100*N(a,"actual_amount.mean")/totalDamage;
            return 100*Contribution(a)/Math.Max(.000001,dps);
        }
        void Summary(){
            double ops=N(d,"executed_foreground_actions.mean"),wait=N(d,"waiting_time.mean");
            
            var first=hits.FirstOrDefault();
            Section(1,"overview","输出概览");
            Metrics("平均总伤害",Val(totalDamage),"每场战斗的有效伤害",
                "平均战斗时长",Val(seconds,1)+" 秒",V(d,"fight_length.min",1)+" 至 "+V(d,"fight_length.max",1)+" 秒",
                "每分钟操作",seconds>0?Val(60*ops/seconds,1)+" 次":"—","平均等待 "+Val(wait,2)+" 秒",
                first!=null?"首位伤害来源":"最高每秒伤害",
                first!=null?Pct(Share(first)):V(d,"dps.max",2),
                first!=null?ActionName(first):"取单次模拟的最高值");
            if(example&&Key(S(p,"specialization"))=="windwalker_monk")Add("<p>本次使用第二赛季踏风示例装备，模拟第三赛季两件套和四件套效果。装备等级和属性保持不变。</p>");
            if(S(p,"role")=="tank"){
                Add("<p>坦克的承伤、治疗和吸收数据见统计与设置。生存表现还取决于战斗场景和敌人攻击方式。</p>");
            }else if(S(p,"role")=="heal"||Regex.IsMatch(Key(S(p,"specialization")),@"^(holy_|restoration_|mistweaver_|preservation_|discipline_)")){
                Add("<p>本报告仅统计伤害输出，无法据此评估团队治疗能力。</p>");
            }
            if(totalDamage>N(d,"dmg.mean")+0.1){
                double extra=totalDamage-N(d,"dmg.mean");
                Add("<p>总伤害已包含宠物与召唤物。角色自身占 "+Pct(100*N(d,"dmg.mean")/totalDamage)+"，宠物与召唤物占 "+Pct(100*extra/totalDamage)+"。部分召唤攻击归入对应技能。</p>");
            }
            Curve(F(d,"timeline_dmg"),"每秒伤害趋势","","#008675");
            Add("<p>"+(example?"曲线沿用原报告的平滑结果。":"曲线展示各次模拟在同一秒内的平均伤害。")+"越接近战斗末尾，仍在战斗的样本越少。将指针移到图上可查看数值。</p>");
            var warnings=A(report,"logs").Select(m=>Explain(S(m,"message"))).Distinct().ToArray();
            if(warnings.Length>0)Add("<details class='notice'><summary>模拟说明 · "+warnings.Length+" 项机制需留意</summary><p>"+String.Join("</p><p>",warnings)+"</p></details>");
            Add("</section>");
        }
        static string ResultName(string key){
            if(key.EndsWith(" (blocked)"))return ResultName(key.Split(' ')[0])+"（格挡）";
            if(key.EndsWith(" (crit blocked)"))return ResultName(key.Split(' ')[0])+"（精确格挡）";
            switch(key.ToLowerInvariant()){case "crit":return "暴击";case "hit":return "普通命中";case "glance":return "偏斜";case "miss":return "未命中";case "dodge":return "躲闪";case "parry":return "招架";case "crit_block":return "暴击格挡";case "block":return "格挡";default:return Label(key,"其他");}
        }
        string Detail(object action){
            var b=new StringBuilder();
            foreach(string k in new[]{"direct_results","tick_results"}){
                foreach(var rr in Dict(F(action,k))) {
                    var q=rr.Value;
                    b.Append("<tr><td>"+(k=="direct_results"?"直接":"周期")+" · "+ResultName(rr.Key)+"</td><td>"+V(q,"count.mean",2)+"</td><td>"+V(q,"pct",1)+"%</td><td>"+V(q,"actual_amount.mean")+"</td><td>"+V(q,"actual_amount.min")+"</td><td>"+V(q,"actual_amount.max")+"</td><td>"+V(q,"fight_actual_amount.mean")+"</td></tr>");
                }
            }
            string info="<div class='sub'>"+Label(S(action,"school"),"其他")+"伤害"+(N(action,"id")>0?" · 技能编号 "+Svg(N(action,"id")):"")+" · 每场平均伤害 "+V(action,"actual_amount.mean",1)+(F(action,"total_intervals.mean")!=null?" · 平均间隔 "+V(action,"total_intervals.mean",2)+" 秒":"")+"</div>";
            return info+(b.Length==0?"":"<div class='scroll'><table><thead><tr><th>伤害类型</th><th>每场次数</th><th>所占比例</th><th>单次均值</th><th>最低</th><th>最高</th><th>每场伤害</th></tr></thead><tbody>"+b+"</tbody></table></div>");
        }
        void Damage(){
            Section(2,"damage","技能伤害");
            Add("<p>各行单独计入伤害，附带效果已拆分。点击技能名查看命中、暴击和单次伤害。</p>");
            if(hitNames.Values.Any(n=>n.Contains(" · 分项 ")))Add("<p>同名且来源无法区分的伤害按本次贡献排序，分项序号不代表施放先后。</p>");
            if(summons.Count>0)Add("<p>宠物和召唤物的每秒伤害按整场战斗时长计算。</p>");
            double sum=hits.Sum(x=>Share(x));
            if(hits.Count>0&&Math.Abs(sum-100)>.01)Add("<p>内核返回的各项占比合计为 "+Pct(sum)+"。表中保留分项原值，总伤害取自角色汇总。</p>");
            double top=hits.Count==0?1:Math.Max(.000001,hits.Max(a=>Share(a)));
            Add("<div class='damage'><div class='drow dhead'><span>技能或效果</span><span>伤害占比</span><span>每秒伤害</span><span>每场命中次数</span><span>暴击率</span></div>");
            foreach(var a in hits){
                double amount=Contribution(a), pct=Share(a);
                var rolls=new[]{"direct_results","tick_results"}.SelectMany(k=>Dict(F(a,k))).ToArray();
                double total=N(a,"num_direct_results.mean")+N(a,"num_tick_results.mean");
                if(total<=0)total=rolls.Sum(x=>N(x.Value,"count.mean"));
                double n=total-rolls.Where(x=>new[]{"miss","parry","dodge","immune"}.Contains(x.Key.ToLowerInvariant())).Sum(x=>N(x.Value,"count.mean"));
                double crit=rolls.Where(x=>x.Key=="crit"||x.Key.StartsWith("crit (")).Sum(x=>N(x.Value,"count.mean"));
                string name=ActionName(a);
                Add("<div class='hit"+(a==hits[0]?" key":"")+"'><div class='drow'><button class='expand' aria-expanded='false'>"+name+"</button><span class='share'>"+Bar(100*pct/top)+Pct(pct)+"</span><b>"+Val(amount,2)+"</b><span>"+(total>0?Val(n,2):"—")+"</span><span>"+(total>0?Pct(100*crit/total,1):"—")+"</span></div>");
                Add("<div class='detail' hidden>"+Detail(a)+"</div></div>");
            }
            Add("</div><details><summary>查看施放次数与技能间隔</summary>");
            Table("动作|平均施放次数|平均间隔（秒）|平均用时（秒）|每分钟施放次数");
            foreach(var a in actions.Where(a=>N(a,"num_executes.mean")>0).OrderByDescending(a=>N(a,"num_executes.mean"))){
                double n=N(a,"num_executes.mean");
                Row(ActionName(a),Val(n,2),V(a,"total_intervals.mean",2),V(a,"total_execute_time.mean",2),Val(60*n/Math.Max(1,seconds),2));
            }
            End();Add("</details></section>");
        }

        void Buffs(){
            Section(3,"effects","增益与触发");
            Add("<p>覆盖率表示效果在战斗中生效的时间占比。次数和持续时间取多次模拟的平均值。</p>");
            Table("增益效果|覆盖率|触发次数|刷新次数|平均持续（秒）|平均间隔（秒）|溢出层数");
            foreach(var b in A(p,"buffs").OrderByDescending(b=>N(b,"uptime"))){
                double up=N(b,"uptime");
                Row(Name(b,"增益"),Pct(up)+Bar(up),V(b,"start_count",2),V(b,"refresh_count",2),V(b,"duration",2),V(b,"interval",2),V(b,"overflow_stacks",2));
            }
            End();
            var curves=A(p,"buffs").Where(x=>A(x,"stack_uptime.data").Length>1).ToArray();
            if(curves.Length>0){
                Add("<details><summary>各项增益的平均层数曲线</summary><p>每个时间点取仍在战斗的样本的平均层数，未生效时按零层计算。单层增益的平均层数为 0.5，表示该时刻约有一半样本获得了增益。</p>");
                foreach(var b in curves)Curve(F(b,"stack_uptime"),Name(b,"增益")," 层","#008675");
                Add("</details>");
            }
            if(A(p,"buffs_constant").Length>0)Add("<h3>常驻增益</h3><div class='tags'>"+String.Join("",A(p,"buffs_constant").Select(b=>"<span>"+Name(b,"增益")+"</span>"))+"</div>");
            if(A(p,"procs").Length>0){
                Add("<h3>特殊效果</h3>");Table("触发效果|平均次数|平均间隔（秒）");
                foreach(var q in A(p,"procs"))Row(Name(q,"效果"),V(q,"count",2),V(q,"interval",2));
                End();
            }
            Add("</section>");
        }
        void Resources(){
            Section(4,"resources","资源变化");
            var timelines=Dict(F(d,"resource_timelines"));
            var keys=timelines.Keys.Union(Dict(F(d,"resource_lost")).Keys).Union(Dict(F(d,"combat_end_resource")).Keys).ToList();
            Table("资源|上限|每场消耗|溢出量|战斗结束时剩余");
            foreach(string k in keys.Where(k=>k!="health_pct"))
                Row(Label(k,"资源"),V(d,"buffed_stats.resources."+k),V(d,"resource_lost."+k+".mean",2),V(d,"resource_overflowed."+k+".mean",2),V(d,"combat_end_resource."+k+".mean",2));
            End();
            foreach(var r in timelines)Curve(r.Value,r.Key=="health_pct"?"剩余生命比例":Label(r.Key,"资源")+"余量",r.Key=="health_pct"?"%":"","#00799a");
            if(A(p,"gains").Length>0){
                Add("<h3>资源获取</h3>");
                Table("来源|资源类型|平均次数|实际获得|溢出量|溢出比例");
                foreach(var x in A(p,"gains"))foreach(var g in Dict(x).Where(g=>g.Value is Map)){
                    double n=N(g.Value,"actual"),over=N(g.Value,"overflow");
                    Row(Name(x,"来源"),Label(g.Key,"资源"),V(g.Value,"count",2),Val(n,2),Val(over,2),n+over>0?Pct(100*over/(n+over)):"—");
                }
                End();
            }
            var costs=actions.Where(x=>F(x,"resource_gain")!=null).ToArray();
            if(costs.Length>0){
                Add("<details><summary>按技能查看资源消耗</summary>");Table("技能|资源类型|平均消耗量");
                foreach(var a in costs)foreach(var g in Dict(F(a,"resource_gain")).Where(g=>N(g.Value,"actual")>0))
                    Row(ActionName(a),Label(g.Key,"资源"),V(g.Value,"actual",2));
                End();Add("</details>");
            }
            Add("</section>");
        }
        string Target(string key){
            if(key==""||key=="none")return "—";
            if(key==S(p,"name"))return "自身";
            if(key=="Fluffy_Pillow")return "主目标";
            string n=Regex.Match(key,@"\d+$").Value;
            if(key.Contains("SmallAdd"))return "小怪 "+n;
            if(key.Contains("BigAdd"))return "大型怪 "+n;
            if(key.Contains("Boss"))return "首领 "+n;
            return "目标 "+n;
        }
        void Sequence(){
            Section(5,"sequence","施法顺序");
            Add("<p>以下是一场样本战斗的操作记录。时间从开战起算，资源和增益显示该动作发生时的状态。</p><input class='filter' type='search' aria-label='筛选技能或增益' placeholder='输入技能名或增益名筛选'><output id='match'></output>");
            Add("<div class='scroll sequence'><table><thead><tr><th>时间（秒）</th><th>动作</th><th>目标</th><th>资源余量</th><th>生效中的增益</th></tr></thead><tbody>");
            foreach(var x in A(d,"action_sequence")){
                string action=N(x,"wait")>0?"等待 "+V(x,"wait",2)+" 秒":Name(x);
                var buffs=A(x,"buffs").Select(b=>Name(b,"增益")+(N(b,"stacks")>1?" × "+V(b,"stacks"):"")).ToList();
                var res=Dict(F(x,"resources")).Select(a=>Label(a.Key,"资源")+" "+Val(Num(a.Value),a.Key=="chi"?0:1));
                Row(V(x,"time",3),action,Target(S(x,"target")),String.Join(" · ",res),buffs.Count==0?"—":"<details><summary>"+buffs.Count+" 项增益</summary>"+String.Join("、",buffs)+"</details>");
            }
            End();Add("</section>");
        }
        void Gear(){
            Section(6,"gear","属性与配装");
            var stats=F(d,"buffed_stats.stats");
            var attrs=Dict(F(d,"buffed_stats.attribute")).Where(x=>Num(x.Value)>0).Select(x=>Label(x.Key,"属性")+" "+Val(Num(x.Value))).ToList();
            foreach(var k in new[]{"attack_power","spell_power","armor"})if(N(stats,k)>0)attrs.Add(Label(k,"属性")+" "+V(stats,k));
            if(S(p,"role")=="tank")foreach(var k in new[]{"dodge","parry","block"})
                if(N(stats,k)>0)attrs.Add(Label(k,"防御属性")+" "+Pct(100*N(stats,k)));
            Add("<h3>增益生效后的属性</h3><div class='tags'><span>"+String.Join("</span><span>",attrs)+"</span></div>");
            Table("属性|等级|百分比");
            foreach(string k in new[]{"crit","haste","mastery","versatility","leech","avoidance","speed"}){
                if(F(stats,k+"_rating")==null&&F(stats,k+"_pct")==null)continue;
                Row(Label(k+"_rating","属性"),V(stats,k+"_rating"),Pct(N(stats,k+"_pct")*(k=="speed"?1:100)));
            }
            End();Add("<h3>穿戴装备</h3>");Table("部位|装备名称|物品等级|物品编号|属性","text gear");
            var gear=Dict(F(p,"gear"));
            var worn=ReportExtras.Worn(raw).GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>g.First());
            var active=new List<string>();
            foreach(string k in worn.Keys.Union(gear.Keys)){
                object item;
                if(gear.TryGetValue(k,out item)){
                    var id=Regex.Match(S(item,"encoded_item"),@"\bid=(\d+)").Groups[1].Value;
                    var values=Dict(item).Where(v=>v.Key!="ilevel"&&v.Key!="id"&&Num(v.Value)>0&&Lookup(v.Key)!="").Select(v=>Label(v.Key,"属性")+" "+Val(Num(v.Value)));
                    Row(Label(k,"装备"),Name(item,"物品"),V(item,"ilevel"),id,String.Join("、",values));
                }else{
                    var row=worn[k];
                    Row(Label(k,"装备"),Label("item_"+row.Id,"物品 "+row.Id),row.Level,row.Id,"未列出常驻属性");
                }
                if(!worn.ContainsKey(k)||!worn[k].ActiveUse)continue;
                var use=worn[k];
                int count=A(d,"action_sequence").Count(x=>S(x,"item_name")==use.Token||S(x,"name")=="use_item_"+use.Token);
                bool effect=actions.Any(a=>S(a,"item_id")==use.Id&&N(a,"num_executes.mean")>0);
                string state=count>0?"样本战斗中主动使用 "+count+" 次":effect?"记录到装备效果，样本中未确认主动使用":
                    "样本中未记录主动使用，请核对技能循环，收益可能被低估";
                active.Add(Label(k,"装备")+" · "+Label("item_"+use.Id,"物品 "+use.Id)+"　"+state);
            }
            End();
            if(active.Count>0)Add("<h3>主动装备使用情况</h3><p>"+String.Join("</p><p>",active)+"</p><p>施放次数取自一场样本战斗，无法代表所有模拟的平均次数。</p>");
            string other=ReportExtras.Render(raw,Lookup,TalentLabel);
            Add(other+"</section>");
        }
        void Statistics(){
            Section(7,"stats","统计与设置");
            Add("<p>误差表示平均每秒伤害的约 95% 置信区间半宽，用于衡量重复模拟的统计波动。它不包含游戏机制尚未验证带来的偏差。</p>");
            Table("统计项目|平均值|最低值|最高值|标准差");
            var totals=new Dictionary<string,string>{
                {"dps","每秒伤害"},{"prioritydps","主目标每秒伤害"},
                {F(d,"compound_dmg.mean")!=null?"compound_dmg":"dmg","总伤害"},
                {"fight_length","战斗时长（秒）"},{"waiting_time","等待时间（秒）"},{"executed_foreground_actions","主动操作次数"}
            };
            if(S(p,"role")=="tank"){
                // This revision's JSON writer stores cd.dmg_taken in the dtps field.
                if(S(report,"git_revision").StartsWith("32e64b42"))totals["dtps"]="每场承受伤害";
                totals["hps"]="每秒治疗量";
                totals["aps"]="每秒吸收量";
            }
            foreach(string k in totals.Keys){
                if(F(d,k+".mean")==null)continue;
                var item=F(d,k);
                Row(totals[k],V(item,"mean",2),V(item,"min",2),V(item,"max",2),V(item,"std_dev",2));
            }
            End();
            Table("模拟设置|数值");
            Row("每秒伤害的置信区间",Val(dps-error,2)+" 至 "+Val(dps+error,2));
            Row("设定模拟次数",Val(iterations));Row("有效样本数",V(d,"dps.count"));
            Row("处理线程",V(opt,"threads"));Row("战斗时长浮动","±"+Pct(N(opt,"vary_combat_length")*100,0));
            Row("模拟耗时",V(sim,"statistics.elapsed_time_seconds",2)+" 秒");Row("处理事件总数",V(sim,"statistics.total_events_processed"));
            Row("数据库版本",mode+" "+version);
            string hot=S(opt,"dbc."+S(opt,"dbc.version_used")+".hotfix_date");
            if(hot!="")Row("热修日期",E(hot));
            End();
            Add("<p>技能、增益、天赋和装备优先使用测试服 12.2.0.71509 简体中文客户端名称。括号中的触发来源、属性和伤害类型为本地统计说明。模拟器内部事件采用中文说明。</p>");
            if(fallback.Count>0)Add("<p>以下名称未匹配到唯一的客户端记录，采用本地译名："+E(String.Join("、",fallback.OrderBy(s=>s)))+"。</p>");
            if(example)Add("<p>本示例沿用此前报告的统计结果。等待时长和操作次数由原报告的等待比例、每分钟操作次数和平均战斗时长换算，存在舍入误差。</p>");
            if(unknown.Count>0)Add("<p>尚无译名的效果以编号或本报告内的序号标识。</p>");
            Add("</section>");
        }
        string Conditions(){
            var style=S(opt,"fight_style");
            return style=="DungeonSlice"?"地下城片段 · 360 秒":(N(opt,"desired_targets")<=1?"单目标":V(opt,"desired_targets")+" 目标")+" · "+Planner.FightName(style)+" · "+V(opt,"max_time")+" 秒";
        }
        string TextSummary(){
            var b=new StringBuilder();
            b.AppendLine("战斗模拟摘要").AppendLine(player+" · "+specialization+" · "+mode+" "+version);
            b.AppendLine(Conditions()+" · "+Val(iterations)+" 次模拟").AppendLine();
            b.AppendLine("平均每秒伤害　"+Val(dps,2)+"　统计误差 ±"+Val(error,2)+"（约 95% 置信区间半宽）");
            b.AppendLine("平均总伤害　"+Val(totalDamage)+"　平均战斗时长　"+Val(seconds,1)+" 秒").AppendLine();
            b.AppendLine("每秒伤害\t占比\t技能或效果");
            foreach(var a in hits){
                b.AppendLine(Val(Contribution(a),2)+"\t"+Pct(Share(a))+"\t"+ActionName(a));
            }
            b.AppendLine();
            foreach(var line in A(report,"logs").Select(m=>Explain(S(m,"message"))).Distinct())b.AppendLine("模拟说明　"+line);
            return WebUtility.HtmlDecode(b.ToString());
        }
        string Build(){
            string conditions=Conditions();
            Add("<!doctype html><html lang='zh-CN'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><meta http-equiv='Content-Security-Policy' content=\"default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; base-uri 'none'; form-action 'none'\"><title>"+specialization+" · "+mode+"战斗模拟报告</title><style>"+Resource("Report.css")+"</style></head><body>");
            Add("<header><div class='wrap'><div class='brand'><b>战斗模拟报告</b><span>"+mode+" · "+version+"</span><button id='print'>打印报告</button></div><div class='hero'><div><div class='eyebrow'>"+player+" · "+Label(S(p,"race"),"冒险者")+" · "+V(p,"level")+" 级</div><h1>"+specialization+"</h1><p>"+conditions+" · "+Val(iterations)+" 次模拟</p></div><div class='score'><small>平均每秒伤害</small><strong>"+Val(dps,2)+"</strong><span>统计误差 ±"+Val(error,2)+"（"+Pct(100*error/Math.Max(dps,.001),3)+"）</span></div></div></div></header>");
            Add("<nav><div class='wrap'><a href='#overview'>输出概览</a><a href='#damage'>技能伤害</a><a href='#effects'>增益与触发</a><a href='#resources'>资源变化</a><a href='#sequence'>施法顺序</a><a href='#gear'>属性与配装</a><a href='#stats'>统计与设置</a></div></nav><main class='wrap'>");
            Summary();Damage();Buffs();Resources();Sequence();Gear();Statistics();
            Add("<footer>本地战斗模拟 · "+mode+" "+version+"　<a href='#'>返回顶部</a></footer></main><script>"+Resource("Report.js")+"</script></body></html>");
            return h.ToString();
        }
        internal static string Render(object data,string native,int requested,bool example=false){
            return new ChineseReport(data,native,requested,example).Build();
        }
        static void WriteReport(string output,string chinese,Encoding encoding){
            string temp=output+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(temp,chinese,encoding);
            for(int attempt=0;;attempt++){
                try{
                    if(File.Exists(output))File.Replace(temp,output,null);
                    else File.Move(temp,output);
                    return;
                }catch(IOException){
                    if(attempt>=5||!File.Exists(temp))throw;
                }catch(UnauthorizedAccessException){
                    if(attempt>=5||!File.Exists(temp))throw;
                }
                System.Threading.Thread.Sleep(60*(attempt+1));
            }
        }
        internal static void Save(string dir,object data,string native,int requested){
            string output=Path.Combine(dir,"report.html"),text=Path.Combine(dir,"summary.txt");
            string backupDir=Path.Combine(dir,"原始数据");
            string backup=Path.Combine(backupDir,"report.html.bak"),textBackup=Path.Combine(backupDir,"summary.txt.bak");
            bool translated=native.StartsWith("<!doctype html><html lang='zh-CN'>",StringComparison.Ordinal);
            var result=new ChineseReport(data,native,requested,false);
            string chinese=translated?null:result.Build();
            Directory.CreateDirectory(backupDir);
            if(!translated&&!File.Exists(backup)) File.WriteAllText(backup,native,Utf8);
            if(File.Exists(text)&&!File.Exists(textBackup)) File.Copy(text,textBackup);
            WriteReport(text,result.TextSummary(),new UTF8Encoding(true));
            if(!translated) WriteReport(output,chinese,Utf8);
        }
        internal static bool ConvertExisting(string dir){
            var page=Path.Combine(dir,"report.html");
            string native=File.ReadAllText(page,Utf8);
            if(native.StartsWith("<!doctype html><html lang='zh-CN'>",StringComparison.Ordinal)){
                if(native.Contains("12.2.0.71509 简体中文客户端名称")&&File.Exists(Path.Combine(dir,"summary.txt")))return false;
                string original=Path.Combine(dir,"原始数据","report.html.bak");
                if(!File.Exists(original)||!File.Exists(Path.Combine(dir,"report.json")))return false;
                native=File.ReadAllText(original,Utf8);
            }
            var js=new JavaScriptSerializer{MaxJsonLength=67108864};
            var summary=js.Deserialize<RunResult>(File.ReadAllText(Path.Combine(dir,"result.json"),Utf8));
            var doc=js.DeserializeObject(File.ReadAllText(Path.Combine(dir,"report.json"),Utf8));
            Save(dir,doc,native,summary.Iterations);
            return true;
        }
    }
}
