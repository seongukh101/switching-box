/* 스위칭 박스 v24 화면. 승인된 v23 화면에 피크 해석과 직접 양보시키기를 더했다.
   liveEnabled / generation / latest / nightOptimizationState 는 호스트가 읽는 이름이라 전역으로 둔다. */
let liveEnabled=false,generation=0,latest={},nightOptimizationState="starting";
const $=id=>document.getElementById(id);
{
const post=m=>window.chrome?.webview?.postMessage(JSON.stringify(m));
const num=v=>typeof v==="number"&&Number.isFinite(v),pct=v=>num(v)&&v>=0&&v<=100?v:null;
const gentle=()=>matchMedia("(prefers-reduced-motion: reduce)").matches;
const keys=["cpu","ram","ssd"],names={cpu:"CPU",ram:"RAM",ssd:"SSD"},tone={cpu:"#ff9c50",ram:"#bf8cff",ssd:"#56e2ea"},lin={cpu:[1,.47,.13],ram:[.60,.33,1],ssd:[.13,.80,.88]};
const SPAN=300000,GAP=6000,STEP=3000;
let data=[],marks=[],sel=null,hover=null,stale=false,hostHidden=false,still=false,onstage=true,message="",actions=new Map(),startedAt=0,snaps=[],skips=[],groupOn=false,lastRead=null;
const night=$("sbR7"),home=$("sbHome");
const clock=t=>new Date(t).toLocaleTimeString("ko-KR",{hour12:false,hour:"2-digit",minute:"2-digit",second:"2-digit"});
const node=(tag,text,cls)=>{const e=document.createElement(tag);if(text!=null)e.textContent=text;if(cls)e.className=cls;return e;};
const setText=(id,t)=>{const e=$(id);if(e.textContent!==t)e.textContent=t;};

$("h-use").parentElement.insertAdjacentHTML("beforeend",keys.map(k=>`<div class="bowl"><figure><canvas id="b-${k}" aria-hidden="true"></canvas></figure><div><h3>${names[k]}</h3><b style="color:${{cpu:"#ffd2ae",ram:"#e2ccff",ssd:"#bff6f8"}[k]}"><span id="v-${k}">—</span><small>%</small></b><p id="n-${k}"></p></div></div>`).join(""));
$("lanes").innerHTML=keys.map(k=>`<div class="lane"><div><h3>${names[k]} 사용률</h3><b id="t-${k}" style="color:${tone[k]}">—</b><p id="r-${k}"></p></div><canvas id="g-${k}" role="img" aria-label="${names[k]} 사용률 최근 5분 실측 그래프, 0~100%"></canvas></div>`).join("");
$("ticks").innerHTML="<span></span>".repeat(5);
const KP=[["cpu","CPU 사용량","%",tone.cpu],["ram","메모리","%",tone.ram],["temp","CPU 온도","°C","#ff8a5c"]];
$("kpis").innerHTML=KP.map(([k,n,u,c])=>`<article class="kpi glass" style="--c:${c}"><div><h3>${n}</h3><b><span id="k-${k}">—</span><small>${u}</small></b><svg id="s-${k}" aria-hidden="true"></svg></div><div class="slit" id="l-${k}"><i></i></div></article>`).join("");

/* ---------- water and light ---------- */
const H=.866,levelY=v=>{let lo=0,hi=1;for(let n=0;n<18;n++){const m=(lo+hi)/2,fr=1-2/Math.PI*(Math.asin(m)+m*Math.sqrt(1-m*m));if(fr>v/100)lo=m;else hi=m;}return -H*(lo+hi)/2;};
const S={temp:0,mhz:0},target={temp:0,mhz:0},B={},G={};keys.forEach(k=>B[k]={y:-H,ty:-H,vy:0,tilt:0,vt:0,has:false});
function aim(v){for(const k of keys){const b=B[k],n=v[k]==null?null:levelY(v[k]),first=!b.has;b.has=n!=null;if(n==null)continue;const d=n-b.ty;b.ty=n;if(!first&&Math.abs(d)>.025)b.vt+=Math.max(-1,Math.min(1,d*3))*(gentle()?.18:.55);}}
// Plain 2D gauges for PCs without a graphics accelerator: same shape and values, no continuous drawing cost.
function flatFor(cv){const c=cv.getContext("2d");if(!c)return null;return{draw(u){const r=Math.min(2,devicePixelRatio||1),w=cv.clientWidth,h=cv.clientHeight;if(!w||!h)return;cv.width=w*r;cv.height=h*r;c.setTransform(r,0,0,r,0,0);const rgb=(a,o)=>`rgba(${a.map(x=>Math.round(255*Math.pow(x,.4545))).join()},${o})`;
 if(u.Vt!==undefined){const R=w/2.6,x=w/2,y=h/2;c.beginPath();c.arc(x,y,R,0,7);c.arc(x,y,R*.62,0,7,true);c.fillStyle="#25212b";c.fill();for(const[rad,v,dir,col]of[[.72,u.Vt,1,u.Ct],[.93,u.Vc,-1,u.Cc]]){c.lineWidth=5;c.strokeStyle="#0b090d";c.beginPath();c.arc(x,y,R*rad,0,7);c.stroke();if(v>0){c.lineWidth=2.4;c.strokeStyle=rgb(col,1);c.beginPath();c.arc(x,y,R*rad,-Math.PI/2,-Math.PI/2+dir*v*Math.PI*2,dir<0);c.stroke();}}return;}
 const s=w/2.36,X=w/2,Y=s*.26,bowl=()=>{c.beginPath();c.ellipse(X,Y,s,s*H,0,0,Math.PI);c.closePath();};if(u.A){c.save();bowl();c.clip();c.fillStyle=rgb(u.C,.42);c.fillRect(0,Y-u.Y*s,w,h);c.fillStyle=rgb(u.C,.95);c.fillRect(0,Y-u.Y*s,w,1.5);c.restore();}bowl();c.strokeStyle="rgba(255,255,255,.55)";c.lineWidth=1.4;c.stroke();}};}
function glFor(cv,fs){
 const gl=cv.getContext("webgl",{premultipliedAlpha:true,alpha:true,antialias:false,failIfMajorPerformanceCaveat:true});if(!gl)return flatFor(cv);
 const mk=(t,s)=>{const o=gl.createShader(t);gl.shaderSource(o,s);gl.compileShader(o);if(!gl.getShaderParameter(o,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(o));return o;};
 const p=gl.createProgram();gl.attachShader(p,mk(gl.VERTEX_SHADER,"attribute vec2 a;void main(){gl_Position=vec4(a,0.,1.);}"));gl.attachShader(p,mk(gl.FRAGMENT_SHADER,$(fs).textContent));gl.linkProgram(p);gl.useProgram(p);
 gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1,3,-1,-1,3]),gl.STATIC_DRAW);gl.enableVertexAttribArray(0);gl.bindAttribLocation(p,0,"a");const loc=gl.getAttribLocation(p,"a");gl.enableVertexAttribArray(loc);gl.vertexAttribPointer(loc,2,gl.FLOAT,false,0,0);
 const U={};return{gl,draw(u){const r=Math.min(2,devicePixelRatio||1),w=Math.round(cv.clientWidth*r),h=Math.round(cv.clientHeight*r);if(!w||!h)return;if(cv.width!==w||cv.height!==h){cv.width=w;cv.height=h;}gl.viewport(0,0,w,h);u.R=[w,h];
  for(const k in u){const l=U[k]??=gl.getUniformLocation(p,k),v=u[k];Array.isArray(v)?(v.length===2?gl.uniform2fv(l,v):gl.uniform3fv(l,v)):gl.uniform1f(l,v);}gl.drawArrays(gl.TRIANGLES,0,3);}};
}
function build(k){const cv=$(k==="saber"?"saber":"b-"+k),fs=k==="saber"?"fs-saber":"fs-bowl";try{G[k]=glFor(cv,fs);}catch{G[k]=null;}}
for(const k of["saber",...keys]){const cv=$(k==="saber"?"saber":"b-"+k);build(k);cv.addEventListener("webglcontextlost",e=>{e.preventDefault();G[k]=null;});cv.addEventListener("webglcontextrestored",()=>{build(k);paintGL();});}
let time=0,prev=0,raf=0,frames=0;
const mix3=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
function drawOne(k){const low=gentle();if(k==="saber"){const heat=Math.max(0,Math.min(1,(S.temp-70)/22));G.saber?.draw({T:time,Vt:Math.min(1,S.temp/100),Vc:Math.min(1,S.mhz/5000),P:low?.35:1,Ct:mix3([1,.36,.06],[1,.05,.035],heat),Cc:[.07,.56,.95]});return;}
 const b=B[k];G[k]?.draw({T:time*(low?.4:1),Y:b.y,W:b.tilt,A:b.has?1:0,C:lin[k]});}
