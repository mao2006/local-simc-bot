// Run with Node against the reports in a disposable DesktopTest folder.
const assert=require('node:assert/strict'), fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const root=process.argv[2];
const read=file=>fs.readFileSync(file,'utf8').replace(/^\uFEFF/,'');
const compareOnly=process.argv.includes('--comparison-only');
const reports=compareOnly?[]:fs.readdirSync(root).filter(d=>fs.existsSync(path.join(root,d,'result.json'))).sort().slice(-2);
if(!compareOnly)assert.equal(reports.length,2);
for(const id of reports){
  const readFile=file=>read(path.join(root,id,file));
  const html=readFile('report.html'), summary=readFile('summary.txt'), p=JSON.parse(readFile('report.json')).sim.players[0];
  const attacks=p.stats.flatMap(function add(x){return [x,...(x.children||[]).flatMap(add)]}).filter(x=>x.type==='damage'&&x.portion_aps?.mean>0).sort((a,b)=>b.portion_amount-a.portion_amount);
  const hits=[...html.matchAll(/<button class='expand' aria-expanded='false'>([^<]+)<\/button>.*?<\/div>([\d.]+)%<\/span><b>([\d.,]+)<\/b>/g)];
  assert.equal(attacks.length,hits.length);
  for(const [i,[,name,share,dps]] of hits.entries()){
    assert.ok(Math.abs(+share-100*attacks[i].portion_amount)<=.0051);
    assert.ok(Math.abs(+dps.replaceAll(',','')-(attacks[i].portion_apse??attacks[i].portion_aps).mean)<=.0051);
    assert.ok(summary.includes(dps+'\t'+share+'%\t'+name));
  }
  const linkIds=[...html.matchAll(/<a href='#([a-z]+)'/g)].map(m=>m[1]);
  assert.equal(linkIds.length,7);
  assert.deepEqual(linkIds,[...html.matchAll(/<section id='([a-z]+)'/g)].map(m=>m[1]));
  const rows=[...html.split("<div class='scroll sequence'>")[1].split('</tbody>')[0].matchAll(/<tr><td>(.*?)<\/td><\/tr>/g)].map(m=>({textContent:m[1].replace(/<[^>]+>/g,'')}));
  assert.equal(rows.length,p.collected_data.action_sequence.length);
  // Exercise the standalone script against a small in-memory DOM fixture.
  function control(extra={}){return Object.assign({addEventListener(key,fn){this[key]=fn},setAttribute(key,v){this[key]=v}},extra)}
  const detail={hidden:true}, button=control({closest:()=>({querySelector:()=>detail})}),output={textContent:'峰值'}, guide=control();
  const points=html.match(/data-points='([^']+)'/)[1];
  const chart=control({parentNode:{querySelector:()=>output},querySelector:()=>guide,dataset:{points,unit:''},getBoundingClientRect:()=>({left:0,width:1100})});
  const filter=control({value:''}), match={}, scroll={}, controls={'.filter':filter,'.sequence':scroll,match,print:control()};
  const groups={'.expand':[button],'.chart svg':[chart],'.sequence tbody tr':rows,'nav a':[],'section[id]':[]};
  const document={querySelector:s=>controls[s],querySelectorAll:s=>groups[s],getElementById:s=>controls[s],documentElement:{scrollHeight:3000}};
  vm.runInNewContext(html.match(/<script>([\s\S]+?)<\/script>/)[1],{document,window:control(),innerHeight:900,scrollY:0},{timeout:2000});
  assert.equal(match.textContent,'共 '+rows.length+' 条记录');
  filter.value='怒雷破';filter.input();let selected=rows.filter(r=>!r.hidden);
  assert.ok(selected.length>0&&selected.length<rows.length&&selected.every(r=>r.textContent.includes('怒雷破')));
  filter.value='';filter.input();assert.ok(rows.every(r=>!r.hidden));
  button.click();assert.equal(detail.hidden,false);button.click();assert.equal(detail.hidden,true);
  chart.pointermove({clientX:72});assert.match(output.textContent,/^第 0 秒/);assert.equal(guide.visibility,'visible');
  chart.pointerleave();assert.equal(output.textContent,'峰值');assert.equal(guide.visibility,'hidden');
  console.log('OK',attacks.length,'attacks,',rows.length,'rows,',selected.length,'matches');
}

