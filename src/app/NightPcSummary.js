(()=>{'use strict';
const q=id=>document.getElementById(id), cards=q('sbPcSpecs'), refresh=q('sbWinUpdatesRefresh');
if(!cards||!refresh)return;
const send=(force=false)=>{
 const bridge=window.chrome?.webview;
 if(!bridge){paint({state:'unavailable'});return;}
 refresh.disabled=true;
 q('sbWinUpdatesNote').textContent=force?'저장된 로컬 정보를 다시 읽는 중…':'저장된 로컬 이력을 확인 중…';
 bridge.postMessage(JSON.stringify({cmd:'pc-summary',refresh:force}));
};
const volume=n=>Number.isFinite(n)&&n>0?new Intl.NumberFormat('ko-KR',{maximumFractionDigits:1}).format(n)+' GB':null;
const safeList=(t)=>Array.isArray(t)?t:[];
const li=text=>{const node=document.createElement('li');node.textContent=text;return node;};
function paint(d){
 const have=d?.state==='ok';
 const cpu=have?safeList(d.cpu).filter(x=>typeof x==='string'&&x.trim()):[];
 q('sbSpecCpu').textContent=cpu.join(' · ')||'모델 확인 안 됨';
 const m=have?d.memory:null, types=safeList(m?.types).filter(x=>typeof x==='string'), installed=volume(m?.installed), upper=volume(m?.max);
 q('sbSpecRam').textContent=[types.join(' / ')||'종류 확인 안 됨',installed?'장착 '+installed:'장착 용량 확인 안 됨'].join(' · ');
 q('sbSpecRamMax').hidden=!upper;q('sbSpecRamMax').textContent=upper?'펌웨어 보고 상한 '+upper:'';
 const g=have?safeList(d.gpus).filter(x=>typeof x?.name==='string'&&x.name.trim()):[];
 q('sbSpecGpu').replaceChildren(...(g.length?g.map(x=>li(x.name+(x.count>1?' ×'+x.count:''))):[li('모델 확인 안 됨')]));
 const u=have?d.updates:null, rows=safeList(u?.items).filter(x=>/^KB\d+$/.test(x?.kb));
 q('sbWinUpdatesList').replaceChildren();
 for(const x of rows){const row=li(x.kb);const date=document.createElement('span');date.textContent=/^\d{4}-\d\d-\d\d$/.test(x.date??'')?x.date:'날짜 확인 안 됨';row.append(date);q('sbWinUpdatesList').append(row);}
 const build=q('sbWinUpdatesBuild');build.hidden=!/^[0-9]+\.[0-9]+$/.test(u?.build??'');build.textContent=build.hidden?'':'현재 빌드 '+u.build;
 const restart=q('sbWinUpdatesRestart');
 restart.classList.toggle('sb-needs-restart',u?.restart===true);
 restart.textContent=u?.restart===true?'재시작 필요':u?.restart===false?'업데이트 재시작 요청 없음':'재시작 여부 확인 안 됨';
 q('sbWinUpdatesNote').textContent=u?.read?(rows.length?'Windows에 기록된 설치 KB · 업데이트 검색 아님':'표시할 설치 KB 기록이 없어요.'):'로컬 설치 이력을 읽지 못했어요.';
 cards.dataset.loaded=have?'true':'false';cards.dataset.gpus=String(g.reduce((n,x)=>n+(x.count||1),0));cards.dataset.updates=String(rows.length);
 q('sbWinUpdatesCard').dataset.ready='true';refresh.disabled=false;
}
document.addEventListener('sb-night-open',()=>send());
refresh.addEventListener('click',()=>send(true));
window.chrome?.webview?.addEventListener('message',e=>{if(e.data?.pcSummary)paint(e.data.pcSummary);});
})();