function paintGL(){if(!night.hidden||hostHidden||document.hidden)return;["saber",...keys].forEach(drawOne);frames++;}
function step(dt){for(const k of keys){const b=B[k];b.vy+=((b.ty-b.y)*26-b.vy*8.4)*dt;b.y+=b.vy*dt;b.vt+=(-b.tilt*34-b.vt*3.3)*dt;b.tilt+=b.vt*dt;}
 const e=1-Math.exp(-dt*3.4);S.temp+=(target.temp-S.temp)*e;S.mhz+=(target.mhz-S.mhz)*e;if(!target.temp&&S.temp<1.5)S.temp=0;if(!target.mhz&&S.mhz<80)S.mhz=0;}
function snap(){for(const k of keys){const b=B[k];b.y=b.ty;b.vy=b.tilt=b.vt=0;}S.temp=target.temp;S.mhz=target.mhz;}
// Nothing is scheduled while the gauges cannot be seen: tray, minimised, dashboard open, scrolled away or stopped.
const moving=()=>liveEnabled&&onstage&&night.hidden&&!hostHidden&&!document.hidden&&!still;
// Full rate only while the liquid or light is travelling; the slow idle drift needs half of it.
const calm=()=>keys.every(k=>Math.abs(B[k].tilt)<.004&&Math.abs(B[k].vt)<.02&&Math.abs(B[k].y-B[k].ty)<.004)&&Math.abs(S.temp-target.temp)<.6&&Math.abs(S.mhz-target.mhz)<25;
function loop(t){raf=0;if(!moving())return;raf=requestAnimationFrame(loop);if(t-prev<(gentle()?66:calm()?66:33)-3)return;const dt=Math.min(.07,(t-prev)/1000);prev=t;time+=dt;step(dt);paintGL();}
function kick(){document.body.classList.toggle("motion-paused",!moving());if(moving()){if(!raf){prev=performance.now();raf=requestAnimationFrame(loop);}}else{snap();paintGL();}}

