/* 피크 해석: 표본에서 확인되는 것만 말하고, 근거가 모자라면 "원인 미확정"으로 남긴다.
   화면과 분리된 순수 함수라 node로 시험한다. 입력은 사용률 표본(rows), 앱별 표본(snaps), 조치(acts), 건너뜀(skips). */
(function(root){
"use strict";
const num=v=>typeof v==="number"&&Number.isFinite(v);
const GUARDED=/^(system|registry|lsass|csrss|wininit|winlogon|services|smss|svchost|dwm|explorer|taskmgr|powershell|pwsh|cmd|conhost|windowsterminal|msmpeng|nissrv|securityhealthservice|audiodg|systemsettings|applicationframehost|credentialuibroker|tiworker|trustedinstaller|mousocoreworker|usoclient|avp|avpui|kavfs|ekrn|avastsvc|avgsvc|mbamservice|sedservice|sentinelagent|csfalconservice|savservice)$|^(kaspersky|ahnlab|nprotect|touchen|wizvera|veraport|crosscert|raon|defender|crowdstrike|sentinelone|eset)/i;
const KNOWN={MsMpEng:"Windows 보안 검사(MsMpEng)",TiWorker:"Windows 업데이트 작업(TiWorker)",TrustedInstaller:"Windows 업데이트 작업(TrustedInstaller)",SearchIndexer:"Windows 검색 색인(SearchIndexer)",dwm:"화면 표시(dwm)",svchost:"Windows 서비스(svchost)",explorer:"파일 탐색기(explorer)",mscorsvw:".NET 최적화 작업(mscorsvw)",audiodg:"Windows 오디오(audiodg)"};
const label=n=>KNOWN[n]||n,named=n=>KNOWN[n]?KNOWN[n]+" 작업":/작업$|앱$|박스$/.test(n)?n:n+" 앱";
const guarded=a=>a.sys||GUARDED.test(a.app);
const canYield=a=>!!a&&!a.own&&!a.front&&!guarded(a)&&!!a.key;
const gb=v=>v.toFixed(1)+" GB",mb=v=>v>=1000?gb(v/1024):Math.round(v/10)*10+" MB";
const lowMark=total=>Math.min(3,Math.max(1,(total||16)*.1));
const SKIP={"load-cooled":"준비하는 사이 부하가 내려가서","target-is-foreground":"그 앱이 앞으로 나와서","restore-guard-timeout":"원복 준비가 늦어져서","restore-guard-failed":"원복 준비를 확인하지 못해서","owner-unverified":"앱의 소유자를 확인하지 못해서","process-state-changed":"앱의 상태가 바뀌어서","stale-or-missing-sample":"측정 표본이 늦어서"};
const REFUSE={"engine-off":"자동 최적화가 꺼져 있어요. 먼저 켜 주세요.","target-is-foreground":"지금 쓰는 창과 이어진 앱이라 그대로 뒀어요.",protected:"Windows나 보안 작업이라 그대로 뒀어요.","target-not-found":"그 앱을 찾지 못했어요. 이미 끝났을 수 있어요.","not-eligible":"앱이 스스로 우선순위를 관리하거나 권한이 달라서 그대로 뒀어요.","measurement-unavailable":"측정이 끊겨서 그대로 뒀어요."};
const refuse=r=>REFUSE[r]||"조건을 확인하지 못해서 그대로 뒀어요.";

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
 const span=brief?"한 표본(약 3초)에서 잠깐":p.ongoing?`약 ${secs}초째`:`약 ${secs}초 동안`,rise=p.from!=null&&p.peak-p.from>=5?`CPU가 ${Math.round(p.from)}%에서 ${Math.round(p.peak)}%까지 올랐어요`:`CPU가 최고 ${Math.round(p.peak)}%였어요`;
 const out={kind:"cpu",ts,level:"unknown",tag:"원인 미확정",title:`${rise}. ${span} 이어졌어요.`.replace("잠깐 이어졌어요","잠깐 나타났어요").replace("째 이어졌어요","째 이어지고 있어요"),why:"",did:"",actions:[],app:"",short:""};
 const used=b.list.reduce((s,a)=>s+a.cpu,0),cover=p.avg>0?used/p.avg:0,[one,two]=b.list;
 if(!b.weight||!one){out.why="이 시점의 앱별 표본이 없어서 어떤 앱 때문인지 말할 수 없어요.";out.short="앱별 표본이 없어 원인 미확정";return out;}
 if(cover<.5){out.why=`앱별로 확인된 사용량은 전체의 약 ${Math.round(cover*100)}%예요. 금방 끝난 작업이나 드라이버일 수 있지만 구분할 수 없어요.`;out.short="앱 사용량으로 설명되지 않아 원인 미확정";return out;}
 const share=one.cpu/used,pct=a=>`${label(a.app)} ${Math.round(a.cpu)}%`,pair=two&&two.cpu>=3&&(one.cpu+two.cpu)/used>=.6&&share<.5;
 out.app=one.app;
 const act=x.acts.filter(a=>a.kind==="applied"&&a.ts>=p.start-2000&&a.ts<=p.end+3000).at(-1),skip=x.skips.filter(s=>s.ts>=p.start-1000&&s.ts<=p.end+7000).at(-1);
 const who=share>=.5?`대부분 ${label(one.app)}의 사용량이에요(전체 CPU의 ${Math.round(one.cpu)}%).`:pair?`${pct(one)}, ${pct(two)}가 함께 썼어요.`:`여러 앱에 나뉘어 있어요. 많이 쓴 순서는 ${b.list.slice(0,3).filter(a=>a.cpu>=1).map(pct).join(", ")}예요.`;
 out.short=share>=.5?`대부분 ${label(one.app)}`:pair?`${label(one.app)}, ${label(two.app)}`:"여러 앱에 나뉨";
 const target=b.list.find(a=>canYield(a)&&a.cpu>=5);
 if(share<.5&&!pair)out.level="watch",out.tag="지켜보기",out.why=who;
 else if(one.own)out.level="watch",out.tag="지켜보기",out.why=who+" 이 앱의 화면과 측정에 든 사용량이에요. 트레이로 숨기면 줄어들어요.";
 else if(one.front)out.level="ok",out.tag="정상 사용",out.why=who+" 그때 쓰던 앱이 일한 결과라서 정상적인 상승으로 봐요.";
 else if(guarded(one))out.level="ok",out.tag="Windows 작업",out.why=who+" Windows나 보안 작업이라 건드리지 않아요. 보통 끝나면 내려가요.";
 else if(brief||secs<4)out.level="ok",out.tag="짧은 상승",out.why=who+" 뒤에서 잠깐 일한 정도라 따로 조치할 필요는 적어요.";
 else out.level="act",out.tag="조정 가능",out.why=who+" 지금 쓰는 창이 아닌 뒤쪽 작업이에요.";
 if(act)out.did=`스위칭 박스가 ${act.app||"뒤쪽 작업"}의 우선순위를 잠시 낮췄어요.`;
 else if(x.phase!=="on")out.did="자동 최적화가 꺼져 있어서 조정하지 않았어요.";
 else if(skip&&SKIP[skip.reason])out.did=`${skip.app?named(skip.app):"뒤쪽 작업"}의 순서를 늦추려 했지만 ${SKIP[skip.reason]} 그대로 뒀어요.`;
 else if(one.front&&share>=.5)out.did="쓰고 있는 앱은 느려지지 않게 그대로 둬요.";
 else if(guarded(one)&&share>=.5)out.did="보호 대상이라 조정하지 않았어요.";
 else if(p.peak<75)out.did="전체 CPU가 75%를 넘을 때만 자동으로 조정해요.";
 else if(brief||secs<4)out.did="2초 넘게 이어질 때만 자동으로 조정해요.";
 else if(target&&target.n>1&&!x.group){out.did=`${named(target.app)}은 프로세스 ${target.n}개로 나뉘어 있어요. 하나하나는 기준보다 작아서 조정하지 않았을 수 있어요.`;out.actions.push({cmd:"group",label:"지금 쓰는 앱 먼저 처리하기 켜기"});}
 else out.did="조건에 모두 맞는 작업이 없어서 조정하지 않았어요.";
 const now=target&&latestOf(x.snaps,target.app);
 if(p.ongoing&&canYield(now)&&num(now.cpu)&&now.cpu>=3&&x.phase==="on"&&!act)out.actions.unshift({cmd:"yield",key:now.key,app:now.app,label:`${now.app} 1분 양보시키기`});
 return out;
}
const pick=(list,test)=>list.reduce((a,b)=>test(b)&&(!a||b.ts>a.ts)?b:a,null);
function explainRam(x,ts,back=12000){
 const rows=x.rows.filter(r=>num(r.free)),a=back>20000?rows.find(r=>r.ts>=ts-back):pick(rows,r=>r.ts<=ts-1500&&r.ts>=ts-back),near=rows.filter(r=>r.ts>=ts&&r.ts<=ts+7000);
 const total=rows.at(-1)?.total;if(!a||!near.length)return null;
 const down=near[0].free<a.free,b=near.reduce((m,r)=>(down?r.free<m.free:r.free>m.free)?r:m),delta=b.free-a.free,size=Math.abs(delta);
 const low=b.free<=lowMark(total),tight=num(b.commit)&&b.commit>=90,out={kind:"ram",ts,level:"unknown",tag:"원인 미확정",title:"",why:"",did:"",actions:[],app:"",short:""};
 const sa=pick(x.snaps,s=>s.ts<=a.ts+300),sb=x.snaps.find(s=>s.ts>=b.ts-300)||pick(x.snaps,s=>s.ts>=a.ts+1500),last=rows.at(-1),past=last.ts-b.ts>12000,eased=past&&last.free>lowMark(total)*1.15&&!(last.commit>=90),room=`${past?"그때":"지금"} 여유는 ${gb(b.free)}예요.${past&&Math.abs(last.free-b.free)>=.1?` 지금은 ${gb(last.free)}예요.`:""}`;
 out.title=size<.05?"메모리 여유가 거의 그대로예요.":`사용 중인 메모리가 ${gb(size)} ${down?"늘었어요":"줄었어요"}. 여유는 ${gb(a.free)}에서 ${gb(b.free)}가 됐어요.`;
 let known=null;
 if(sa&&sb&&sb.ts>sa.ts&&Math.abs(sa.ts-a.ts)<=6000){
  const old=new Map(sa.apps.map(v=>[v.app,v])),next=new Map(sb.apps.map(v=>[v.app,v])),gone=[],list=[];
  for(const v of sb.apps){const o=old.get(v.app),born=v.age>=0&&v.age*1000<sb.ts-sa.ts+3000;if(o)list.push({...v,d:(v.mem-o.mem)/1024,more:v.n-o.n});else if(born)list.push({...v,d:v.mem/1024,born:true});}
  for(const o of sa.apps)if(!next.has(o.app)){const v={...o,d:-o.mem/1024,gone:true};gone.push(v);list.push(v);}
  known=list.filter(v=>down?v.d>.03:v.d<-.03).sort((m,n)=>Math.abs(n.d)-Math.abs(m.d));
 }
 const sum=known?known.reduce((s,v)=>s+Math.abs(v.d),0):0,one=known?.[0],part=v=>`${label(v.app)} ${mb(Math.abs(v.d)*1024)}`;
 const clear=one&&Math.abs(one.d)>=size*.5,mixed=!clear&&known&&sum>=size*.5;
 if(!known){out.why="그 전후의 앱별 표본이 없어서 어떤 앱 때문인지 말할 수 없어요.";out.short="앱별 표본이 없어 원인 미확정";}
 else if(!clear&&!mixed){out.why=`앱이 직접 쓰는 메모리 변화는 이 중 약 ${gb(sum)}만 설명해요. 나머지는 파일 캐시나 드라이버일 수 있지만 구분할 수 없어요.`;out.short="앱 메모리로 설명되지 않아 원인 미확정";}
 else if(down){out.app=one.app;out.why=clear?(one.born?`${named(one.app)}이 새로 시작되면서 ${mb(one.d*1024)}를 쓰기 시작했어요.`:one.more>0&&one.front?`${label(one.app)}에서 새 창이나 탭이 열린 시점과 같고, ${mb(one.d*1024)} 늘었어요.`:`${named(one.app)}이 ${mb(one.d*1024)} 더 쓰고 있어요.`):`여러 앱이 함께 늘었어요. ${known.slice(0,3).map(part).join(", ")}예요.`;out.short=clear?label(one.app)+(one.born?" 시작":" 증가"):"여러 앱이 함께 증가";}
 else{out.app=one.app;out.why=clear?(one.gone?`${named(one.app)}이 끝나면서 ${mb(-one.d*1024)}가 돌아왔어요.`:`${named(one.app)}이 ${mb(-one.d*1024)} 덜 쓰고 있어요.`):`여러 앱이 함께 줄었어요. ${known.slice(0,3).map(part).join(", ")}예요.`;out.short=clear?label(one.app)+(one.gone?" 종료":" 감소"):"여러 앱이 함께 감소";}
 if(!down){if(known&&(clear||mixed)){out.level="ok";out.tag="여유 회복";}out.did="스위칭 박스가 비운 메모리가 아니에요. 앱 메모리는 건드리지 않아요.";return out;}
 if(low||tight){
  out.level="warn";out.tag=low?"여유 부족":"한도 가까움";
  out.why+=low?` ${room} 부족해지면 Windows가 내용을 디스크로 옮겨서 창 전환이 느려질 수 있어요.`:` ${room} 다만 메모리 예약량이 한도의 ${Math.round(b.commit)}%라서 큰 작업을 새로 열면 부족할 수 있어요.`;
  out.did="메모리를 강제로 비우면 다시 읽느라 더 느려질 수 있어서 하지 않아요. 저장한 뒤 안 쓰는 앱을 닫는 것이 가장 확실해요.";
  if(eased){out.level="watch";out.tag="지나간 부족";return out;}
  for(const v of heavy(x.snaps).slice(0,2))out.actions.push({cmd:"show",key:v.key,app:v.app,label:`${v.app} 창 열기 (${mb(v.mem)})`});
  out.actions.push({cmd:"startup",label:"Windows 시작 앱 설정"});
 }else{
  if(clear||mixed){out.level="ok";out.tag="정상 범위";}
  out.why+=` ${room}`;out.did="메모리가 차 있다는 것만으로 느려지지는 않아요. 여유가 충분해서 조치하지 않았어요.";
 }
 return out;
}
const heavy=snaps=>(snaps.at(-1)?.apps||[]).filter(a=>canYield(a)&&a.mem>=300).sort((a,b)=>b.mem-a.mem);
function explain(x,m){
 const cpu=m.c?explainCpu(x,m.ts):null,ram=m.r?explainRam(x,m.ts,m.back):null;
 if(!cpu||!ram)return cpu||ram;
 const rank={warn:4,act:3,unknown:2,watch:1,ok:0},main=rank[ram.level]>rank[cpu.level]?ram:cpu,other=main===cpu?ram:cpu;
 return{...main,title:main.title,why:main.why+" "+(other===ram?"메모리: ":"CPU: ")+other.short+".",actions:[...main.actions,...other.actions].slice(0,3)};
}
function now(x){   // 표시할 피크가 없을 때
 const s=x.snaps.at(-1),r=x.rows.at(-1);if(!s||!r||!(s.span>0))return null;
 const top=s.apps.filter(a=>num(a.cpu)&&a.cpu>=2).sort((a,b)=>b.cpu-a.cpu).slice(0,2),mem=[...s.apps].sort((a,b)=>b.mem-a.mem).slice(0,2);
 return{kind:"now",level:"ok",tag:"피크 없음",title:"최근 5분에 크게 튄 구간이 없어요.",why:`${top.length?"지금 CPU는 "+top.map(a=>`${label(a.app)} ${Math.round(a.cpu)}%`).join(", ")+" 순으로 쓰고 있어요. ":"지금은 CPU를 많이 쓰는 앱이 없어요. "}메모리는 ${mem.map(a=>`${label(a.app)} ${mb(a.mem)}`).join(", ")} 순이에요.`,did:"",actions:[],app:"",short:""};
}
const api={explain,explainCpu,explainRam,now,heavy,canYield,guarded,refuse,label,named,lowMark};
if(typeof module==="object"&&module.exports)module.exports=api;else root.SbInsight=api;
})(globalThis);