// Use the original simulation values to check the in-page calculations after each switch.
const files=fs.readdirSync(root).filter(f=>/^方案比较-[a-f0-9]{32}\.html$/.test(f));
assert.ok(files.length,'missing batch comparison');
const decode=s=>s.replace(/&(#\d+|amp|lt|gt|quot);/g,(_,v)=>v[0]==='#'?String.fromCodePoint(+v.slice(1)):{amp:'&',lt:'<',gt:'>',quot:'"'}[v]);
for(const file of files){
  const html=read(path.join(root,file));
  assert.match(html,/@media print/);
  assert.match(html,/default-src 'none'/);
  const controls=Object.fromEntries([...html.matchAll(/ id='(\w+)'/g)].map(([,id])=>[id,{value:'',checked:false}]));
  const {q,plus,reset,talent}=controls;
  const options=[...html.matchAll(/<option value='(\d*)'>(.*?)<\/option>/g)].map(([,value,name])=>({value,textContent:decode(name)}));
  const rows=[...html.matchAll(/<tr data-dps='([^']+)' data-error='([^']+)' data-talent='(\d+)'([^>]*)>(.*?)<\/tr>/gs)].map(([,dps,error,t,attr,body])=>{
    const [,href,label]=body.match(/<a href='([^']+)'>(.*?)<\/a>/s);
    assert.match(href,/^[^/:\\]+\/report\.html$/);
    const dir=decodeURIComponent(href.split('/')[0]);
    assert.ok(fs.existsSync(path.join(root,dir,'report.html')));
    const source=JSON.parse(read(path.join(root,dir,'result.json')));
    assert.equal(file,'方案比较-'+source.Batch+'.html');
    assert.equal(+dps,source.Dps);
    assert.equal(+error,source.ErrorPct);
    assert.equal(decode(label),source.Label);
    const name=source.Label.split('  ＋  ').find(part=>part.startsWith('天赋 · '))?.slice(5).trim()||'当前天赋';
    const cells=[...body.matchAll(/<td[^>]*>(.*?)<\/td>/gs)].map(([,s])=>({textContent:decode(s.replace(/<[^>]*>/g,''))}));
    assert.equal(cells.length,8);
    assert.match(body,/<button /);
    const button={},link={textContent:source.Label};
    return {source,name,cells,button,dataset:{dps,error,talent:t},className:attr.includes("class='ref'")?'ref':'',
      querySelector:s=>({a:link,button})[s]};
  });
  assert.ok(rows.length>=2);
  const original=rows.find(r=>r.source.Label==='当前配置');
  const document={getElementById:id=>controls[id],querySelectorAll:s=>s==='tbody tr'?rows:[]};
  vm.runInNewContext(html.match(/<script>([\s\S]+?)<\/script>/)[1],{document},{timeout:2000});
  const numeric=s=>Number(s.replace(/[,%]/g,''));
  const visible=()=>rows.filter(r=>!r.hidden);
  function verify(base){
    assert.equal(reset.disabled,base===original);
    assert.equal(controls.baseName.textContent,base.source.Label);
    assert.ok(Math.abs(numeric(controls.baseDps.textContent)-base.source.Dps)<=.050001);
    const best=visible()[0];
    assert.equal(controls.empty.hidden,!!best);
    assert.ok(controls.n.textContent.startsWith('显示 '+visible().length+' / '+rows.length+' 组'));
    assert.equal(controls.bestName.textContent,best?.source.Label||'');
    if(best){
      assert.ok(Math.abs(numeric(controls.bestDps.textContent)-best.source.Dps)<=.050001);
      if(base.source.Dps>0)assert.ok(Math.abs(numeric(controls.gain.textContent)-100*(best.source.Dps/base.source.Dps-1))<=.005001);
    }else assert.equal(controls.gain.textContent,'—');
    for(const r of rows){
      const {cells,source}=r, delta=source.Dps-base.source.Dps;
      assert.equal(r.className==='ref',r===base);
      assert.equal(r.button.disabled,r===base);
      if(r===base){
        assert.deepEqual([cells[3].textContent,cells[4].textContent,cells[6].textContent],['—','—','对比基准']);
        continue;
      }
      const sign=delta>0?'up':delta<0?'down':'';
      assert.equal(cells[3].className,sign);
      assert.equal(cells[4].className,sign);
      assert.ok(Math.abs(numeric(cells[3].textContent)-delta)<=.050001);
      if(base.source.Dps>0)assert.ok(Math.abs(numeric(cells[4].textContent)-100*delta/base.source.Dps)<=.005001);
      else assert.equal(cells[4].textContent,'—');
      const half=r=>r.source.ErrorPct*r.source.Dps/100;
      assert.equal(cells[6].textContent,Math.abs(delta)<=half(r)+half(base)?'区间重叠':delta>0?'高于基准':'低于基准');
    }
  }
  verify(original);
  for(const r of rows){r.button.onclick(); verify(r)}
  plus.checked=true;plus.onchange();
  assert.deepEqual(visible(),rows.filter(r=>r.source.Dps>rows.at(-1).source.Dps));
  rows[0].button.onclick();verify(rows[0]);assert.equal(visible().length,0);
  reset.onclick();verify(original);
  assert.deepEqual(visible(),rows.filter(r=>r.source.Dps>original.source.Dps));
  plus.checked=false;plus.onchange();
  q.value='当前配置';q.oninput();assert.ok(visible().includes(original)&&visible().every(r=>r.cells[1].textContent.includes(q.value)));
  q.value='';q.oninput();
  const names=new Set(rows.map(r=>r.name));
  assert.equal(!!talent,names.size>1);
  if(talent){
    assert.deepEqual(new Set(options.slice(1).map(o=>o.textContent)),names);
    rows[0].button.onclick();
    for(const o of options.slice(1)){
      talent.value=o.value;talent.selectedOptions=[o];talent.onchange();
      assert.deepEqual(visible(),rows.filter(r=>r.name===o.textContent));
      verify(rows[0]);
      q.value='当前配置';q.oninput();assert.equal(visible().includes(original),original.name===o.textContent);
      q.value='';q.oninput();
    }
    talent.value='';talent.onchange();reset.onclick();verify(original);
  }
  console.log('OK comparison',rows.length,'baselines,',names.size,'talent groups');
}