/* ---------- telemetry ---------- */
function range(){const now=data.at(-1)?.ts??Date.now();return sel?[sel.ts-30000,sel.ts+30000]:[now-SPAN,now];}
function plot(k){
 const cv=$("g-"+k),r=Math.min(2,devicePixelRatio||1),w=cv.clientWidth,h=cv.clientHeight;if(!w)return;cv.width=w*r;cv.height=h*r;const c=cv.getContext("2d");c.scale(r,r);
 const col=tone[k],[from,to]=range(),L=1,Rr=w-52,top=13,bot=h-9,X=t=>L+(Rr-L)*(t-from)/(to-from),Y=v=>bot-(bot-top)*v/100;
 const pts=data.filter(p=>p.ts>=from-STEP&&p.ts<=to+STEP);
 // instrument grid
 c.fillStyle="rgba(255,255,255,.115)";for(let gx=L;gx<=Rr;gx+=11)for(let i=0;i<=10;i++)c.fillRect(gx,Y(i*10)-.5,1,1);
 for(const v of[0,50,100]){c.fillStyle=v?"rgba(255,255,255,.10)":"rgba(255,255,255,.26)";c.fillRect(L,Y(v)-.5,Rr-L,1);}
 for(let i=0;i<=20;i++){const gx=L+(Rr-L)*i/20;c.fillStyle="rgba(255,255,255,.34)";c.fillRect(gx-.5,bot,1,i%5?3:6);if(i%5===0&&i&&i<20){c.fillStyle="rgba(255,255,255,.3)";c.fillRect(gx-3,Y(50)-.5,7,1);c.fillRect(gx,Y(50)-3.5,1,7);}}
 // contiguous runs
 const runs=[];let run=[],was=0;for(const p of pts){if(p[k]==null||was&&p.ts-was>GAP){if(run.length)runs.push(run);run=[];}if(p[k]!=null)run.push([X(p.ts),Y(p[k]),p[k]]);was=p.ts;}if(run.length)runs.push(run);
 c.save();c.beginPath();c.rect(L-1,0,Rr-L+2,h);c.clip();
 // gap hatch
 for(let i=1;i<runs.length;i++){const a=runs[i-1].at(-1)[0],b=runs[i][0][0];c.save();c.beginPath();c.rect(a,top,b-a,bot-top);c.clip();c.strokeStyle="rgba(255,255,255,.17)";c.lineWidth=1;for(let q=a-h;q<b;q+=6){c.beginPath();c.moveTo(q,bot);c.lineTo(q+h,bot-h);c.stroke();}c.restore();
  if(k==="cpu"||sel){c.font='12px "Malgun Gothic"';c.fillStyle="#cdc1cc";c.textAlign="center";if((a+b)/2>40&&(a+b)/2<Rr-40)c.fillText("표본 없음",(a+b)/2,top-3);}}
 for(const s of runs){
  // photon columns: fine lit cells that thin out with depth
  let j=0;for(let x=Math.ceil(s[0][0]/3)*3;x<=s.at(-1)[0];x+=3){while(j<s.length-2&&s[j+1][0]<x)j++;const a=s[j],b=s[j+1]||a,y=a[1]+(b[1]-a[1])*((x-a[0])/((b[0]-a[0])||1));
   c.fillStyle=col;for(let q=y+3,n=0;q<bot-1;q+=3.5,n++){c.globalAlpha=Math.max(.05,.62*Math.exp(-n*.17))*(n%6===5?1.35:1);c.fillRect(x,q,1.5,1.8);}}
  c.globalAlpha=1;c.lineJoin="round";c.lineCap="round";
  const path=()=>{c.beginPath();s.forEach((p,i)=>i?c.lineTo(p[0],p[1]):c.moveTo(p[0],p[1]));};
  // local peak envelope
  c.beginPath();s.forEach((p,i)=>{const y=Math.min(...s.slice(Math.max(0,i-4),i+5).map(z=>z[1]))-4;i?c.lineTo(p[0],y):c.moveTo(p[0],y);});c.strokeStyle=col;c.globalAlpha=.36;c.lineWidth=.8;c.setLineDash([1.5,3]);c.stroke();c.setLineDash([]);
  for(const[lw,al]of[[9,.07],[5,.14],[2.4,.55]]){path();c.lineWidth=lw;c.globalAlpha=al;c.stroke();}
  path();c.strokeStyle="#fff";c.globalAlpha=.88;c.lineWidth=.9;c.stroke();c.globalAlpha=1;}
 for(const m of marks){const x=X(m.ts);if(x<L||x>Rr)continue;const a=m.kind==="act";c.strokeStyle=c.fillStyle=a?"#7ff3ee":"rgba(240,225,240,.72)";c.lineWidth=1;c.setLineDash(a?[]:[2,4]);c.beginPath();c.moveTo(x,8);c.lineTo(x,bot);c.stroke();c.setLineDash([]);c.beginPath();c.moveTo(x,1);c.lineTo(x+4,5.500);c.lineTo(x,10);c.lineTo(x-4,5.500);c.closePath();a?c.fill():c.stroke();}
 c.restore();
 const tail=stale?null:pts.at(-1),last=tail&&tail[k]!=null?tail:null;   // an old value is never shown as the current one
 const tag=(x,y,v,strong)=>{c.strokeStyle=col;c.globalAlpha=.6;c.lineWidth=1;c.beginPath();c.moveTo(x+6,y);c.lineTo(Rr+8,y);c.stroke();c.globalAlpha=1;c.fillStyle=strong?col:"#fff";c.textAlign="left";c.font="600 15px Bahnschrift,sans-serif";c.fillText(Math.round(v)+"%",Rr+12,Math.max(13,Math.min(h-6,y+5)));};
 let hp=null;if(hover!=null&&pts.length){const t=from+(to-from)*hover;hp=pts.reduce((a,b)=>Math.abs(b.ts-t)<Math.abs(a.ts-t)?b:a);if(Math.abs(hp.ts-t)>GAP)hp={ts:t};const x=X(hp.ts);c.fillStyle="rgba(255,255,255,.75)";c.fillRect(x-.5,top-4,1,bot-top+4);
  if(hp[k]!=null){const y=Y(hp[k]);c.beginPath();c.arc(x,y,4,0,7);c.fillStyle="#fff";c.fill();tag(x,y,hp[k]);}else{c.fillStyle="#fff";c.font="600 15px Bahnschrift";c.textAlign="left";c.fillText("없음",Rr+12,Y(50)+5);}}
 else if(last&&!sel){const x=X(last.ts),y=Y(last[k]);const g=c.createRadialGradient(x,y,0,x,y,17);g.addColorStop(0,col);g.addColorStop(1,"transparent");c.globalAlpha=.6;c.fillStyle=g;c.fillRect(x-17,y-17,34,34);c.globalAlpha=1;c.beginPath();c.arc(x,y,2.6,0,7);c.fillStyle="#fff";c.fill();c.beginPath();c.arc(x,y,6,0,7);c.strokeStyle=col;c.lineWidth=1;c.stroke();tag(x,y,last[k],true);}
 const vals=pts.filter(p=>p[k]!=null&&p.ts>=from&&p.ts<=to).map(p=>p[k]),shown=hp?hp[k]:last?.[k];
 $("t-"+k).textContent=shown==null?"—":Math.round(shown)+"%";$("r-"+k).textContent=vals.length?`최저 ${Math.round(Math.min(...vals))} · 최고 ${Math.round(Math.max(...vals))}`:"표본 없음";
}
let teleKey="";
function chips(){const box=$("marks"),load=marks.filter(m=>m.kind==="load").slice(-4),act=marks.filter(m=>m.kind==="act").slice(-6),list=[...load,...act].sort((a,b)=>a.ts-b.ts),key=list.map(m=>m.ts+m.text).join()+(sel?.ts??"");
 if(key===teleKey&&box.children.length)return;teleKey=key;const focused=document.activeElement?.dataset?.mark;
 box.replaceChildren(...list.map(m=>{const b=node("button",clock(m.ts)+"  "+m.text,m.kind);b.type="button";b.dataset.mark=m.ts+m.text;b.setAttribute("aria-pressed",String(sel===m));b.onclick=()=>{sel=sel===m?null:m;hover=null;tele();};return b;}),
  node("span",list.length?"점선은 급변, 청록은 최적화 적용·원복, 옅은 점선은 주변 최고값":"아직 급변·최적화 표시가 없어요."));
 if(focused)[...box.children].find(b=>b.dataset.mark===focused)?.focus({preventScroll:true});}
