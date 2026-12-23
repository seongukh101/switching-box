
(()=>{
'use strict';
const num=Number.isFinite;
function model(s,prior,actions){
 const ages=new Map(),old=new Map((prior?.rows||[]).map(x=>[x.pid+':'+x.birth,x]));
 const span=s.ts-(prior?.ts??0);
 for(const a of actions||[]){
  if(!a.detail?.key||!num(a.ts)||a.ts>s.ts||s.ts-a.ts>Math.max(30000,(a.detail.seconds||6)*1000+2500)||!['applied','restored'].includes(a.kind))continue;
  for(const k of a.detail.keys?.length?a.detail.keys:[a.detail.key.split(':').slice(-2).join(':')]){const prev=ages.get(k);
  if(!prev||a.ts>prev.ts||(a.ts===prev.ts&&a.kind==='restored'))ages.set(k,a);}
 }
 return (s.rows||[]).map(r=>{
  const id=r.pid+':'+r.birth, before=old.get(id), a=ages.get(id);
  const cpu=span>=1000&&span<=12000&&s.cores>0&&before&&num(r.cpuMs)&&num(before.cpuMs)&&r.cpuMs>=before.cpuMs?Math.min(100,(r.cpuMs-before.cpuMs)*100/(span*s.cores)):null;
  let state=null;
  if(a?.kind==='applied'&&s.ts-a.ts<=(a.detail.seconds||6)*1000+2500&&r.priority==='BelowNormal')state='optimizing';
  if(a?.kind==='restored'&&r.priority==='Normal'&&a.detail.reason!=='priority-changed-externally'&&a.detail.reason!=='target-ended')state='restored';
  return {...r,id,cpu,front:s.front>0?s.front===r.pid:null,state,action:state?a:null};
 });
}
if(typeof module!=='undefined')module.exports={model};
if(typeof document==='undefined')return;
const q=id=>document.getElementById(id),root=q('sbProcessRows'),night=q('sbR7');
if(!root)return;
const e=(tag,v,c)=>{const x=document.createElement(tag);x.textContent=v??'';if(c)x.className=c;return x;};
const pct=v=>num(v)?v.toFixed(1)+'%':'—',mb=v=>num(v)?(v>=1073741824?(v/1073741824).toFixed(1)+' GB':Math.round(v/1048576)+' MB'):'—';
const time=t=>new Date(t).toLocaleTimeString('ko-KR',{hour:'2-digit',minute:'2-digit',second:'2-digit',hour12:false});
const labels={optimizing:'최적화 중',restored:'원복 완료'};
let snapshot=null,current=[],expanded=null,all=false;
const icons=new Map(), iconAttempts=new Map();
const imgPayload=v=>typeof v==='string'&&v.length<=6700&&/^iVBORw0KGgo[A-Za-z0-9+/]+={0,2}$/.test(v)?v:null;
const iconKey=k=>typeof k==='string'&&/^\d{1,9}:\d{1,19}$/.test(k);
function updateIcon(holder){
 const image=icons.get(holder.dataset.iconKey);
 if(!image||holder.classList.contains('sb-proc-real-icon'))return;
 const img=e('img');img.alt='';img.width=18;img.height=18;img.decoding='async';
 img.addEventListener('error',()=>{holder.classList.remove('sb-proc-real-icon');img.remove();},{once:true});
 img.src='data:image/png;base64,'+image;holder.classList.add('sb-proc-real-icon');holder.append(img);
}
function requestIcons(){
 if(night.hidden||document.hidden||!window.chrome?.webview)return;
 const now=Date.now(), ids=[];
 for(const holder of root.querySelectorAll('[data-icon-key]')){
  const k=holder.dataset.iconKey;
  if(!iconKey(k)||icons.has(k)||now-(iconAttempts.get(k)||0)<9500||ids.includes(k))continue;
  iconAttempts.set(k,now);ids.push(k);
  if(ids.length>=18)break;
 }
 while(iconAttempts.size>384)iconAttempts.delete(iconAttempts.keys().next().value);
 if(ids.length)window.chrome.webview.postMessage(JSON.stringify({cmd:'process-icons',ids}));
}
function receiveIcons(rows){
 if(!Array.isArray(rows))return;
 for(const r of rows.slice(0,18)){
  if(!iconKey(r?.key))continue;
  const value=imgPayload(r.png);
  if(value||!icons.has(r.key))icons.set(r.key,value);
 }
 while(icons.size>256)icons.delete(icons.keys().next().value);
 if(!night.hidden)for(const holder of root.querySelectorAll('[data-icon-key]'))updateIcon(holder);
}
function meter(v){
 const td=e('td',null,'n'),m=e('div',null,'meter'),s=e('div',null,'slit');
 s.style.setProperty('--c','#ff9c50');s.style.setProperty('--v',num(v)?Math.min(1,v/100):0);s.append(e('i'));m.append(e('span',pct(v)),s);td.append(m);return td;
}
function more(r){
 const tr=e('tr',null,'more'),td=e('td','PID '+r.pid+' · 표본 CPU '+pct(r.cpu)+' · 메모리 '+mb(r.mem)+'. '+(r.action?'조치 기록 '+time(r.action.ts)+' · '+(r.state==='restored'?'기존 우선순위로 돌아온 것을 확인했어요.':'CPU 우선순위를 임시로 낮췄어요.'):'확인된 최근 조치 기록이 없어요. 디스크·네트워크와 체감 변화는 이 표에서 측정하지 않아요.'));
 td.colSpan=6;tr.append(td);return tr;
}
function paint(){
 if(night.hidden)return;
 const rec=q('sbNightRecent'), empty=q('sbNightRecentEmpty');
 rec.replaceChildren();empty.hidden=false;
 const now=Date.now(),fresh=snapshot&&now-snapshot.ts<=13000;
 q('sbProcCaption').textContent=fresh?('표본 '+time(snapshot.ts)+' · 이 사용자 세션 · 메모리는 작업 집합'):'현재 표시할 유효 표본이 없어요.';
 const show=q('sbProcAll');
 if(!fresh){root.replaceChildren();show.hidden=true;return;}
 const shown=current.filter(r=>r.action).sort((a,b)=>b.action.ts-a.action.ts).slice(0,4);
 empty.hidden=shown.length>0;
 for(const r of shown){
  const item=e('li',null);item.append(e('strong',r.app+' · '+labels[r.state]),e('time',time(r.action.ts)),e('small',r.state==='optimizing'?'CPU 우선순위를 일시 조정했어요.':'기존 CPU 우선순위로 돌아왔어요.'));rec.append(item);
 }
 const focused=document.activeElement?.dataset?.procId;
 const sorted=[...current].sort((a,b)=>(b.cpu??-1)-(a.cpu??-1)||b.mem-a.mem);
 root.replaceChildren();
 const append=(data,label,lim)=>{
  if(!data.length)return;
  for(const r of data.slice(0,lim)){
   const tr=e('tr',null,r.state?'sb-proc-action':null);
   const n=e('th',null);n.scope='row';
   const group=e('span',null,'sb-proc-app'),icon=e('span',null,'sb-proc-icon');
   icon.setAttribute('aria-hidden','true');icon.dataset.iconKey=r.id;updateIcon(icon);
   group.append(icon,e('strong',r.app));n.append(group);
   const s=e('td',null);s.append(e('span',labels[r.state]||'조치 표시 없음','sb-proc-chip '+(r.state||'')));
   
   const td=e('td',null),b=e('button',expanded===r.id?'닫기':'상세 보기','mini');
   b.type='button';b.dataset.procId=r.id;b.setAttribute('aria-expanded',String(expanded===r.id));
   b.onclick=()=>{expanded=expanded===r.id?null:r.id;paint();};td.className='rowacts';td.append(b);
   const undo=r.state==='optimizing'&&r.action?.detail.mode==='user';
   if(undo||(r.front===false&&!r.state&&r.priority==='Normal'&&!SbInsight.guarded({app:r.app}))){
    const y=e('button',undo?'되돌리기':'1분 양보시키기','mini');y.type='button';y.dataset.procId='y'+r.id;y.setAttribute('aria-label',r.app+' '+y.textContent);
    y.addEventListener('click',ev=>{if(ev.isTrusted)window.sbYield(undo?null:r.id,r.app);});td.prepend(y);
   }
   tr.append(n,e('td',r.front===true?'전경':r.front===false?'백그라운드':'확인 안 됨'),meter(r.cpu),e('td',mb(r.mem),'n'),s,td);root.append(tr);if(expanded===r.id)root.append(more(r));
  }
 };
 const n=all?Infinity:5;
 append(sorted.filter(r=>r.state),'조치 상태 · 상단 고정',Infinity);
 append(sorted.filter(r=>!r.state&&r.front===true),'전경 앱',Infinity);
 append(sorted.filter(r=>!r.state&&r.front===false),'백그라운드',n);
 append(sorted.filter(r=>!r.state&&r.front===null),'전경 구분 확인 안 됨',n);
 show.hidden=sorted.filter(r=>!r.state&&r.front!==true).length<=5;
 requestIcons();
 show.textContent=all?'주요 프로세스만 보기':'전체 프로세스 보기';
 if(focused)Array.from(root.querySelectorAll('button')).find(x=>x.dataset.procId===focused)?.focus({preventScroll:true});
}
document.addEventListener('sb-night-open',paint);
q('sbProcAll').onclick=()=>{all=!all;paint();};
window.chrome?.webview?.addEventListener('message',ev=>{
 const d=ev.data;if(d?.uiHidden===true||d?.observationPaused===true){snapshot=null;paint();return;}
 if(d?.processIcons){receiveIcons(d.processIcons);return;}
 if(!d?.processOverview)return;
 const s=d.processOverview;current=model(s,snapshot,d.processActions);snapshot=s;paint();
});
setInterval(()=>{if(snapshot&&Date.now()-snapshot.ts>13000){snapshot=null;paint();}},2000);
})();
