
(function(){
'use strict';
const H=3600000,D=24*H;
function outcome(rows,i,legacy=false){
 const a=rows[i]; if(a.kind!=='applied')return null;
 const id=a.detail?.key;if(!id)return null;
 return rows.slice(i+1).find(x=>x.kind==='restored'&&x.detail?.key===id&&x.ts>=a.ts)||null;
}
function visible(s,at){return s.filter(x=>Number.isFinite(x.end)&&x.end>=at-7*D&&x.end<=at);}

const measures=[['cpu','CPU','#ff9c50'],['ram','RAM','#bf8cff'],['ssd','디스크','#56e2ea']];
const metric=x=>typeof x==='number'&&Number.isFinite(x)&&x>=0&&x<=100;
const temperature=x=>typeof x==='number'&&Number.isFinite(x)&&x>0&&x<=125;
const validMetric=(k,x)=>k==='temp'?temperature(x):metric(x);
const overviewMeasures=[measures[0],measures[1],['temp','CPU 온도','#e6ba82']];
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
const labels={applied:'자동 최적화',restored:'원복 확인',cpu:'CPU 변화',ram:'메모리 변화','candidate-selected':'후보만 선정',failed:'조치 상태 미확인','skipped-guard':'조치 보류','skipped-candidate':'조치 보류'};
const fmt=t=>new Date(t).toLocaleString('ko-KR',{month:'numeric',day:'numeric',hour:'2-digit',minute:'2-digit',hour12:false});
let sessions=[],last=null;
const open=(row,rest)=>{
 const box=q('sbRDetail');box.hidden=false;q('sbRCloseCard').hidden=false;box.replaceChildren(el('h3',labels[row.kind]||'관찰'));
 const evidence=row.detail||{},facts=[['시각',fmt(row.ts)],['대상',evidence.app||'기록 없음'],['근거',row.kind==='applied'&&Number.isFinite(evidence.cpu)?'전체 CPU '+evidence.cpu+'%'+(Number.isFinite(evidence.share)?' · 대상 '+evidence.share+'%':''): '별도 기록 없음'],['기록',row.text||'기록 없음']];
 if(row.kind==='applied')facts.push(['원복',rest?'원복 기록 있음 · '+fmt(rest.ts):'이 조치에 연결된 원복 기록 없음'],['체감 및 FPS','측정 안 함']);
 for(const [a,b] of facts){const line=el('div',null,'sb-r-fact');line.append(el('span',a),el('strong',b));box.append(line);}
};
function session(s){
 const head=q('sbRSelected');head.textContent=fmt(s.start)+' ~ '+fmt(s.end);
 const list=q('sbRRows'),graph=q('sbRTimeline'),detail=q('sbRDetail');
 list.replaceChildren();graph.replaceChildren();closeDetail(false);detail.hidden=true;activeSession=s;draw();
 const rows=s.rows||[];let count=0;
 for(let i=0;i<rows.length;i++){
  const a=rows[i],r=outcome(rows,i),isAct=a.kind==='applied';if(isAct)count++;
  const line=el('li',null,'sb-r-row');line.append(el('time',fmt(a.ts)),el('span',(labels[a.kind]||'관찰')+' · '+(a.detail?.app||a.text||'기록 없음')));
  const b=el('button','상세 보기');b.type='button';b.setAttribute('aria-controls','sbRDetail');b.setAttribute('aria-expanded','false');b.onclick=()=>toggleDetail(a,r,b);line.append(b);list.append(line);
  if(isAct){
   const dot=el('button',null,'sb-r-dot');dot.type='button';dot.setAttribute('aria-label',fmt(a.ts)+' 최적화 상세 보기');dot.title=fmt(a.ts);
   dot.style.left=(3+94*(a.ts-s.start)/Math.max(1,s.end-s.start))+'%';dot.onclick=()=>toggleDetail(a,r,b);graph.append(dot);
  }
 }
 if(!count)graph.append(el('span','이 관찰 구간에 조치 기록이 없어요.','sb-r-note'));
}
function render(d){
 const pick=q('sbRPick');const old=pick.value;
 sessions=visible(d.sessions||[],d.asOf);
 pick.replaceChildren();q('sbRRows').replaceChildren();q('sbRTimeline').replaceChildren();closeDetail(false);activeSession=null;draw();
 q('sbRStatus').textContent=d.partial?'일부 기록만 표시돼요. 원본 기록은 유지돼요.':sessions.length?'기존 기록 읽기 전용 · 원본 로그 유지':'최근 7일에 표시할 관찰 기록이 없어요.';
 q('sbRSelected').textContent='';pick.disabled=!sessions.length;
 if(!sessions.length){q('sbRTimeline').append(el('span','표시할 자동 조치 기록이 없어요.','sb-r-note'));return;}
 for(const s of sessions){const o=el('option',fmt(s.start)+' ~ '+fmt(s.end));o.value=s.id;pick.append(o);}
 if(sessions.some(s=>s.id===old))pick.value=old;
 session(sessions.find(s=>s.id===pick.value)||sessions[0]);
}
function renderGraph(id,data,from,to,marks=[],only=null,pointsOnly=false){
 const box=q(id);box.replaceChildren();
 const valid=data.some(s=>(only?overviewMeasures:measures).some(([k])=>(!only||only===k)&&validMetric(k,s[k])));
 if(!valid){box.append(el('p','이 구간의 표본이 없어요.','sb-r-note'));return;}
 const ns='http://www.w3.org/2000/svg',n=(tag,attrs)=>{const v=document.createElementNS(ns,tag);for(const [k,a] of Object.entries(attrs))v.setAttribute(k,a);return v;};
 const x=t=>12+576*Math.max(0,Math.min(1,(t-from)/Math.max(1,to-from))),y=v=>94-78*v/(only==='temp'?125:100);
 const graph=n('svg',{viewBox:'0 0 600 106',preserveAspectRatio:only?'none':'xMidYMid meet',role:'img','aria-label':only==='temp'?'CPU 온도 추이 (0~125°C)':'0~100% 사용률 추이. 기록이 없는 구간은 연결하지 않음'});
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
 q('sbRGraphScale').textContent=activeSession?'선택한 관찰 · 남아 있는 조치 시점의 CPU 표본 (%)':'현재 관찰 · 최근 5분 CPU·RAM·디스크 (%)';
 renderGraph('sbRSeries',r.data,r.from,r.to,r.marks,null,r.archived);
}
function schedule(){
 if(drawTimer!==null||root.hidden||document.hidden||document.body.classList.contains('motion-paused'))return;
 drawTimer=setTimeout(draw,180);
}
function closeDetail(returnFocus=true){
 if(!shown)return;
 const b=shown.button;shown=null;q('sbRDetail').hidden=true;q('sbRCloseCard').hidden=true;
 if(b){b.textContent='상세 보기';b.setAttribute('aria-expanded','false');if(returnFocus)b.focus();}
}
function toggleDetail(row,rest,b){
 if(shown?.row===row){closeDetail();return;}
 closeDetail(false);shown={row,button:b};b.textContent='닫기';b.setAttribute('aria-expanded','true');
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
 last=cmd;q('sbRDiag').textContent='현재 상태 확인 중…';post(cmd);
};
function diag(d){
 last=null;const box=q('sbRDiag');box.replaceChildren();const rows=d.rows||[];
 if(d.state==='cancelled'){box.textContent='파일 선택을 취소했어요.';return;}
 if(d.state!=='ok'){box.textContent='현재 상태를 확인하지 못했어요. 권한 또는 이 Windows 환경의 지원 여부를 확인해 주세요.';return;}
 const heading=d.mode==='ports'?'현재 포트 스냅샷':d.mode==='file'?'현재 파일 사용: '+(d.file||''):'현재 반복 관찰 · 리소스 증가 의심';
 box.append(el('strong',heading));
 if(!rows.length)box.append(el('p',d.mode==='trend'?'경고를 표시할 근거가 아직 없어요. 같은 앱을 30초 이상 간격으로 3회 확인해야 해요.':d.mode==='file'?'현재 Windows가 보고한 사용 앱이 없어요. 모든 잠금이 없다는 뜻은 아니에요.':'현재 조회된 포트가 없어요.'));
 if(d.mode==='trend')box.append(el('p','계속 늘어난 경우만 표시해요. 정상 작업 중에도 증가할 수 있어 누수 확정은 아니에요.'));
 if(d.partial?.length)box.append(el('p','조회 불가: '+d.partial.join(', ')));
 if(d.total>rows.length)box.append(el('p','총 '+d.total+'개 중 '+rows.length+'개 표시'));
 for(const r of rows)box.append(el('div',d.mode==='ports'?[r.protocol,r.port,r.state,r.app||'앱 확인 불가'].join(' · '):d.mode==='trend'?(r.app+' · 전용 메모리 변화 '+r.memoryMiB+' MiB · 핸들 변화 '+r.handleDelta):(r.app||'앱 이름 확인 불가')+' · PID '+r.pid,'sb-r-diagrow'));
}
window.chrome?.webview?.addEventListener('message',e=>{const v=e.data;if(v?.report7)render(v.report7);if(v?.reportDiag)diag(v.reportDiag);});
draw();post('report-history');
})();