function tele(){if(hostHidden||document.hidden)return;keys.forEach(plot);const[from,to]=range();[...$("ticks").children].forEach((e,i)=>e.textContent=clock(from+(to-from)*i/4));
 setText("teleTitle",sel?sel.text+" 전후 30초":"최근 5분 추이");$("reset").hidden=!sel;const n=data.filter(p=>p.cpu!=null&&p.ts>=from&&p.ts<=to).length,t=hover!=null?from+(to-from)*hover:null;
 setText("teleNote",!data.length?"Windows 실측을 기다리는 중이에요":(t?clock(t)+" 시점의 값":n+"개 표본")+" · 세 그래프는 같은 시간축을 써요");chips();}
let hoverRaf=0;const hoverTo=v=>{hover=v;if(!hoverRaf)hoverRaf=requestAnimationFrame(()=>{hoverRaf=0;tele();});};
for(const k of keys){const cv=$("g-"+k);cv.addEventListener("pointermove",e=>hoverTo(Math.max(0,Math.min(1,(e.offsetX-1)/(cv.clientWidth-53)))));cv.addEventListener("pointerleave",()=>hoverTo(null));}
$("reset").onclick=()=>{sel=null;tele();$("teleTitle").focus({preventScroll:true});};
function mark(kind,ts,text){if(!num(ts)||ts<=0||marks.some(m=>m.kind===kind&&m.ts===ts&&m.text===text))return;marks.push({kind,ts,text});marks.sort((a,b)=>a.ts-b.ts);}
// A jump of 20 points (or 0.25 GB) is marked; jumps within 15 seconds share one mark so the graph stays readable.
function jumps(p){const a=data.at(-1);if(!a||p.ts-a.ts>GAP)return;levels(p,a);const c=p.cpu!=null&&a.cpu!=null&&Math.abs(p.cpu-a.cpu)>=20,r=num(p.free)&&num(a.free)&&Math.abs(p.free-a.free)>=.25;if(!c&&!r)return;
 const last=marks.filter(m=>m.kind==="load").at(-1);if(last&&p.ts-last.ts<15000){if((c&&!last.c)||(r&&!last.r)){if(c&&!last.c){last.c=true;last.cpu=[a.cpu,p.cpu];}if(r&&!last.r){last.r=true;last.ram=[a.free,p.free];}last.text=last.c&&last.r?"CPU·RAM 급변":last.text;}return;}
 mark("load",p.ts,c&&r?"CPU·RAM 급변":c?"CPU 급변":"RAM 급변");Object.assign(marks.find(m=>m.ts===p.ts&&m.kind==="load"),{c,r,cpu:c?[a.cpu,p.cpu]:null,ram:r?[a.free,p.free]:null});}

// Peaks that climb without one big step: a high CPU level, a low memory level, and memory that shrinks slowly.
function levels(p,a){const near=(k,ms)=>marks.some(m=>m.kind==="load"&&m[k]&&p.ts-m.ts<ms),add=(text,o)=>{mark("load",p.ts,text);const m=marks.find(m=>m.ts===p.ts&&m.kind==="load"&&m.text===text);if(m)Object.assign(m,o);};
 const c=marks.filter(m=>m.kind==="load"&&m.c).at(-1),calmed=!c||data.some(x=>x.ts>c.ts&&x.cpu!=null&&x.cpu<60);   // one mark per long peak
 if(p.cpu>=85&&a.cpu!=null&&a.cpu<85&&p.cpu-a.cpu<20&&calmed)add("CPU 높음",{c:true,cpu:[a.cpu,p.cpu]});
 if(!num(p.free)||!num(a.free))return;const low=SbInsight.lowMark(p.total);
 if(p.free<=low&&a.free>low&&a.free-p.free<.25&&!near("r",30000)){add("RAM 부족",{r:true,ram:[a.free,p.free],back:120000,low:true});return;}
 const first=data.find(x=>num(x.free)&&x.ts>=p.ts-SPAN+5000);if(first&&p.ts-first.ts>=90000&&first.free-p.free>=1&&!near("r",SPAN))add("RAM 서서히 증가",{r:true,ram:[first.free,p.free],back:p.ts-first.ts});}

