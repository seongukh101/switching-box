// node Insight.test.js  (합성 표본으로 해석 규칙만 시험한다. PC를 측정하거나 조정하지 않는다)
const ko=require("../src/app/Insight.js"),en=require("../src/app/Insight.en.js"),assert=require("assert");let n=0, parity=0;
function machine(v){ if(v===null||typeof v!=="object")return v; return {kind:v.kind,ts:v.ts,level:v.level,app:v.app,actions:(v.actions||[]).map(({cmd,key,app})=>({cmd,key,app}))}; }
const I=new Proxy(ko,{get(o,k){if(typeof o[k]!=="function"||typeof en[k]!=="function")return o[k];return (...args)=>{const a=o[k](...args),b=en[k](...args);assert.deepStrictEqual(machine(a),machine(b),String(k)); if(b&&typeof b==="object"){for(const f of ["title","why","did","tag","short"])if(typeof b[f]==="string")assert(!/[\uAC00-\uD7A3]/.test(b[f]),"Untranslated English "+f+": "+b[f]);} parity++; return a;};}});
const T0=1e12,step=2500,rows=(cpu,free,commit=60)=>cpu.map((c,i)=>({ts:T0+i*step,cpu:c,free:free?free[i]:8,total:15.7,commit}));
const app=(a,cpu,mem,o={})=>({app:a,cpu,mem,n:1,age:9999,front:false,own:false,sys:false,key:"10:20",...o});
const snaps=list=>list.map((apps,i)=>({ts:T0+i*step,span:i?step:0,apps}));
const x=(r,s,o={})=>({rows:r,snaps:snaps(s),acts:[],skips:[],phase:"on",group:false,...o});
const t=(name,f)=>{f();n++;console.log("ok  "+name);};
const rep=(a,k)=>Array.from({length:k},()=>a);
t("뒤쪽 앱이 오래 쓰면 조정 가능 + 버튼",()=>{const r=I.explainCpu(x(rows([10,12,90,92,91,93]),rep([app("Zip",80,300),app("Word",3,400,{front:true})],6)),T0+2*step);assert.equal(r.level,"act");assert.match(r.why,/대부분 Zip/);assert.equal(r.actions[0].cmd,"yield");});
t("쓰는 앱이면 정상이고 버튼 없음",()=>{const r=I.explainCpu(x(rows([10,12,90,92,91,93]),rep([app("Photoshop",80,900,{front:true})],6)),T0+2*step);assert.equal(r.level,"ok");assert.equal(r.actions.length,0);});
t("보안 작업은 보호",()=>{const r=I.explainCpu(x(rows([10,12,90,92,91,93]),rep([app("MsMpEng",70,300,{sys:true})],6)),T0+2*step);assert.equal(r.tag,"Windows 작업");assert.equal(r.actions.length,0);assert.match(r.did,/보호/);});
t("앱별 표본이 없으면 원인 미확정",()=>{const r=I.explainCpu(x(rows([10,12,90,20]),[]),T0+2*step);assert.equal(r.level,"unknown");assert.match(r.why,/표본이 없어서/);});
t("설명되는 양이 절반 미만이면 원인 미확정",()=>{const r=I.explainCpu(x(rows([10,12,90,92,20]),rep([app("A",20,100)],5)),T0+2*step);assert.equal(r.level,"unknown");assert.equal(r.app,"");});
t("한 표본짜리 상승은 짧은 상승",()=>{const r=I.explainCpu(x(rows([10,12,60,12,11]),rep([app("A",50,100)],5)),T0+2*step);assert.equal(r.tag,"짧은 상승");assert.match(r.title,/잠깐 나타났어요/);assert.equal(r.actions.length,0);});
t("여러 앱에 나뉘면 하나를 지목하지 않음",()=>{const r=I.explainCpu(x(rows([10,12,90,92,91]),rep(["A","B","C","D","E"].map(a=>app(a,18,100)),5)),T0+2*step);assert.match(r.why,/여러 앱에 나뉘어/);});
t("나뉜 앱이면 묶음 조정 안내, 켜져 있으면 안내 없음",()=>{const s=rep([app("Chat",70,900,{n:9})],6),r=rows([10,12,90,92,91,93]);assert(I.explainCpu(x(r,s),T0+2*step).actions.some(a=>a.cmd==="group"));assert(!I.explainCpu(x(r,s,{group:true}),T0+2*step).actions.some(a=>a.cmd==="group"));});
t("꺼져 있으면 미루기 버튼을 주지 않음",()=>{const r=I.explainCpu(x(rows([10,12,90,92,91,93]),rep([app("Zip",80,300)],6),{phase:"off"}),T0+2*step);assert.match(r.did,/꺼져/);assert.equal(r.actions.length,0);});
t("실제 조정은 조치로 설명",()=>{const r=I.explainCpu(x(rows([10,12,90,92,91,93]),rep([app("Zip",80,300)],6),{acts:[{kind:"applied",ts:T0+3*step,app:"Zip"}]}),T0+2*step);assert.match(r.did,/Zip의 우선순위를 잠시 낮췄어요/);assert.equal(r.actions.length,0);});
t("건너뛴 이유를 설명",()=>{const r=I.explainCpu(x(rows([10,12,90,92,91,93]),rep([app("Zip",80,300)],6),{skips:[{ts:T0+3*step,app:"Zip",reason:"load-cooled"}]}),T0+2*step);assert.match(r.did,/부하가 내려가서/);});
t("측정 공백 너머로 피크를 잇지 않음",()=>{const r=rows([90,91,92,90]);r[2].ts+=20000;r[3].ts+=20000;const v=I.explainCpu(x(r,[]),T0);assert.doesNotMatch(v.title,/2[0-9]초|3[0-9]초/);});
t("값 없음은 0으로 보지 않음",()=>{assert.equal(I.explainCpu(x(rows([null,null,null]),[]),T0),null);});
t("앱 시작으로 늘어난 메모리, 여유 충분하면 정상",()=>{const s=snaps([[app("A",1,500)],[app("A",1,500)],[app("A",1,500),app("Game",5,1600,{age:2})],[app("A",1,500),app("Game",5,2000,{age:5})]]);const r=I.explainRam({...x(rows([5,5,5,5],[8,8,6.4,6.1]),[]),snaps:s},T0+2*step);assert.match(r.why,/Game 앱이 새로 시작/);assert.equal(r.tag,"정상 범위");assert.equal(r.actions.length,0);});
t("여유 부족이면 창 열기 안내, 강제 정리 없음",()=>{const s=snaps([[app("Edge",1,1500)],[app("Edge",1,1500)],[app("Edge",1,2700)],[app("Edge",1,2900)]]);const r=I.explainRam({...x(rows([5,5,5,5],[2.6,2.6,1.4,1.2]),[]),snaps:s},T0+2*step);assert.equal(r.tag,"여유 부족");assert.equal(r.actions[0].cmd,"show");assert.match(r.did,/강제로 비우면/);});
t("커밋 한도가 가까우면 구분해서 표시",()=>{const s=snaps(rep([app("A",1,500)],2).concat(rep([app("A",1,1600)],2)));const r=I.explainRam({...x(rows([5,5,5,5],[8,8,6.9,6.9],93),[]),snaps:s},T0+2*step);assert.equal(r.tag,"한도 가까움");});
t("앱으로 설명되지 않는 증가는 미확정",()=>{const r=I.explainRam(x(rows([5,5,5,5],[8,8,6,6]),rep([app("A",1,500)],4)),T0+2*step);assert.equal(r.level,"unknown");assert.match(r.why,/구분할 수 없어요/);});
t("여유가 늘면 앱의 공으로 돌리지 않음",()=>{const s=snaps([[app("A",1,3000)],[app("A",1,3000)],[],[]]);const r=I.explainRam({...x(rows([5,5,5,5],[4,4,6.8,6.9]),[]),snaps:s},T0+2*step);assert.match(r.why,/끝나면서/);assert.match(r.did,/비운 메모리가 아니에요/);});
t("느린 증가는 5분 전과 비교",()=>{const free=Array.from({length:100},(_,i)=>8-i*.02),s=free.map((_,i)=>[app("Leak",1,500+i*20)]);const r=I.explainRam(x(rows(free.map(()=>5),free),s),T0+99*step,300000);assert.match(r.why,/Leak/);assert.match(r.title,/늘었어요/);});
t("보호·전경·자기 자신은 미루기 대상이 아님",()=>{assert(!I.canYield(app("explorer",9,9)));assert(!I.canYield(app("A",9,9,{front:true})));assert(!I.canYield(app("A",9,9,{own:true})));assert(I.canYield(app("A",9,9)));});
t("지난 부족이 회복됐으면 창 열기를 권하지 않음",()=>{const free=[2.6,2.6,1.4,1.2,1.3,2,3,4,5,5],s=snaps(free.map((_,i)=>[app("Edge",1,i<2?1500:2700)]));const r=I.explainRam({...x(rows(free.map(()=>5),free),[]),snaps:s},T0+2*step);assert.equal(r.tag,"지나간 부족");assert.equal(r.actions.length,0);assert.match(r.why,/그때 여유는 1\.2 GB예요\. 지금은 5\.0 GB예요/);});
console.log(n+" passed");

console.log('English/Korean semantic parity: '+parity+' calls');
