'use strict';
const all = selector=>Array.from(document.querySelectorAll(selector));
document.getElementById('print').addEventListener('click',()=>window.print());
all('.expand').forEach(button=>button.addEventListener('click',()=>{
  let panel=button.closest('.hit').querySelector('.detail');
  panel.hidden=!panel.hidden;
  button.setAttribute('aria-expanded',String(!panel.hidden));
}));
all('.chart svg').forEach(svg=>{
  const out=svg.parentNode.querySelector('output'), base=out.textContent, guide=svg.querySelector('.cursor');
  const data=svg.dataset.points.split(',').map(Number);
  svg.addEventListener('pointermove',ev=>{
    const rect=svg.getBoundingClientRect();
    const k=Math.min(1,Math.max(0,((ev.clientX-rect.left)*1100/rect.width-72)/1000));
    const i=Math.round((data.length-1)*k);
    guide.setAttribute('d','M'+(72+1000*i/(data.length-1))+' 22V182');
    guide.setAttribute('visibility','visible');
    out.textContent='第 '+i+' 秒　'+data[i].toLocaleString('zh-CN',{maximumFractionDigits:2})+svg.dataset.unit;
  });
  svg.addEventListener('pointerleave',()=>{out.textContent=base;guide.setAttribute('visibility','hidden')});
});
const input=document.querySelector('.filter'), lines=all('.sequence tbody tr');
function search(){
  let match=0;
  lines.forEach(row=>{row.hidden=!row.textContent.includes(input.value.trim());if(!row.hidden) match++});
  document.getElementById('match').textContent='共 '+match+' 条记录';
  document.querySelector('.sequence').scrollTop=0;
}
input.addEventListener('input',search);
search();
const tabs=all('nav a'),sections=all('section[id]');
function highlight(){
  let i=0;
  sections.forEach((s,j)=>{if(s.getBoundingClientRect().top<=102)i=j});
  if(innerHeight+scrollY>=document.documentElement.scrollHeight-4)i=tabs.length-1;
  tabs.forEach((t,j)=>t.classList.toggle('active',i===j));
}
window.addEventListener('scroll',highlight,{passive:true});highlight();