/* ---------- peak reading ---------- */
const world=()=>({rows:data,snaps,acts:[...actions.values()],skips,phase:nightOptimizationState,group:groupOn});
function yielding(){const a=[...actions.values()].sort((a,b)=>b.ts-a.ts||(b.kind==="restored")-(a.kind==="restored"))[0];return a?.kind==="applied"&&a.mode==="user"&&Date.now()-a.ts<a.seconds*1000+2500?a:null;}
function reading(){const y=yielding();if(y){const left=Math.max(0,Math.ceil(y.seconds-(Date.now()-y.ts)/1000));return{level:"yield",tag:"양보 중",ts:y.ts,title:`${SbInsight.named(y.app||"뒤쪽 작업")}의 CPU 우선순위를 낮춰 뒀어요.`,why:`${left}초 뒤 자동으로 돌려놔요. 그 앱의 창을 열거나 스위칭 박스를 끄면 바로 돌려놔요.`,did:`프로세스 ${y.count||1}개에 적용했어요. 앱은 계속 실행되고, 다른 앱이 CPU를 먼저 쓰게 돼요.`,actions:[{cmd:"unyield",label:"지금 되돌리기"}]};}
 if(sel?.kind==="act"){const a=[...actions.values()].find(a=>a.ts===sel.ts&&a.kind===sel.of);if(a)return{level:"ok",tag:"조치 기록",ts:a.ts,title:actionText(a),why:a.kind==="applied"?"전체 CPU가 높을 때 뒤쪽 작업의 순서만 잠시 늦춘 거예요.":"",did:"체감 변화는 측정하지 않아요.",actions:[]};}
 const m=sel?.kind==="load"?sel:marks.filter(m=>m.kind==="load").at(-1),out=m&&SbInsight.explain(world(),m);return out||SbInsight.now(world());}
let actsKey="",noteUntil=0;
function say(text){setText("inNote",text);setText("procNote",text);noteUntil=Date.now()+12000;}
function insight(){if(noteUntil&&Date.now()>noteUntil){noteUntil=0;setText("inNote","");setText("procNote","");}
 const v=liveEnabled&&!stale?reading():null;lastRead=v;const box=$("insight"),w=v||{level:"unknown",tag:"기다리는 중",title:stale?"측정이 끊겨서 해석을 멈췄어요.":"표본을 모으고 있어요.",why:stale?"":"앱별 표본이 두 번 이상 모이면 해석을 보여드려요.",did:"",actions:[]};
 if(box.dataset.level!==w.level)box.dataset.level=w.level;setText("inTag",w.tag);setText("inWhen",w.ts?"피크 해석, "+clock(w.ts):"피크 해석");setText("inTitle",w.title);setText("inWhy",w.why||"");setText("inDid",w.did||"");
 const key=w.actions.map(a=>a.cmd+(a.key||"")+(a.app||"")).join();if(key!==actsKey){actsKey=key;$("inActs").replaceChildren(...w.actions.map(a=>{const b=node("button",null,"btn");b.type="button";b.innerHTML=ICON[a.cmd]||"";b.append(node("span",a.label));b.addEventListener("click",e=>{if(e.isTrusted)run(a);});return b;}));}
 else[...$("inActs").children].forEach((b,i)=>{const s=b.lastChild;if(s.textContent!==w.actions[i].label)s.textContent=w.actions[i].label;});}
const svg=d=>`<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${d}"/></svg>`;
const ICON={yield:svg("M8 2.500a5.500 5.500 0 100 11 5.500 5.500 0 000-11M8 5.500V8l2 1.500"),unyield:svg("M6 3 2.500 6.500 6 10M3 6.500h6.500a3.500 3.500 0 010 7H7"),show:svg("M2 3h12v10H2zM2 6h12"),group:svg("M2 2.500h5v5H2zM9 8.500h5v5H9zM7 5h4.500v3.500"),startup:svg("M8 2v6M4.500 4a5.500 5.500 0 107 0")};
function run(a){if(a.cmd==="yield"){say(`${SbInsight.named(a.app)}에 양보를 요청했어요. 원복 준비가 끝나면 적용해요.`);post({cmd:"yield-start",key:a.key});}
 else if(a.cmd==="unyield"){say("되돌리는 중이에요.");post({cmd:"yield-stop"});}else if(a.cmd==="show")post({cmd:"show-app",key:a.key});else if(a.cmd==="startup")post({cmd:"startup-apps"});else if(a.cmd==="group")setGroup(true);}
window.sbYield=(key,app)=>run({cmd:key?"yield":"unyield",key,app});
function setGroup(on){groupOn=on;$("groupMode").checked=on;try{localStorage.setItem("sb-group",on?"1":"0");}catch{}post({cmd:"group-mode",enabled:on});say(on?"켰어요. 브라우저처럼 여러 개로 나뉜 뒤쪽 앱도 바쁠 때 잠시 양보해요.":"껐어요. 기본 자동 최적화는 그대로 작동해요.");insight();}
// Each settled peak is kept once in the local report, so it can be read later.
function keep(){const t=data.at(-1)?.ts??0;for(const m of marks)if(m.kind==="load"&&!m.kept&&t-m.ts>=20000){m.kept=true;const v=SbInsight.explain(world(),m);if(v)post({cmd:"peak-record",kind:v.kind,ts:m.ts,app:v.app,text:`${v.title} ${v.why} ${v.did}`});}}

