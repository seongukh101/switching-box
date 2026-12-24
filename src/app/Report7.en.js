
(function(){
'use strict';
const H=3600000,D=24*H;
function outcome(rows,i,legacy=false){
 const a=rows[i]; if(a.kind!=='applied')return null;
 const id=a.detail?.key;if(!id)return null;
 return rows.slice(i+1).find(x=>x.kind==='restored'&&x.detail?.key===id&&x.ts>=a.ts)||null;
}
function visible(s,at){return s.filter(x=>Number.isFinite(x.end)&&x.end>=at-7*D&&x.end<=at);}

const measures=[['cpu','CPU','#ff9c50'],['ram','RAM','#bf8cff'],['ssd','Disk','#56e2ea']];
const metric=x=>typeof x==='number'&&Number.isFinite(x)&&x>=0&&x<=100;
const temperature=x=>typeof x==='number'&&Number.isFinite(x)&&x>0&&x<=125;
const validMetric=(k,x)=>k==='temp'?temperature(x):metric(x);
const overviewMeasures=[measures[0],measures[1],['temp','CPU temperature','#e6ba82']];
function series(rows,key,gap=10000){
 const groups=[];let part=[],prev=null;
 for(const r of rows){
  if(!Number.isFinite(r.ts)||!validMetric(key,r[key])||(prev!==null&&(r.ts<=prev||r.ts-prev>gap))){if(part.length)groups.push(part);part=[];prev=null;}
  if(Number.isFinite(r.ts)&&validMetric(key,r[key])){part.push(r);prev=r.ts;}
 }
 if(part.length)groups.push(part);return groups;
}

const api={outcome,visible,series};if(typeof module!=='undefined')module.exports=api;
if(typeof document==='undefined')return;
const q=id=>document.getElementById(id),root=q('sbR7');
if(!root)return;
const el=(tag,t,cls)=>{const n=document.createElement(tag);if(t)n.textContent=t;if(cls)n.className=cls;return n;};
const post=cmd=>window.chrome?.webview?.postMessage(JSON.stringify({cmd}));
const labels={applied:'Automatic optimization',restored:'Restoration confirmed',cpu:'CPU change',ram:'Memory change','candidate-selected':'Candidate selected only',failed:'Action status unconfirmed','skipped-guard':'Action skipped','skipped-candidate':'Action skipped'};
const fmt=t=>new Date(t).toLocaleString('en-US',{month:'numeric',day:'numeric',hour:'2-digit',minute:'2-digit',hour12:false});
let sessions=[],last=null;
const open=(row,rest)=>{
 const box=q('sbRDetail');box.hidden=false;q('sbRCloseCard').hidden=false;box.replaceChildren(el('h3',labels[row.kind]||'Monitoring'));
 const evidence=row.detail||{},facts=[['Time',fmt(row.ts)],['Target',evidence.app||'No record'],['Evidence',row.kind==='applied'&&Number.isFinite(evidence.cpu)?'Total CPU '+evidence.cpu+'%'+(Number.isFinite(evidence.share)?' · Target '+evidence.share+'%':''): 'No separate record'],['Original log',row.text||'No record']];
 if(row.kind==='applied')facts.push(['Restoration',rest?'Restored · '+fmt(rest.ts):'No linked restoration record'],['Responsiveness & FPS','Not measured']);
 for(const [a,b] of facts){const line=el('div',null,'sb-r-fact');line.append(el('span',a),el('strong',b));box.append(line);}
};
function session(s){
 const head=q('sbRSelected');head.textContent=fmt(s.start)+' ~ '+fmt(s.end);
 const list=q('sbRRows'),graph=q('sbRTimeline'),detail=q('sbRDetail');
 list.replaceChildren();graph.replaceChildren();closeDetail(false);detail.hidden=true;activeSession=s;draw();
 const rows=s.rows||[];let count=0;
 for(let i=0;i<rows.length;i++){
  const a=rows[i],r=outcome(rows,i),isAct=a.kind==='applied';if(isAct)count++;
  const line=el('li',null,'sb-r-row');line.append(el('time',fmt(a.ts)),el('span',(labels[a.kind]||'Monitoring')+' · '+(a.detail?.app|| (a.text&&/[\uAC00-\uD7A3]/.test(a.text)?'Original record (details)':a.text)||'No record')));
  const b=el('button','Details');b.type='button';b.setAttribute('aria-controls','sbRDetail');b.setAttribute('aria-expanded','false');b.onclick=()=>toggleDetail(a,r,b);line.append(b);list.append(line);
  if(isAct){
   const dot=el('button',null,'sb-r-dot');dot.type='button';dot.setAttribute('aria-label',fmt(a.ts)+' Optimization details');dot.title=fmt(a.ts);
   dot.style.left=(3+94*(a.ts-s.start)/Math.max(1,s.end-s.start))+'%';dot.onclick=()=>toggleDetail(a,r,b);graph.append(dot);
  }
 }
 if(!count)graph.append(el('span','No actions recorded in this session.','sb-r-note'));
}
function render(d){
 const pick=q('sbRPick');const old=pick.value;
 sessions=visible(d.sessions||[],d.asOf);
 pick.replaceChildren();q('sbRRows').replaceChildren();q('sbRTimeline').replaceChildren();closeDetail(false);activeSession=null;draw();
 q('sbRStatus').textContent=d.partial?'Some records are shown. Original logs are retained.':sessions.length?'Read-only history · Original logs retained':'No monitoring history in the last seven days.';
 q('sbRSelected').textContent='';pick.disabled=!sessions.length;
 if(!sessions.length){q('sbRTimeline').append(el('span','No automatic action records to display.','sb-r-note'));return;}
 for(const s of sessions){const o=el('option',fmt(s.start)+' ~ '+fmt(s.end));o.value=s.id;pick.append(o);}
 if(sessions.some(s=>s.id===old))pick.value=old;
 session(sessions.find(s=>s.id===pick.value)||sessions[0]);
}
function renderGraph(id,data,from,to,marks=[],only=null,pointsOnly=false){
 const box=q(id);box.replaceChildren();
 const valid=data.some(s=>(only?overviewMeasures:measures).some(([k])=>(!only||only===k)&&validMetric(k,s[k])));
 if(!valid){box.append(el('p','No samples in this interval.','sb-r-note'));return;}
 const ns='http://www.w3.org/2000/svg',n=(tag,attrs)=>{const v=document.createElementNS(ns,tag);for(const [k,a] of Object.entries(attrs))v.setAttribute(k,a);return v;};
 const x=t=>12+576*Math.max(0,Math.min(1,(t-from)/Math.max(1,to-from))),y=v=>94-78*v/(only==='temp'?125:100);
 const graph=n('svg',{viewBox:'0 0 600 106',preserveAspectRatio:only?'none':'xMidYMid meet',role:'img','aria-label':only==='temp'?'CPU temperature history (0–125°C)':'Usage history, 0–100%. Missing samples are not connected.'});
 for(const v of (only==='temp'?[0,62.5,125]:[0,50,100]))graph.append(n('path',{d:'M12 '+y(v)+'H588',stroke:'currentColor','stroke-opacity':'.16'}));
 for(const m of marks.filter(m=>m.ts>=from&&m.ts<=to))graph.append(n('path',{d:'M'+x(m.ts)+' 12V94',stroke:'#55e4cf','stroke-opacity':'.42','stroke-dasharray':'4 4'}));
 for(const [k,label,color] of (only?overviewMeasures:measures)){
  if(only&&only!==k)continue;
  for(const part of (pointsOnly?data.filter(x=>metric(x[k])).map(x=>[x]):series(data,k))){
   if(part.length===1)graph.append(n('circle',{cx:x(part[0].ts),cy:y(part[0][k]),r:3,fill:color}));
   else graph.append(n('polyline',{points:part.map(p=>x(p.ts)+','+y(p[k])).join(' '),fill:'none',stroke:color,'stroke-width':'2','stroke-linejoin':'round','vector-effect':'non-scaling-stroke'}));
  }
 }
 box.append(graph);
}
let live=[],activeSession=null,shown=null,drawTimer=null;
function currentRange(){
 if(activeSession){const s=activeSession;return {data:(s.rows||[]).filter(r=>r.kind==='applied'&&metric(r.detail?.cpu)).map(r=>({ts:r.ts,cpu:r.detail.cpu})),from:s.start,to:s.end,marks:(s.rows||[]).filter(r=>r.kind==='applied'),archived:true};}
 const to=live.at(-1)?.ts??Date.now();return {data:live,from:to-300000,to,marks:[]};
}
function draw(){
 drawTimer=null;if(root.hidden)return;
 const r=currentRange();
 q('sbRGraphScale').textContent=activeSession?'Selected session · CPU samples at adjustment events (%)':'Current session · Last 5 min CPU, RAM, disk (%)';
 renderGraph('sbRSeries',r.data,r.from,r.to,r.marks,null,r.archived);
}
function schedule(){
 if(drawTimer!==null||root.hidden||document.hidden||document.body.classList.contains('motion-paused'))return;
 drawTimer=setTimeout(draw,180);
}
function closeDetail(returnFocus=true){
 if(!shown)return;
 const b=shown.button;shown=null;q('sbRDetail').hidden=true;q('sbRCloseCard').hidden=true;
 if(b){b.textContent='Details';b.setAttribute('aria-expanded','false');if(returnFocus)b.focus();}
}
function toggleDetail(row,rest,b){
 if(shown?.row===row){closeDetail();return;}
 closeDetail(false);shown={row,button:b};b.textContent='Close';b.setAttribute('aria-expanded','true');
 open(row,rest);
 q('sbRDetail').scrollIntoView?.({block:'nearest'});
}
q('sbRCloseCard').onclick=()=>closeDetail();
document.addEventListener('sb-report-sample',e=>{
 const p=e.detail;if(!Number.isFinite(p?.ts)||p.ts<=(live.at(-1)?.ts??0))return;
 live.push({ts:p.ts,cpu:p.cpu,ram:p.ram,ssd:p.ssd,temp:p.temp});live=live.filter(x=>x.ts>=p.ts-300000).slice(-180);schedule();
});
document.addEventListener('sb-night-open',draw);
 document.addEventListener('visibilitychange',()=>{if(!document.hidden)schedule();});

q('sbRRefresh').onclick=()=>post('report-history');
q('sbRPick').onchange=e=>{const s=sessions.find(x=>x.id===e.target.value);if(s)session(s);};
for(const [id,cmd] of [['sbRFile','report-file'],['sbRPorts','report-ports'],['sbRTrend','report-trend']])q(id).onclick=()=>{
 if(last)return;
 last=cmd;q('sbRDiag').textContent='Checking current status…';post(cmd);
};
function diag(d){
 last=null;const box=q('sbRDiag');box.replaceChildren();const rows=d.rows||[];
 if(d.state==='cancelled'){box.textContent='File selection canceled.';return;}
 if(d.state!=='ok'){box.textContent='Could not check current status. Check permissions and Windows support.';return;}
 const heading=d.mode==='ports'?'Current port snapshot':d.mode==='file'?'Current file usage: '+(d.file||''):'Repeated monitoring · Possible resource growth';
 box.append(el('strong',heading));
 if(!rows.length)box.append(el('p',d.mode==='trend'?'Not enough evidence to warn. Observe the same app three times at least 30 seconds apart.':d.mode==='file'?'Windows reported no app using the file. This does not rule out all locks.':'No ports returned.'));
 if(d.mode==='trend')box.append(el('p','Only persistent growth is shown. Normal activity can also increase usage; this does not prove a leak.'));
 if(d.partial?.length)box.append(el('p','Unavailable: '+d.partial.join(', ')));
 if(d.total>rows.length)box.append(el('p','Total '+d.total+', showing '+rows.length+' entries'));
 for(const r of rows)box.append(el('div',d.mode==='ports'?[r.protocol,r.port,r.state,r.app||'App unavailable'].join(' · '):d.mode==='trend'?(r.app+' · Private memory change '+r.memoryMiB+' MiB · Handle change '+r.handleDelta):(r.app||'App name unavailable')+' · PID '+r.pid,'sb-r-diagrow'));
}
window.chrome?.webview?.addEventListener('message',e=>{const v=e.data;if(v?.report7)render(v.report7);if(v?.reportDiag)diag(v.reportDiag);});
draw();post('report-history');
})();
