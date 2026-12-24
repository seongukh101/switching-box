(()=>{'use strict';
const q=id=>document.getElementById(id), cards=q('sbPcSpecs'), refresh=q('sbWinUpdatesRefresh');
if(!cards||!refresh)return;
const send=(force=false)=>{
 const bridge=window.chrome?.webview;
 if(!bridge){paint({state:'unavailable'});return;}
 refresh.disabled=true;
 q('sbWinUpdatesNote').textContent=force?'Refreshing local information…':'Checking local history…';
 bridge.postMessage(JSON.stringify({cmd:'pc-summary',refresh:force}));
};
const volume=n=>Number.isFinite(n)&&n>0?new Intl.NumberFormat('en-US',{maximumFractionDigits:1}).format(n)+' GB':null;
const safeList=(t)=>Array.isArray(t)?t:[];
const li=text=>{const node=document.createElement('li');node.textContent=text;return node;};
function paint(d){
 const have=d?.state==='ok';
 const cpu=have?safeList(d.cpu).filter(x=>typeof x==='string'&&x.trim()):[];
 q('sbSpecCpu').textContent=cpu.join(' · ')||'Model unavailable';
 const m=have?d.memory:null, types=safeList(m?.types).filter(x=>typeof x==='string'), installed=volume(m?.installed), upper=volume(m?.max);
 q('sbSpecRam').textContent=[types.join(' / ')||'Type unavailable',installed?'Installed '+installed:'Installed capacity unavailable'].join(' · ');
 q('sbSpecRamMax').hidden=!upper;q('sbSpecRamMax').textContent=upper?'Firmware-reported maximum '+upper:'';
 const g=have?safeList(d.gpus).filter(x=>typeof x?.name==='string'&&x.name.trim()):[];
 q('sbSpecGpu').replaceChildren(...(g.length?g.map(x=>li(x.name+(x.count>1?' ×'+x.count:''))):[li('Model unavailable')]));
 const u=have?d.updates:null, rows=safeList(u?.items).filter(x=>/^KB\d+$/.test(x?.kb));
 q('sbWinUpdatesList').replaceChildren();
 for(const x of rows){const row=li(x.kb);const date=document.createElement('span');date.textContent=/^\d{4}-\d\d-\d\d$/.test(x.date??'')?x.date:'Date unavailable';row.append(date);q('sbWinUpdatesList').append(row);}
 const build=q('sbWinUpdatesBuild');build.hidden=!/^[0-9]+\.[0-9]+$/.test(u?.build??'');build.textContent=build.hidden?'':'Current build '+u.build;
 const restart=q('sbWinUpdatesRestart');
 restart.classList.toggle('sb-needs-restart',u?.restart===true);
 restart.textContent=u?.restart===true?'Restart required':u?.restart===false?'No restart requested by updates':'Restart status unknown';
 q('sbWinUpdatesNote').textContent=u?.read?(rows.length?'Installed KBs reported by Windows · Not an update scan':'No installed KB records to show.'):'Could not read local installation history.';
 cards.dataset.loaded=have?'true':'false';cards.dataset.gpus=String(g.reduce((n,x)=>n+(x.count||1),0));cards.dataset.updates=String(rows.length);
 q('sbWinUpdatesCard').dataset.ready='true';refresh.disabled=false;
}
document.addEventListener('sb-night-open',()=>send());
refresh.addEventListener('click',()=>send(true));
window.chrome?.webview?.addEventListener('message',e=>{if(e.data?.pcSummary)paint(e.data.pcSummary);});
})();