/* ---------- words ---------- */
const pressure=SbPressure.createPressure();let policy=pressure.result();
function recentAction(){const list=[...actions.values()].sort((a,b)=>b.ts-a.ts||(b.kind==="restored")-(a.kind==="restored"));const a=list[0];return a&&Date.now()-a.ts<(a.kind==="applied"?a.seconds*1000+2500:30000)?a:null;}
function words(){const phase=nightOptimizationState,a=phase==="on"?recentAction():null,app=a?.app?a.app+"의":"백그라운드 작업의";let w;
 if(!liveEnabled)w=["실측 대기","화면을 준비하고 있어요","Windows 실측을 기다리는 중이에요."];
 else if(phase==="starting")w=["Windows 실측 중","최적화를 준비하고 있어요","실측은 먼저 시작했어요. 준비가 끝나면 자동으로 켜져요."];
 else if(phase==="stopping")w=["원복 확인 중","조정을 멈추고 있어요","낮췄던 우선순위가 있으면 돌려놓고 멈춰요."];
 else if(phase==="failed")w=["확인 필요","자동 최적화가 중단됐어요",message||"실측은 계속해요. 앱을 완전히 종료한 뒤 다시 열면 자동 최적화를 시작해요."];
 else if(phase==="off")w=["꺼짐, 자동 조치 없음","자동 최적화가 꺼져 있어요","실측은 계속해요. 다시 시작하기 전에는 조치하지 않아요."];
 else if(stale||data.length&&data.at(-1).cpu==null)w=["측정 공백, 조치 안 함","새 측정값을 기다리고 있어요","표본이 끊긴 동안에는 새로 조치하지 않아요."];
 else if(a?.kind==="applied")w=["조치 중","뒤쪽 앱이 잠시 양보했어요",app+` CPU 우선순위만 낮췄어요. 최대 ${a.seconds}초 뒤 돌려놔요.`];
 else if(a)w=["조치 기록, 추가 관찰 중","뒤쪽 앱이 잠시 양보했어요",actionText(a)+" 체감 변화는 측정하지 않아요."];
 else if(policy.cpuPressure)w=["주의, 추가 기록 중","CPU 부하를 살피고 있어요",`높은 부하가 이어지고 있어요. ${lastRead?.kind==="cpu"&&lastRead.short?lastRead.short+"예요. ":""}자세한 이유는 아래 피크 해석에 있어요.`.replace("미확정예요","미확정이에요").replace("나뉨예요","나뉘어 있어요")];
 else if(policy.ramReview||policy.note.startsWith("가용 RAM"))w=["주의, 추가 기록 중","메모리 여유를 살피고 있어요","가용 RAM이 줄었어요. 어떤 앱이 늘었는지 아래 피크 해석에 있어요."];
 else w=["정상, 관찰 중","자동 최적화가 켜져 있어요","조건에 맞는 백그라운드 작업의 CPU 우선순위만 잠시 낮췄다가 돌려놔요."];
 setText("badge",w[0]);setText("status",w[1]);setText("hint",w[2]);
 const b=$("toggle"),on=phase==="on"||phase==="stopping",label=phase==="starting"?"준비 중…":phase==="stopping"?"원복 확인 중…":on?"자동 최적화 중지":"자동 최적화 시작";b.disabled=!liveEnabled||phase==="starting"||phase==="stopping";b.setAttribute("aria-pressed",String(phase==="on"));
 if(b.dataset.label!==label){b.dataset.label=label;b.innerHTML=(on?'<svg viewBox="0 0 16 16" fill="currentColor" aria-hidden="true"><rect x="3" y="3" width="10" height="10" rx="2"/></svg>':'<svg viewBox="0 0 16 16" fill="currentColor" aria-hidden="true"><path d="M4 2.500v11l9.500-5.500z"/></svg>')+label;}
}
function actionText(a){const who=a.app||"백그라운드 작업";if(a.kind==="applied")return `${who}의 CPU 우선순위를 잠시 낮췄어요.`;
 return a.reason==="target-ended"?`${who} 작업이 먼저 끝나서 조정도 함께 끝났어요.`:a.reason==="priority-changed-externally"?`다른 프로그램이 ${who}의 우선순위를 바꿔서 그대로 뒀어요.`:`${who}의 기존 CPU 우선순위로 돌아온 것을 확인했어요.`;}
let logKey="",markKey="";
function log(){const rows=[...actions.values()].map(a=>({ts:a.ts,n:a.kind==="restored"?1:0,text:actionText(a)}));
 for(const m of marks)if(m.kind==="load"&&(m.cpu||m.ram)){const c=m.cpu?`CPU ${Math.round(m.cpu[0])}% → ${Math.round(m.cpu[1])}%`:"",r=m.low?`가용 RAM이 ${m.ram[1].toFixed(1)} GB까지 줄었어요`:m.ram?`가용 RAM ${m.ram[0].toFixed(1)} → ${m.ram[1].toFixed(1)} GB`:"";rows.push({ts:m.ts,n:0,text:[c,r].filter(Boolean).join(", ")+". "+(SbInsight.explain(world(),m)?.short||"앱별 표본 대기 중")+"."});}
 rows.sort((a,b)=>b.ts-a.ts||b.n-a.n);rows.splice(3);if(startedAt)rows.push({ts:startedAt,text:"상태 기록을 시작했어요. 실행 중인 앱은 그대로예요."});
 const key=rows.map(r=>r.ts+r.text).join();if(key!==logKey){logKey=key;$("log").replaceChildren(...(rows.length?rows:[{text:"첫 표본을 기다리는 중이에요."}]).map(r=>{const li=node("li");li.append(node("time",r.ts?clock(r.ts).slice(0,5):"—"),node("p",r.text));return li;}));}
 setText("event",latest.ts?`표본 ${data.filter(p=>p.cpu!=null).length}개 · 커밋 한도 사용 ${pct(latest.commit)==null?"—":Math.round(latest.commit)+"%"} · ${policy.note||"관찰 중"}`:"");}

