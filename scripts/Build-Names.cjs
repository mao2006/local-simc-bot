// Use Node 20+, exported zhCN client DB2 tables and unmodified SimC generated data.
// node scripts/Build-Names.cjs <DB2 CSV directory> <engine/dbc/generated> [output]
// CSV filenames: Spell-zhCN-12.2.0.71509.csv, ItemSparse-..., TraitSubTree-..., CurrencyTypes-...
'use strict';
const fs=require('node:fs'),path=require('node:path');
const [csvDir,src,out='src/Client.zh.tsv']=process.argv.slice(2);
const build='12.2.0.71509';
const text=p=>fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'');
function read(name,idField,nameField,accept) {
 const file=path.join(csvDir,name+'-zhCN-'+build+'.csv');
 const s=text(file);
 const result=new Map();
 let pos=0, row=[],id=-1,field=-1;
 // DB2 CSV fields can contain line breaks and escaped double quotes.
 const re=/(?:"((?:[^"]|"")*)"|([^,"\r\n]*))(,|\r?\n|$)/y;
 while(pos<s.length) {
  re.lastIndex=pos;const match=re.exec(s);
  if(!match||pos===re.lastIndex)throw Error('Invalid CSV at '+pos+' in '+file);
  pos=re.lastIndex;
  row.push(match[1]===undefined?match[2]:match[1].replace(/""/g,'"'));
  if(match[3]===',')continue;
  if(id<0){
   id=row.indexOf(idField);field=row.indexOf(nameField);
   if(id<0||field<0)throw Error('Missing columns in '+file);
  } else if(accept(row[id])){
   const value=(row[field]||'').replace(/\|A:[^|]*\|a/g,'').trim();
   if(/[\u3400-\u9fff]/.test(value)&&!/[a-zA-Z<>\t\r\n$|]/.test(value))result.set(row[id],value);
  }
  row=[];
 }
 return result;
}
const file=n=>text(path.join(src,n+'_ptr.inc'));
const ids=n=>new Map([...file(n).matchAll(/^  \{ "((?:[^"\\]|\\.)*)", *(\d+),/gm)].map(x=>[x[2],x[1]]));
const spells=ids('sc_spell_data'),items=ids('item_data'),traits=file('trait_data');
if(!traits.split('\n')[0].includes(build)||spells.size<30000||items.size<100000)throw Error('Check SimC data version');
const tokens=name=>[...new Set([name,name.replace(/['’]/g,''),name.replace(/['’\-]/g,'')].map(x=>x.toLowerCase().replace(/[^a-z0-9]+/g,'_').replace(/^_|_$/g,'')))].filter(Boolean);
const names=new Map(), conflicts=new Set();
function put(k,v){
 if(!v||conflicts.has(k))return;
 if(names.has(k)&&names.get(k)!==v){names.delete(k);conflicts.add(k);return;}
 names.set(k,v);
}
const nodes=[...traits.matchAll(/^  \{ ([1236]),\s+(\d+),\s+(\d+),(?:\s+[-\d]+,){4}\s+(\d+),(?:\s+[-\d]+,){5}\s+"([^"]+)", \{([^}]+)\}/gm)];
const traitIds=new Set(nodes.map(x=>x[4]));
const spellsCN=read('Spell','ID','Name_lang',id=>spells.has(id)||traitIds.has(id));
const extras=new Set('232875 274476 268552 280562'.split(' '));
const itemsCN=read('ItemSparse','ID','Display_lang',id=>items.has(id)||extras.has(id));
const currencies=read('CurrencyTypes','ID','Name_lang',()=>true);
const heroes=read('TraitSubTree','ID','Name_lang',()=>true);
for(const [id,n] of spellsCN){
 put('spell_'+id,n);
 if(spells.has(id))for(const k of tokens(spells.get(id)))put('effect_'+k,n);
}
for (const [,tree,cls,node,id,eng,specs] of nodes) {
 const n=spellsCN.get(id);
 for(const k of tokens(eng)){
  put('talent_'+k,n);put('talent_'+cls+'_'+k,n);
  for(const spec of specs.split(',').map(x=>+x).filter(Boolean))put('spec_'+spec+'_'+k,n);
 }
}
for(const [,id,eng] of traits.matchAll(/^  \{ (\d+), "([^"]+)", \d+ \}/gm))
 for(const k of tokens(eng))put('tree_'+k,heroes.get(id));
for(const [id,n] of itemsCN)put('item_'+id,n);
for(const [id,n] of currencies)put('currency_'+id,n);
if(nodes.length<3200||!names.has('tree_shado_pan')||!names.has('talent_10_fists_of_fury')&&!names.has('talent_10_rising_sun_kick'))throw Error('Unexpected shape of talent data');
fs.writeFileSync(out,[...names.keys()].sort().map(k=>k+'\t'+names.get(k)+'\n').join(''));
console.log({spells:spells.size,spellNames:spellsCN.size,items:itemsCN.size,currencies:currencies.size,trees:heroes.size,traitRows:nodes.length,traitsNamed:nodes.filter(x=>spellsCN.has(x[4])).length,unambiguousKeys:names.size});
