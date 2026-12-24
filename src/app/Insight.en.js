/* Peak analysis: 표본에서 확인되는 것만 말하고, Evidence가 모자라면 "Cause unconfirmed"으로 남긴다.
   화면과 분리된 순수 함수라 node로 시험한다. 입력은 usage 표본(rows), 앱별 표본(snaps), 조치(acts), 건너뜀(skips). */
(function(root){
"use strict";
const num=v=>typeof v==="number"&&Number.isFinite(v);
const GUARDED=/^(system|registry|lsass|csrss|wininit|winlogon|services|smss|svchost|dwm|explorer|taskmgr|powershell|pwsh|cmd|conhost|windowsterminal|msmpeng|nissrv|securityhealthservice|audiodg|systemsettings|applicationframehost|credentialuibroker|tiworker|trustedinstaller|mousocoreworker|usoclient|avp|avpui|kavfs|ekrn|avastsvc|avgsvc|mbamservice|sedservice|sentinelagent|csfalconservice|savservice)$|^(kaspersky|ahnlab|nprotect|touchen|wizvera|veraport|crosscert|raon|defender|crowdstrike|sentinelone|eset)/i;
const KNOWN={MsMpEng:"Windows Security scan (MsMpEng)",TiWorker:"Windows Update (TiWorker)",TrustedInstaller:"Windows Update (TrustedInstaller)",SearchIndexer:"Windows Search indexing (SearchIndexer)",dwm:"Desktop Window Manager (dwm)",svchost:"Windows service (svchost)",explorer:"File Explorer (explorer)",mscorsvw:".NET optimization (mscorsvw)",audiodg:"Windows Audio (audiodg)"};
const label=n=>KNOWN[n]||n,named=n=>KNOWN[n]?KNOWN[n]:n;
const guarded=a=>a.sys||GUARDED.test(a.app);
const canYield=a=>!!a&&!a.own&&!a.front&&!guarded(a)&&!!a.key;
const gb=v=>v.toFixed(1)+" GB",mb=v=>v>=1000?gb(v/1024):Math.round(v/10)*10+" MB";
const lowMark=total=>Math.min(3,Math.max(1,(total||16)*.1));
const SKIP={"load-cooled":"CPU load fell while preparing","target-is-foreground":"the app moved to the foreground","restore-guard-timeout":"restoration preparation took too long","restore-guard-failed":"restoration readiness could not be verified","owner-unverified":"the app owner could not be verified","process-state-changed":"the app state changed","stale-or-missing-sample":"the sample was stale"};
const REFUSE={"engine-off":"Automatic optimization is off. Turn it on first.","target-is-foreground":"This app is associated with your active window, so it was left unchanged.",protected:"This is a Windows or security task, so it was left unchanged.","target-not-found":"App not found. It may already have exited.","not-eligible":"The app manages its own priority or runs with different permissions, so it was left unchanged.","measurement-unavailable":"Measurements stopped; no adjustment was made."};
const refuse=r=>REFUSE[r]||"Eligibility could not be verified; no adjustment was made.";

function around(rows,ts){   // the contiguous high stretch that belongs to this moment
 let hi=-1;rows.forEach((r,i)=>{if(num(r.cpu)&&r.ts>=ts-6500&&r.ts<=ts+9000&&(hi<0||r.cpu>rows[hi].cpu))hi=i;});
 if(hi<0)return null;
 const peak=rows[hi].cpu,floor=Math.max(peak*.7,Math.min(50,peak*.9)),ok=(a,b)=>num(rows[a].cpu)&&rows[a].cpu>=floor&&Math.abs(rows[a].ts-rows[b].ts)<=6000;
 let from=hi,to=hi;while(from>0&&ok(from-1,from))from--;while(to<rows.length-1&&ok(to+1,to))to++;
 const part=rows.slice(from,to+1),before=from>0&&num(rows[from-1].cpu)&&rows[from].ts-rows[from-1].ts<=6000?rows[from-1]:null;
 return{peak,start:before?before.ts:rows[from].ts,end:rows[to].ts,from:before?.cpu??null,avg:part.reduce((s,r)=>s+r.cpu,0)/part.length,count:part.length,ongoing:to===rows.length-1};
}
function blame(snaps,start,end){
 const map=new Map();let weight=0;
 for(const s of snaps){if(!(s.span>0)||s.ts<=start||s.ts-s.span>=end)continue;const w=Math.min(s.ts,end)-Math.max(s.ts-s.span,start);if(w<=0)continue;weight+=w;
  for(const a of s.apps){if(!num(a.cpu))continue;const o=map.get(a.app)||{...a,sum:0,front:false};o.sum+=a.cpu*w;o.front=o.front||a.front;o.n=a.n;o.key=a.key;map.set(a.app,o);}}
 return{weight,list:[...map.values()].map(o=>({...o,cpu:weight?o.sum/weight:0})).sort((a,b)=>b.cpu-a.cpu)};
}
const latestOf=(snaps,app)=>snaps.at(-1)?.apps.find(a=>a.app===app)||null;
function explainCpu(x,ts){
 const p=around(x.rows,ts);if(!p)return null;
 const secs=Math.max(1,Math.round((p.end-p.start)/1000)),brief=p.count<=1,b=blame(x.snaps,p.start,p.end);
 const span=brief?"Briefly in one sample (about 3 seconds)":p.ongoing?`For about ${secs} seconds so far`:`For about ${secs} seconds`,rise=p.from!=null&&p.peak-p.from>=5?`CPU rose from ${Math.round(p.from)}% to ${Math.round(p.peak)}%`:`CPU peaked at ${Math.round(p.peak)}%`;
 const out={kind:"cpu",ts,level:"unknown",tag:"Cause unconfirmed",title:`${rise}. ${span}.`,why:"",did:"",actions:[],app:"",short:""};
 const used=b.list.reduce((s,a)=>s+a.cpu,0),cover=p.avg>0?used/p.avg:0,[one,two]=b.list;
 if(!b.weight||!one){out.why="No per-app samples are available for this moment, so the cause is unknown.";out.short="No app samples; cause unconfirmed";return out;}
 if(cover<.5){out.why=`Per-app samples account for about ${Math.round(cover*100)}% of total activity. Short-lived tasks or drivers may be involved, but cannot be identified.`;out.short="App usage does not explain the load; cause unconfirmed";return out;}
 const share=one.cpu/used,pct=a=>`${label(a.app)} ${Math.round(a.cpu)}%`,pair=two&&two.cpu>=3&&(one.cpu+two.cpu)/used>=.6&&share<.5;
 out.app=one.app;
 const act=x.acts.filter(a=>a.kind==="applied"&&a.ts>=p.start-2000&&a.ts<=p.end+3000).at(-1),skip=x.skips.filter(s=>s.ts>=p.start-1000&&s.ts<=p.end+7000).at(-1);
 const who=share>=.5?`Mostly ${label(one.app)} (${Math.round(one.cpu)}% of total CPU).`:pair?`${pct(one)} and ${pct(two)} contributed together.`:`Load was spread across apps. Top contributors: ${b.list.slice(0,3).filter(a=>a.cpu>=1).map(pct).join(", ")}.`;
 out.short=share>=.5?`Mostly ${label(one.app)}`:pair?`${label(one.app)}, ${label(two.app)}`:"Spread across apps";
 const target=b.list.find(a=>canYield(a)&&a.cpu>=5);
 if(share<.5&&!pair)out.level="watch",out.tag="Monitor",out.why=who;
 else if(one.own)out.level="watch",out.tag="Monitor",out.why=who+" This is Switching Box's UI and monitoring overhead. Hiding to the tray reduces it.";
 else if(one.front)out.level="ok",out.tag="Normal activity",out.why=who+" This came from the app you were using, so it appears normal.";
 else if(guarded(one))out.level="ok",out.tag="Windows task",out.why=who+" Windows and security tasks are not adjusted. Load usually falls when they finish.";
 else if(brief||secs<4)out.level="ok",out.tag="Brief spike",out.why=who+" Brief background activity; adjustment is unlikely to be needed.";
 else out.level="act",out.tag="Adjustment possible",out.why=who+" This is a background task, not your active window.";
 if(act)out.did=`Switching Box temporarily lowered CPU priority for ${act.app||"background task"}.`;
 else if(x.phase!=="on")out.did="Automatic optimization was off, so no adjustment was made.";
 else if(skip&&SKIP[skip.reason])out.did=`Priority adjustment for ${skip.app?named(skip.app):"background task"} was skipped because ${SKIP[skip.reason]}.`;
 else if(one.front&&share>=.5)out.did="Your active app is left unchanged.";
 else if(guarded(one)&&share>=.5)out.did="This task is protected, so no adjustment was made.";
 else if(p.peak<75)out.did="Automatic adjustment requires total CPU above 75%.";
 else if(brief||secs<4)out.did="Automatic adjustment requires sustained load over two seconds.";
 else if(target&&target.n>1&&!x.group){out.did=`${named(target.app)} spans ${target.n} processes. Each may be below the adjustment threshold.`;out.actions.push({cmd:"group",label:"Enable active-app priority"});}
 else out.did="No task met all adjustment criteria.";
 const now=target&&latestOf(x.snaps,target.app);
 if(p.ongoing&&canYield(now)&&num(now.cpu)&&now.cpu>=3&&x.phase==="on"&&!act)out.actions.unshift({cmd:"yield",key:now.key,app:now.app,label:`Yield ${now.app} for 1 min`});
 return out;
}
const pick=(list,test)=>list.reduce((a,b)=>test(b)&&(!a||b.ts>a.ts)?b:a,null);
function explainRam(x,ts,back=12000){
 const rows=x.rows.filter(r=>num(r.free)),a=back>20000?rows.find(r=>r.ts>=ts-back):pick(rows,r=>r.ts<=ts-1500&&r.ts>=ts-back),near=rows.filter(r=>r.ts>=ts&&r.ts<=ts+7000);
 const total=rows.at(-1)?.total;if(!a||!near.length)return null;
 const down=near[0].free<a.free,b=near.reduce((m,r)=>(down?r.free<m.free:r.free>m.free)?r:m),delta=b.free-a.free,size=Math.abs(delta);
 const low=b.free<=lowMark(total),tight=num(b.commit)&&b.commit>=90,out={kind:"ram",ts,level:"unknown",tag:"Cause unconfirmed",title:"",why:"",did:"",actions:[],app:"",short:""};
 const sa=pick(x.snaps,s=>s.ts<=a.ts+300),sb=x.snaps.find(s=>s.ts>=b.ts-300)||pick(x.snaps,s=>s.ts>=a.ts+1500),last=rows.at(-1),past=last.ts-b.ts>12000,eased=past&&last.free>lowMark(total)*1.15&&!(last.commit>=90),room=`${past?"Available then":"Available now"}: ${gb(b.free)}.${past&&Math.abs(last.free-b.free)>=.1?` Now: ${gb(last.free)}.`:""}`;
 out.title=size<.05?"Available memory is almost unchanged.":`Memory in use ${down?"increased":"decreased"} by ${gb(size)}. Available memory went from ${gb(a.free)} to ${gb(b.free)}.`;
 let known=null;
 if(sa&&sb&&sb.ts>sa.ts&&Math.abs(sa.ts-a.ts)<=6000){
  const old=new Map(sa.apps.map(v=>[v.app,v])),next=new Map(sb.apps.map(v=>[v.app,v])),gone=[],list=[];
  for(const v of sb.apps){const o=old.get(v.app),born=v.age>=0&&v.age*1000<sb.ts-sa.ts+3000;if(o)list.push({...v,d:(v.mem-o.mem)/1024,more:v.n-o.n});else if(born)list.push({...v,d:v.mem/1024,born:true});}
  for(const o of sa.apps)if(!next.has(o.app)){const v={...o,d:-o.mem/1024,gone:true};gone.push(v);list.push(v);}
  known=list.filter(v=>down?v.d>.03:v.d<-.03).sort((m,n)=>Math.abs(n.d)-Math.abs(m.d));
 }
 const sum=known?known.reduce((s,v)=>s+Math.abs(v.d),0):0,one=known?.[0],part=v=>`${label(v.app)} ${mb(Math.abs(v.d)*1024)}`;
 const clear=one&&Math.abs(one.d)>=size*.5,mixed=!clear&&known&&sum>=size*.5;
 if(!known){out.why="No per-app samples before and after this change, so the cause is unknown.";out.short="No app samples; cause unconfirmed";}
 else if(!clear&&!mixed){out.why=`App memory accounts for only about ${gb(sum)} of this change. File cache or drivers may explain the rest, but cannot be distinguished.`;out.short="App memory does not explain the change; cause unconfirmed";}
 else if(down){out.app=one.app;out.why=clear?(one.born?`${named(one.app)} started and began using ${mb(one.d*1024)}.`:one.more>0&&one.front?`Coincides with a new window or tab in ${label(one.app)}, up ${mb(one.d*1024)}.`:`${named(one.app)} is using ${mb(one.d*1024)} more.`):`Several apps increased: ${known.slice(0,3).map(part).join(", ")}.`;out.short=clear?label(one.app)+(one.born?" started":" increased"):"Several apps increased";}
 else{out.app=one.app;out.why=clear?(one.gone?`${named(one.app)} exited, releasing ${mb(-one.d*1024)}.`:`${named(one.app)} is using ${mb(-one.d*1024)} less.`):`Several apps decreased: ${known.slice(0,3).map(part).join(", ")}.`;out.short=clear?label(one.app)+(one.gone?" exited":" decreased"):"Several apps decreased";}
 if(!down){if(known&&(clear||mixed)){out.level="ok";out.tag="Memory recovered";}out.did="This memory was not freed by Switching Box. App memory is not force-cleared.";return out;}
 if(low||tight){
  out.level="warn";out.tag=low?"Low headroom":"Near commit limit";
  out.why+=low?` ${room} Low memory can make Windows page data to disk, slowing window switching.`:` ${room} Committed memory is at ${Math.round(b.commit)}% of its limit; a large new workload may exhaust it.`;
  out.did="Force-clearing memory can make apps slower when data is read again. Save your work, then close unused apps.";
  if(eased){out.level="watch";out.tag="Earlier low-memory event";return out;}
  for(const v of heavy(x.snaps).slice(0,2))out.actions.push({cmd:"show",key:v.key,app:v.app,label:`Open ${v.app} (${mb(v.mem)})`});
  out.actions.push({cmd:"startup",label:"Windows startup apps"});
 }else{
  if(clear||mixed){out.level="ok";out.tag="Normal range";}
  out.why+=` ${room}`;out.did="High RAM usage alone does not mean a slow PC. Enough headroom was available, so no action was taken.";
 }
 return out;
}
const heavy=snaps=>(snaps.at(-1)?.apps||[]).filter(a=>canYield(a)&&a.mem>=300).sort((a,b)=>b.mem-a.mem);
function explain(x,m){
 const cpu=m.c?explainCpu(x,m.ts):null,ram=m.r?explainRam(x,m.ts,m.back):null;
 if(!cpu||!ram)return cpu||ram;
 const rank={warn:4,act:3,unknown:2,watch:1,ok:0},main=rank[ram.level]>rank[cpu.level]?ram:cpu,other=main===cpu?ram:cpu;
 return{...main,title:main.title,why:main.why+" "+(other===ram?"Memory: ":"CPU: ")+other.short+".",actions:[...main.actions,...other.actions].slice(0,3)};
}
function now(x){   // 표시할 피크가 없을 때
 const s=x.snaps.at(-1),r=x.rows.at(-1);if(!s||!r||!(s.span>0))return null;
 const top=s.apps.filter(a=>num(a.cpu)&&a.cpu>=2).sort((a,b)=>b.cpu-a.cpu).slice(0,2),mem=[...s.apps].sort((a,b)=>b.mem-a.mem).slice(0,2);
 return{kind:"now",level:"ok",tag:"No peak",title:"No significant spikes in the last five minutes.",why:`${top.length?"Top CPU users: "+top.map(a=>`${label(a.app)} ${Math.round(a.cpu)}%`).join(", ")+". ":"No apps are using much CPU right now. "}Memory: ${mem.map(a=>`${label(a.app)} ${mb(a.mem)}`).join(", ")}.`,did:"",actions:[],app:"",short:""};
}
const api={explain,explainCpu,explainRam,now,heavy,canYield,guarded,refuse,label,named,lowMark};
if(typeof module==="object"&&module.exports)module.exports=api;else root.SbInsight=api;
})(globalThis);