/* ---------- readouts ---------- */
const cap=(v,u)=>num(v)&&v>0?new Intl.NumberFormat("ko-KR",{maximumFractionDigits:1}).format(v)+" "+u:"";
function lines(id,a,b){const e=$(id),t=a+"\n"+b;if(e.dataset.t===t)return;e.dataset.t=t;e.replaceChildren(a,document.createElement("br"),b);e.title=b;}
function values(){const p=stale?{}:data.at(-1)??{},x=latest;aim({cpu:p.cpu??null,ram:p.ram??null,ssd:p.ssd??null});
 for(const k of keys){setText("v-"+k,p[k]==null?"—":String(Math.round(p[k])));$("v-"+k).nextElementSibling.hidden=p[k]==null;}
 lines("n-cpu","전체 CPU",typeof x.cpuModel==="string"&&x.cpuModel.trim()?x.cpuModel.replace(/\((R|TM)\)/gi,"").replace(/\s+/g," ").trim():"모델 확인 안 됨");
 lines("n-ram",num(p.free)&&num(x.total)?`가용 ${p.free.toFixed(1)} / ${x.total.toFixed(1)} GB`:"가용 메모리 확인 중",x.installedRam>0?"장착 "+cap(x.installedRam/1073741824,"GB"):"장착 용량 확인 안 됨");
 lines("n-ssd",(x.drive||"시스템 드라이브")+" 활성 시간",x.systemDisk>0?"시스템 디스크 "+(x.systemDisk>=1e12?cap(x.systemDisk/1e12,"TB"):cap(x.systemDisk/1e9,"GB")):"디스크 용량 확인 안 됨");
 const t=p.temp??null,m=p.mhz??null;target.temp=t??0;target.mhz=m??0;
 setText("temp",t==null?"—":String(Math.round(t)));$("temp").nextElementSibling.hidden=t==null;setText("tempNote",t==null?"검증된 센서값 없음":"0–100°C 기준");setText("temp2",t==null?"—":Math.round(t)+" °C");
 const mhz=m==null?"—":Math.round(m).toLocaleString("ko-KR")+" MHz";setText("mhz",mhz);setText("d-mhz",m==null?"클럭 센서값 없음":"코어 평균 "+mhz);}
function kpis(){if(night.hidden||hostHidden||document.hidden)return;const p=stale?{}:data.at(-1)??{};for(const[k,,,c]of KP){const v=p[k]??null;setText("k-"+k,v==null?"—":String(Math.round(v)));$("k-"+k).nextElementSibling.hidden=v==null;$("l-"+k).style.setProperty("--v",v==null?0:Math.min(1,v/100));spark(k,c);}}
function spark(k,c){const e=$("s-"+k),w=e.clientWidth,h=e.clientHeight;if(!w)return;const t1=data.at(-1)?.ts??0,t0=t1-SPAN,X=t=>(t-t0)/SPAN*(w-4),Y=v=>h-3-(h-6)*Math.min(100,v)/100;let d="",was=0;for(const p of data){const v=p[k];if(v==null){was=0;continue;}d+=(was&&p.ts-was<=GAP?"L":"M")+X(p.ts).toFixed(1)+" "+Y(v).toFixed(1);was=p.ts;}
 const v=stale?null:data.at(-1)?.[k];e.setAttribute("viewBox",`0 0 ${w} ${h}`);e.innerHTML=`<path d="M0 ${h-.5}H${w}" stroke="#fff" stroke-opacity=".16"/><path d="${d}" fill="none" stroke="${c}" stroke-width="1.4" stroke-linejoin="round" stroke-linecap="round"/>`+(v==null?"":`<circle cx="${w-4}" cy="${Y(v)}" r="2.4" fill="#fff"/>`);}
function liveRender(){values();words();if(!hostHidden&&!document.hidden){insight();log();tele();kpis();}kick();}

/* ---------- host messages ---------- */
function sample(p){if(!num(p.ts)||p.ts<=(data.at(-1)?.ts??0))return;latest=p;stale=false;startedAt||=p.ts;
 const row={ts:p.ts,cpu:pct(p.cpu),ram:pct(p.ram),ssd:pct(p.ssd),free:num(p.free)?p.free:null,total:num(p.total)?p.total:null,commit:pct(p.commit),temp:num(p.temp)&&p.temp>0&&p.temp<=125?p.temp:null,mhz:num(p.clockMHz)&&p.clockMHz>=100&&p.clockMHz<=10000?p.clockMHz:null};
 jumps(row);data.push(row);data=data.filter(x=>x.ts>=p.ts-SPAN).slice(-180);marks=marks.filter(m=>m.ts>=p.ts-SPAN);if(sel&&!marks.includes(sel))sel=null;keep();for(const[k,a]of actions)if(a.ts<p.ts-SPAN)actions.delete(k);
 policy=pressure.tick(p,p.ts,true);document.dispatchEvent(new CustomEvent("sb-report-sample",{detail:p}));liveRender();}
function act(kind,ts,detail){if(!["applied","restored"].includes(kind)||!num(ts))return;const k=kind+ts,old=actions.get(k);actions.set(k,{kind,ts,app:detail?.app||old?.app||"",reason:detail?.reason||old?.reason||"",mode:detail?.mode||old?.mode||"auto",seconds:detail?.seconds||old?.seconds||6,count:detail?.count||old?.count||1});
 const why=actions.get(k).reason,text=kind==="applied"?"최적화 적용":why==="target-ended"?"작업 종료":why==="priority-changed-externally"?"외부 변경 감지":"원복 확인";const m=marks.find(m=>m.kind==="act"&&m.ts===ts&&m.of===kind);if(m)m.text=text;else{mark("act",ts,text);const n=marks.find(m=>m.kind==="act"&&m.ts===ts&&m.text===text);if(n)n.of=kind;}}
