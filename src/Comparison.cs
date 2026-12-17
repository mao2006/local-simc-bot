using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;
namespace SimCBot {
    internal static class Comparison {
        static string E(string s){return WebUtility.HtmlEncode(s??"");}
        static string Num(double n,string fmt="N1"){return n.ToString(fmt,CultureInfo.InvariantCulture);}
        static string Talent(RunResult r){
            // Planner separates changes with a spaced full-width plus. Keep other pluses in the name.
            return Regex.Match(r.Label??"", @"(?:^|\s+＋\s+)天赋\s*·\s*(.+?)(?=\s+＋\s+|$)").Groups[1].Value.Trim();
        }
        static Dictionary<string,string> Items(RunResult r){
            var file=Path.Combine(r.DirectoryPath,"profile.simc");
            return File.Exists(file)?Planner.EquippedNames(File.ReadAllText(file)):new Dictionary<string,string>();
        }
        internal static string Write(List<RunResult> batch){
            var baseline=batch.FirstOrDefault(x=>x.Label=="当前配置");
            if(baseline==null||batch.Count<2)throw new InvalidOperationException("缺少当前配置或有效的比较结果。");
            var list=batch.OrderByDescending(x=>x.Dps).ToList();
            var top=list[0];
            var talents=list.Select(Talent).Distinct().OrderBy(t=>t.Length==0?0:1).ToList();
            bool showPair=list.Any(r=>Regex.IsMatch(r.Label??"","饰品[一二] · "));
            var root=Path.GetDirectoryName(baseline.DirectoryPath);
            var b=new StringBuilder();
            b.Append(@"<!doctype html><html lang='zh-CN'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>
<meta http-equiv='Content-Security-Policy' content=""default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'"">
<title>方案比较 · 本地模拟报告</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#10151e;color:#e5edf8;font:15px/1.6 'Microsoft YaHei UI',sans-serif;font-variant-numeric:tabular-nums}main{max-width:1280px;margin:auto;padding:38px 4% 72px}h1{font-size:30px;margin:6px 0 0}h2{font-size:19px;margin:0}p,small,th{color:#aabed2}small{display:block;font-size:13px}a,.up,strong{color:#78e7c7}a{text-decoration:none}a:hover{text-decoration:underline}.down{color:#f5ae98}
header{display:grid;grid-template-columns:repeat(3,1fr);gap:14px;margin:26px 0 12px}article,section{background:#192231;border:1px solid #2d3b4e;border-radius:12px;padding:19px 22px}article:nth-child(2){background:#173439;border-color:#295955}strong{font-size:30px;display:block;margin:4px 0}section{margin-top:22px;padding:0;overflow:auto}aside{display:flex;align-items:center;gap:12px;flex-wrap:wrap;margin:18px}input,button{background:#101823;border:1px solid #394d60;border-radius:7px;color:inherit;padding:9px 13px;font:inherit}input{flex:1;min-width:190px}button{cursor:pointer}button:hover{border-color:#78e7c7}table{width:100%;border-collapse:collapse;font-size:14px}th,td{border-top:1px solid #2d3b4e;text-align:right;padding:12px;white-space:nowrap}th{background:#202c3b}td:nth-child(2),th:nth-child(2){text-align:left;white-space:normal;min-width:280px}td:first-child{color:#90a6c2}tr:hover,.ref{background:#20323f}i{display:block;height:4px;border-radius:4px;margin:4px 0;background:#599fa0}footer{margin-top:18px;color:#99aec7}label{cursor:pointer}
[hidden]{display:none!important}article{min-width:0}article p{margin:8px 0 0;color:#d9e7f2}article p,td:nth-child(2){overflow-wrap:anywhere}
.tools{display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap}
select{max-width:100%;background:#101823;color:inherit;border:1px solid #394d60;border-radius:7px;padding:10px;font:inherit;cursor:pointer}
button:disabled{color:#93acbf;cursor:default;border-color:transparent;background:transparent}
button:focus-visible,select:focus-visible,input:focus-visible,a:focus-visible{outline:2px solid #78e7c7;outline-offset:3px}
td button{font-size:13px;padding:5px 9px}td a:after{content:' ↗'}tr.ref td:first-child{box-shadow:inset 3px 0 #78e7c7}
#empty{text-align:center;padding:24px}#plus{min-width:auto;accent-color:#78e7c7}#n{font-weight:normal}
@media screen and (max-width:850px){
  header{grid-template-columns:1fr;gap:8px;margin:12px 0}main{padding:18px 3% 30px}h1{font-size:24px}
  article{padding:10px 15px}strong{font-size:24px}aside{margin:12px;gap:8px}#q{flex-basis:100%}#talent{flex:1}
  table,tbody{display:block}thead{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%)}
  tbody tr{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:7px 4px;border-top:1px solid #36465c;padding:12px}
  td,td:nth-child(2){min-width:0;padding:0;border:0;text-align:left;white-space:normal;overflow-wrap:anywhere}
  td:first-child{grid-row:1;grid-column:1 / 3;align-self:center}td:first-child:before{content:'本批排名　'}
  tr.ref td:first-child{box-shadow:none}tr.ref{box-shadow:inset 3px 0 #78e7c7}
  td:nth-child(2){grid-column:1 / -1}td:last-child{grid-row:1;grid-column:3;text-align:right}td:nth-child(7){grid-column:2 / -1}
  td[data-col]:before{content:attr(data-col);display:block;font-size:12px;color:#aabed2}
}
@media print{body,main,article,section,td,th,tr,small,strong,a,p,footer,.up,.down{background:white!important;color:black!important;font-size:10pt}
  aside,button,th:last-child,td:last-child,i{display:none}main,article,td,th{padding:4px}section{overflow:visible}tr{break-inside:avoid}
  td:nth-child(2),th:nth-child(2){min-width:80px}tr.ref{font-weight:bold}td,th{border-color:#bbb}article,section{border-color:#bbb!important}}
</style></head><body><main><small>本地模拟报告　 / 　"+E(Planner.ToolName(baseline.Tool))+"</small><h1>"+E(baseline.Spec)+" · 方案比较</h1><p>");
            b.Append(E(ChineseReport.Player(baseline.Player))+"　·　"+ChineseReport.Mode(baseline.Mode)+" "+E(baseline.Version)+"　·　"+E(Planner.FightName(baseline.Style))+"　·　"+
                (baseline.Style=="DungeonSlice"?"":baseline.Targets+" 个目标　·　")+baseline.Seconds+" 秒　·　每组 "+Num(baseline.Iterations,"N0")+" 次模拟</p>");
            double delta=top.Dps-baseline.Dps;
            bool overlap=100*delta<=baseline.Dps*baseline.ErrorPct+top.Dps*top.ErrorPct;
            b.Append("<header><article><small>基准每秒伤害</small><strong id='baseDps'>"+Num(baseline.Dps)+"</strong><small id='baseError'>误差 ±"+Num(baseline.ErrorPct,"F2")+"%</small><p id='baseName'>当前配置</p></article>"+
                "<article><small id='bestCaption'>本批最高每秒伤害</small><strong id='bestDps'>"+Num(top.Dps)+"</strong><small id='bestError'>误差 ±"+Num(top.ErrorPct,"F2")+"%</small><p id='bestName'>"+E(top.Label)+"</p></article>"+
                "<article><small>最高方案相对基准</small><strong id='gain'>"+(baseline.Dps<=0?"—":Num(delta/baseline.Dps,"+0.00%;-0.00%;0.00%"))+"</strong><small id='difference'>每秒伤害差 "+Num(delta,"+#,0.0;-#,0.0;0.0")+"</small><p id='confidence'>"+
                (top==baseline?"基准方案排名第一":overlap?"置信区间重叠，建议增加模拟次数":"高于基准，置信区间分离")+"</p></article></header>");
            if(list.Any(r=>!String.IsNullOrEmpty(r.Warning)))b.Append("<p>部分效果尚待内核验证，请查看各方案报告的统计与设置。</p>");
            b.Append(@"<div class='tools'><small id='n' role='status'></small><button id='reset' disabled>恢复当前配置为基准</button></div>
<section><aside><h2>全部方案</h2><input id='q' type='search' placeholder='筛选装备、天赋或方案名称' aria-label='筛选方案'>");
            if(talents.Count>1){
                b.Append("<select id='talent' aria-label='按天赋筛选'><option value=''>全部天赋</option>");
                for(int t=0;t<talents.Count;t++)
                    b.Append("<option value='"+t+"'>"+(talents[t]==""?"当前天赋":E(talents[t]))+"</option>");
                b.Append("</select>");
            }
            b.Append(@"<label><input id='plus' type='checkbox'> 只看提升</label><button onclick='print()'>打印报告</button></aside><table><thead><tr><th>排名</th><th>方案"+(showPair?"与实际饰品":"")+"</th><th>每秒伤害</th><th>相对基准</th><th>变化比例</th><th>统计误差</th><th>置信区间</th><th>对比操作</th></tr></thead><tbody>");
            int i=0;
            foreach(var r in list){
                var change=r.Dps-baseline.Dps;
                bool refRow=r==baseline;
                string path=Uri.EscapeDataString(Path.GetFileName(r.DirectoryPath))+"/report.html";
                b.Append("<tr data-dps='"+Num(r.Dps,"R")+"' data-error='"+Num(r.ErrorPct,"R")+"' data-talent='"+talents.IndexOf(Talent(r))+"'"+(refRow?" class='ref'":"")+"><td>"+(++i)+"</td><td><a href='"+E(path)+"'>"+E(r.Label)+"</a>");
                if(showPair){
                    var gear=Items(r);
                    b.Append("<small>"+E(String.Join("　＋　",new[]{"trinket1","trinket2"}.Where(gear.ContainsKey).Select(k=>gear[k])))+"</small>");
                }
                string color=change>0?"up":change<0?"down":"";
                string signal=refRow?"对比基准":100*Math.Abs(change)<=r.ErrorPct*r.Dps+baseline.ErrorPct*baseline.Dps?"区间重叠":change>0?"高于基准":"低于基准";
                b.Append("</td><td data-col='每秒伤害'>"+Num(r.Dps)+"<i style='width:"+Num(100*r.Dps/Math.Max(top.Dps,1),"F2")+"%'></i></td><td data-col='相对基准' class='"+color+"'>"+(refRow?"—":Num(change,"+#,0.0;-#,0.0;0.0"))+
                    "</td><td data-col='变化比例' class='"+color+"'>"+(refRow||baseline.Dps<=0?"—":Num(change/baseline.Dps,"+0.00%;-0.00%;0.00%"))+"</td><td data-col='统计误差'>±"+Num(r.ErrorPct,"F2")+"%</td><td data-col='置信区间'>"+signal+
                    "</td><td><button aria-label='将第 "+i+" 名设为基准'"+(refRow?" disabled>已选基准":">设为基准")+"</button></td></tr>");
            }
            b.Append(@"</tbody></table><p id='empty' hidden>没有符合条件的方案，请调整筛选条件。</p></section>
<footer>点击方案名称查看完整报告。排名按全批成功完成的方案计算。统计误差为约 95% 置信区间的半宽。“只看提升”按每秒伤害均值筛选，置信区间重叠时建议增加模拟次数复核。</footer></main>
<script>
const byId=id=>document.getElementById(id);
const q=byId('q'), plus=byId('plus'), talent=byId('talent'), reset=byId('reset');
const rows=[...document.querySelectorAll('tbody tr')].map(tr=>({
  tr, dps:+tr.dataset.dps, error:+tr.dataset.error,
  name:tr.querySelector('a').textContent, search:tr.cells[1].textContent.toLowerCase(),
  button:tr.querySelector('button')
}));
const original=rows.find(r=>r.tr.className==='ref');
let base=original;
const number=new Intl.NumberFormat('zh-CN',{minimumFractionDigits:1,maximumFractionDigits:1});
const signed=value=>(value>0?'+':'')+number.format(value);
const percent=change=>base.dps>0?(change>0?'+':'')+(100*change/base.dps).toFixed(2)+'%':'—';
const color=change=>change>0?'up':change<0?'down':'';
const overlap=r=>100*Math.abs(r.dps-base.dps)<=r.dps*r.error+base.dps*base.error;
function summary(prefix,r){
  byId(prefix+'Name').textContent=r?r.name:'';
  byId(prefix+'Dps').textContent=r?number.format(r.dps):'—';
  byId(prefix+'Error').textContent=r?'误差 ±'+r.error.toFixed(2)+'%':'';
}
function filter(){
  const term=q.value.trim().toLowerCase(), pick=talent?talent.value:'';
  const visible=rows.filter(r=>{
    r.tr.hidden=(plus.checked&&r.dps<=base.dps)||(pick!==''&&r.tr.dataset.talent!==pick)||!r.search.includes(term);
    return !r.tr.hidden;
  });
  const best=visible[0], change=best?best.dps-base.dps:0;
  byId('empty').hidden=!!best;
  byId('n').textContent='显示 '+visible.length+' / '+rows.length+' 组　·　基准为第 '+base.tr.cells[0].textContent+' 名'+
    (pick!==''?'　·　'+talent.selectedOptions[0].textContent:'')+(plus.checked?'　·　只看提升':'');
  byId('bestCaption').textContent=(term||pick!==''||plus.checked?'筛选后':'本批')+'最高每秒伤害';
  summary('best',best);
  byId('gain').textContent=best?percent(change):'—';
  byId('gain').className=color(change);
  byId('difference').textContent=best?'每秒伤害差 '+signed(change):'';
  byId('confidence').textContent=!best?'没有符合条件的方案':best===base?'基准为显示方案中最高值':
    overlap(best)?'置信区间重叠，建议增加模拟次数':(change>0?'高于':'低于')+'基准，置信区间分离';
}
function compare(next){
  base=next;
  summary('base',base);
  reset.disabled=base===original;
  for(const r of rows){
    const active=r===base, change=r.dps-base.dps, cells=r.tr.cells;
    r.tr.className=active?'ref':'';
    r.button.disabled=active;
    r.button.textContent=active?'已选基准':'设为基准';
    cells[3].className=cells[4].className=color(change);
    cells[3].textContent=active?'—':signed(change);
    cells[4].textContent=active?'—':percent(change);
    cells[6].textContent=active?'对比基准':overlap(r)?'区间重叠':change>0?'高于基准':'低于基准';
    cells[6].className=active||overlap(r)?'':color(change);
  }
  filter();
}
for(const r of rows) r.button.onclick=()=>compare(r);
reset.onclick=()=>compare(original);
q.oninput=plus.onchange=filter;
if(talent) talent.onchange=filter;
compare(original);
</script></body></html>");
            if(!Regex.IsMatch(baseline.Batch??"",@"\A[a-f0-9]{32}\z"))throw new InvalidDataException("记录缺少有效的批次编号。");
            string output=Path.Combine(root,"方案比较-"+baseline.Batch+".html");
            File.WriteAllText(output,b.ToString(),new UTF8Encoding(false));
            return output;
        }
    }
}