function receive(m){if(!m)return;
 if(m.uiHidden!==undefined){hostHidden=m.uiHidden===true;liveRender();}
 if(m.nightOptState&&["off","starting","on","stopping","failed"].includes(m.nightOptState)){nightOptimizationState=m.nightOptState;message=m.nightOptMessage||"";words();}
 if(m.autoObserve?.state==="applied"||m.autoObserve?.state==="restored"){act(m.autoObserve.state,m.autoObserve.ts,m.autoObserve);if(m.autoObserve.mode==="user")say(m.autoObserve.state==="applied"?"":actionText({kind:"restored",...m.autoObserve}));document.dispatchEvent(new CustomEvent("sb-report-action",{detail:m.autoObserve}));liveRender();}
 if(Array.isArray(m.processActions)){for(const a of m.processActions)if(a.ts>=startedAt-SPAN)act(a.kind,a.ts,a.detail);words();if(!hostHidden&&!document.hidden){log();const k=marks.map(m=>m.ts+m.text).join();if(k!==markKey){markKey=k;tele();}}}
 if(m.peakApps&&num(m.peakApps.ts)&&Array.isArray(m.peakApps.apps)&&m.peakApps.ts>(snaps.at(-1)?.ts??0)){snaps.push(m.peakApps);snaps=snaps.filter(s=>s.ts>=m.peakApps.ts-SPAN-15000).slice(-180);}
 if(m.yieldResult){const y=m.yieldResult;if(y.state==="skipped-user")say(SbInsight.refuse(y.reason));else if(num(y.ts)){skips.push(y);skips=skips.slice(-40);}}
 if(m.showAppFailed)say("창을 찾지 못했어요. 작업 표시줄 오른쪽 트레이에 있을 수 있어요.");
 if(m.nightStartup){const s=m.nightStartup,b=$("owlStartupCheck");if(typeof s.enabled==="boolean")b.checked=s.enabled;b.disabled=!!s.blocked||typeof s.enabled!=="boolean";setText("owlStartupStatus",s.message||"");}
 if(liveEnabled&&m.token===generation&&m.ts)sample(m);}

/* ---------- controls ---------- */
const teleBox=document.querySelector(".tele"),teleHome=document.createComment("tele");teleBox.before(teleHome);let homeY=0;
function view(open){if(night.hidden===!open)return;if(open)homeY=scrollY;night.hidden=!open;home.hidden=open;document.body.classList.toggle("dash",open);open?$("teleSlot").append(teleBox):teleHome.after(teleBox);$("sbOpenDash").setAttribute("aria-expanded",String(open));
 document.dispatchEvent(new Event(open?"sb-night-open":"sb-night-home"));tele();kpis();kick();scrollTo(0,open?0:homeY);$(open?"sbRTitle":"sbOpenDash").focus({preventScroll:true});}
$("sbOpenDash").onclick=()=>view(true);$("sbBackHome").onclick=()=>view(false);
$("toggle").addEventListener("click",e=>{if(!e.isTrusted||!liveEnabled||["starting","stopping"].includes(nightOptimizationState))return;const stop=nightOptimizationState==="on";message="";nightOptimizationState=stop?"stopping":"starting";words();post({cmd:stop?"night-opt-stop":"night-opt-start"});});
$("owlStartupCheck").addEventListener("change",e=>{if(!e.isTrusted)return;e.target.disabled=true;setText("owlStartupStatus","자동 시작 설정을 적용하고 있어요…");post({cmd:"startup-change",enabled:e.target.checked});});
$("groupMode").onchange=e=>{if(e.isTrusted)setGroup(e.target.checked);else e.target.checked=groupOn;};try{groupOn=localStorage.getItem("sb-group")==="1";}catch{}$("groupMode").checked=groupOn;
try{still=localStorage.getItem("sb-still")==="1";}catch{}$("still").checked=still;$("still").onchange=e=>{still=e.target.checked;try{localStorage.setItem("sb-still",still?"1":"0");}catch{}kick();};
document.addEventListener("visibilitychange",liveRender);
new IntersectionObserver(([e])=>{onstage=e.isIntersecting;if(onstage)kick();}).observe(document.querySelector(".stage"));
new ResizeObserver(()=>{tele();kpis();if(!moving())paintGL();}).observe($("lanes"));
setInterval(()=>{if(!liveEnabled)return;if(!stale&&latest.ts&&Date.now()-latest.ts>10000){stale=true;policy=pressure.tick(null,Date.now(),true);liveRender();}else if(actions.size){words();if(!hostHidden&&!document.hidden)insight();}else if(noteUntil&&!hostHidden)insight();},1000);
window.chrome?.webview?.addEventListener("message",e=>receive(e.data));
function enterLive(){liveEnabled=true;generation++;pressure.reset();post({cmd:"startup-status"});post({cmd:"start",token:generation});if(groupOn)post({cmd:"group-mode",enabled:true});liveRender();}
if(new URL(location.href).searchParams.get("live")==="1")enterLive();else liveRender();
/* 검수용: 호스트와 같은 메시지를 넣고 그림 상태를 읽는다. PC에는 아무 일도 하지 않는다. */
window.sbQa={receive,enterLive,render:liveRender,state:()=>({y:keys.map(k=>B[k].y),aim:keys.map(k=>B[k].ty),tilt:keys.map(k=>B[k].tilt),has:keys.map(k=>B[k].has),temp:S.temp,mhz:S.mhz,time,frames,moving:moving(),samples:data.length,webgl:["saber",...keys].map(k=>!!G[k]?.gl)}),
 pixels(k){const g=G[k];if(!g?.gl)return null;drawOne(k);const{drawingBufferWidth:w,drawingBufferHeight:h}=g.gl,a=new Uint8Array(w*h*4);g.gl.readPixels(0,0,w,h,g.gl.RGBA,g.gl.UNSIGNED_BYTE,a);let sum=0,hash=0;for(let i=0;i<a.length;i+=4){sum+=a[i+3];hash=(hash*31+a[i]*3+a[i+1]*5+a[i+2]*7)|0;}return{cover:sum/(w*h*255),hash};}};
}